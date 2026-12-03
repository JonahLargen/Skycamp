using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Net;

namespace Skycamp.Web.Tests;

public sealed class RetryTests
{
    [Theory]
    [InlineData("GET", false, true)]
    [InlineData("POST", true, true)]
    [InlineData("POST", false, false)]
    [InlineData("PUT", false, false)]
    [InlineData("DELETE", false, false)]
    public async Task Only_repeatable_requests_are_sent_again(string method, bool hasIdempotencyKey, bool expected)
    {
        // Skips the rest of the attempts and the waiting between them.
        using var retried = new CancellationTokenSource();
        using var handler = new FailingHandler(retried);

        var builder = Host.CreateApplicationBuilder();
        builder.AddServiceDefaults();
        builder.Services.AddHttpClient("api").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var host = builder.Build();
        using var client = host.Services.GetRequiredService<IHttpClientFactory>().CreateClient("api");

        using var request = new HttpRequestMessage(new HttpMethod(method), "http://api.example.test/");

        if (hasIdempotencyKey)
        {
            request.Headers.Add("Idempotency-Key", "key");
        }

        try
        {
            using var response = await client.SendAsync(request, retried.Token);
        }
        catch (OperationCanceledException) when (retried.IsCancellationRequested)
        {
        }

        Assert.Equal(expected ? 2 : 1, handler.Attempts);
    }

    private sealed class FailingHandler(CancellationTokenSource retried) : HttpMessageHandler
    {
        public int Attempts { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (++Attempts == 2)
            {
                await retried.CancelAsync();
            }

            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        }
    }
}
