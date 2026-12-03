using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Messaging;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Skycamp.ApiService.Common.Cqrs;

public interface IIdempotentCommand
{
    string? IdempotencyKey { get; }
}

// Runs inside the command's transaction, so the stored result exists exactly when the changes do. A failed command
// stores nothing and can be sent again under the same key.
public sealed class IdempotencyMiddleware<TCommand, TResult>(
    ApplicationDbContext dbContext,
    ICurrentUser currentUser,
    IHttpContextAccessor httpContextAccessor,
    TimeProvider timeProvider) : ICommandMiddleware<TCommand, TResult>
    where TCommand : FastEndpoints.ICommand<TResult>, IWriteMessage, IIdempotentCommand
{
    public async Task<TResult> ExecuteAsync(TCommand command, CommandDelegate<TResult> next, CancellationToken ct)
    {
        if (command.IdempotencyKey is not { } key)
        {
            return await next();
        }

        // Visible ASCII, which every client and proxy passes on unchanged.
        if (key.Length is 0 or > IdempotentRequest.MaxKeyLength || key.Any(c => c is < '!' or > '~'))
        {
            throw new DomainException(IdempotencyErrors.InvalidKey);
        }

        var user = await currentUser.GetAsync(ct);

        await LockAsync(user.Id, key, ct);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{typeof(TCommand).FullName}\n{JsonSerializer.Serialize(command)}"));
        var stored = await dbContext.IdempotentRequests.FirstOrDefaultAsync(r => r.UserId == user.Id && r.Key == key, ct);

        if (stored is not null && stored.ExpiresUtc > now)
        {
            return Replay(stored, hash);
        }

        var result = await next();

        if (stored is null)
        {
            stored = new IdempotentRequest { UserId = user.Id, Key = key };
            dbContext.IdempotentRequests.Add(stored);
        }

        stored.RequestHash = hash;
        stored.Response = JsonSerializer.Serialize(result);
        stored.ExpiresUtc = now + IdempotentRequest.Lifetime;

        await dbContext.SaveChangesAsync(ct);

        return result;
    }

    private TResult Replay(IdempotentRequest stored, byte[] hash)
    {
        if (!stored.RequestHash.AsSpan().SequenceEqual(hash))
        {
            throw new DomainException(IdempotencyErrors.KeyReused);
        }

        if (httpContextAccessor.HttpContext is { } httpContext)
        {
            httpContext.Response.Headers["Idempotency-Replayed"] = "true";
        }

        return JsonSerializer.Deserialize<TResult>(stored.Response)!;
    }

    // Held until the transaction ends, including when the process dies. A row would have to be cleaned up instead.
    private async Task LockAsync(string userId, string key, CancellationToken ct)
    {
        var resource = $"idempotency:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{userId}\n{key}")))}";

        var outcome = await dbContext.Database
            .SqlQuery<int>($"""
                DECLARE @outcome int;
                EXEC @outcome = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 0;
                SELECT @outcome AS Value;
                """)
            .ToListAsync(ct);

        if (outcome.Single() < 0)
        {
            throw new DomainException(IdempotencyErrors.InProgress);
        }
    }
}
