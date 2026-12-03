using Skycamp.Web.Api.Boards;
using Skycamp.Web.Api.Todos;

namespace Skycamp.Web.Components.Boards;

public sealed record CardPosition(BoardColumn Column, int Index);

public static class BoardMoves
{
    public static CardPosition? Find(this Board board, Guid cardId)
    {
        foreach (var column in board.Columns)
        {
            var index = column.Cards.FindIndex(card => card.Id == cardId);

            if (index >= 0)
            {
                return new CardPosition(column, index);
            }
        }

        return null;
    }

    // The index counts the cards of the target column without the moved card. Null when there is nothing to move.
    public static Board? Move(this Board board, Guid cardId, Guid columnId, int index)
    {
        if (board.Find(cardId) is not var (source, sourceIndex) || board.Columns.FirstOrDefault(c => c.Id == columnId) is not { } target)
        {
            return null;
        }

        var others = target.Cards.Where(card => card.Id != cardId).ToList();
        index = Math.Clamp(index, 0, others.Count);

        if (source.Id == columnId && sourceIndex == index)
        {
            return null;
        }

        others.Insert(index, source.Cards[sourceIndex] with { IsCompleted = target.IsDone });

        return new Board([.. board.Columns.Select(column => column.Id switch
        {
            var id when id == target.Id => column with { Cards = others, CardCount = column.CardCount + (source.Id == target.Id ? 0 : 1) },
            var id when id == source.Id => column with { Cards = [.. column.Cards.Where(card => card.Id != cardId)], CardCount = column.CardCount - 1 },
            _ => column
        })]);
    }

    public static Board Replace(this Board board, TodoItem card) => new([.. board.Columns.Select(column => column with
    {
        Cards = [.. column.Cards.Select(c => c.Id == card.Id ? card : c)]
    })]);

    // One place to the left or right. Null at the edge.
    public static List<Guid>? MoveColumn(this Board board, Guid columnId, int offset)
    {
        var ids = board.Columns.Select(column => column.Id).ToList();
        var index = ids.IndexOf(columnId);
        var target = index + offset;

        if (index < 0 || target < 0 || target >= ids.Count)
        {
            return null;
        }

        (ids[index], ids[target]) = (ids[target], ids[index]);

        return ids;
    }
}
