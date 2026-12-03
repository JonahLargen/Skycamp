using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.TodoManagement.GetBoard;

public sealed class GetBoardEndpoint : MessageEndpoint<GetBoardRequest, GetBoardResponse, GetBoardQuery, GetBoardResult>
{
    public override void Configure()
    {
        Get("/todomanagement/projects/{ProjectId}/board");
        Version(1);

        Description(b =>
        {
            b.WithName("GetBoardV1");
        });

        Summary(s =>
        {
            s.Summary = "Get the board of a project";
            s.Description = "Retrieves the columns of a project in order, each with its first cards and the number of all its cards.";
        });
    }

    public override GetBoardResponse MapFromResult(GetBoardResult e)
    {
        return new GetBoardResponse
        {
            Columns = e.Columns.Select(c => new GetBoardResponseColumn
            {
                Id = c.Id,
                Version = EntityVersion.Format(c.RowVersion),
                Name = c.Name,
                IsDone = c.IsDone,
                WipLimit = c.WipLimit,
                CardCount = c.CardCount,
                Cards = c.Cards.Select(t => new GetBoardResponseCard
                {
                    Id = t.Id,
                    Version = EntityVersion.Format(t.RowVersion),
                    Text = t.Text,
                    DueDate = t.DueDate,
                    PrimaryAssigneeId = t.PrimaryAssigneeId,
                    PrimaryAssigneeDisplayName = t.PrimaryAssigneeDisplayName,
                    PrimaryAssigneeAvatarUrl = t.PrimaryAssigneeAvatarUrl,
                    Notes = t.Notes,
                    IsCompleted = t.IsCompleted,
                    CompletedUtc = t.CompletedUtc
                }).ToList()
            }).ToList()
        };
    }

    public override GetBoardQuery MapToMessage(GetBoardRequest r)
    {
        return new GetBoardQuery
        {
            ProjectId = r.ProjectId,
            CardsPerColumn = r.CardsPerColumn ?? 100
        };
    }
}

public sealed record GetBoardRequest
{
    public Guid ProjectId { get; init; }
    public int? CardsPerColumn { get; init; }
}

public sealed record GetBoardResponse
{
    public required List<GetBoardResponseColumn> Columns { get; init; }
}

public sealed record GetBoardResponseColumn
{
    public required Guid Id { get; init; }
    public required string Version { get; init; }
    public required string Name { get; init; }
    public required bool IsDone { get; init; }
    public int? WipLimit { get; init; }
    public required int CardCount { get; init; }
    public required List<GetBoardResponseCard> Cards { get; init; }
}

public sealed record GetBoardResponseCard
{
    public required Guid Id { get; init; }
    public required string Version { get; init; }
    public required string Text { get; init; }
    public DateOnly? DueDate { get; init; }
    public string? PrimaryAssigneeId { get; init; }
    public string? PrimaryAssigneeDisplayName { get; init; }
    public string? PrimaryAssigneeAvatarUrl { get; init; }
    public string? Notes { get; init; }
    public required bool IsCompleted { get; init; }
    public DateTime? CompletedUtc { get; init; }
}
