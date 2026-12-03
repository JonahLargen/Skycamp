using Skycamp.Web.Api.Boards;
using Skycamp.Web.Api.Todos;
using Skycamp.Web.Components.Boards;

namespace Skycamp.Web.Tests;

public sealed class BoardMovesTests
{
    private static readonly Board _board = new([Column("todo", "a", "b", "c"), Column("doing", "d"), Column("done") with { IsDone = true }]);

    [Theory]
    [InlineData("a", "todo", 1, "b,a,c")]
    [InlineData("a", "todo", 2, "b,c,a")]
    [InlineData("c", "todo", 0, "c,a,b")]
    [InlineData("a", "todo", 99, "b,c,a")]
    [InlineData("a", "doing", 0, "a,d")]
    [InlineData("a", "doing", 1, "d,a")]
    public void Card_lands_at_the_index_among_the_other_cards(string card, string column, int index, string expected)
    {
        var moved = _board.Move(Id(card), Id(column), index)!;

        Assert.Equal(expected, string.Join(',', moved.Columns.Single(c => c.Name == column).Cards.Select(c => c.Text)));
    }

    [Fact]
    public void Counts_follow_the_card()
    {
        var moved = _board.Move(Id("a"), Id("doing"), 0)!;

        Assert.Equal([2, 2, 0], moved.Columns.Select(column => column.CardCount));
    }

    [Fact]
    public void Done_column_completes_the_card_and_leaving_it_reopens_the_card()
    {
        var done = _board.Move(Id("a"), Id("done"), 0)!;
        Assert.True(done.Columns[2].Cards[0].IsCompleted);

        Assert.False(done.Move(Id("a"), Id("todo"), 0)!.Columns[0].Cards[0].IsCompleted);
    }

    [Fact]
    public void Moving_to_the_same_place_or_an_unknown_one_changes_nothing()
    {
        Assert.Null(_board.Move(Id("b"), Id("todo"), 1));
        Assert.Null(_board.Move(Id("nope"), Id("todo"), 1));
        Assert.Null(_board.Move(Id("a"), Id("nope"), 1));
    }

    [Fact]
    public void Columns_move_one_place_until_the_edge()
    {
        Assert.Equal([Id("doing"), Id("todo"), Id("done")], _board.MoveColumn(Id("doing"), -1));
        Assert.Null(_board.MoveColumn(Id("todo"), -1));
        Assert.Null(_board.MoveColumn(Id("done"), 1));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(4, false)]
    [InlineData(3, true)]
    [InlineData(2, true)]
    public void Column_is_full_at_its_limit(int? limit, bool expected)
    {
        Assert.Equal(expected, (_board.Columns[0] with { WipLimit = limit }).IsFull);
    }

    private static BoardColumn Column(string name, params string[] cards) => new()
    {
        Id = Id(name),
        Version = "AAAB",
        Name = name,
        CardCount = cards.Length,
        Cards = [.. cards.Select(card => new TodoItem { Id = Id(card), Version = "AAAB", Text = card })]
    };

    private static Guid Id(string name) => new(name.PadRight(16)[..16].Select(c => (byte)c).ToArray());
}
