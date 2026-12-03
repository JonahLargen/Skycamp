using CsCheck;
using Skycamp.ApiService.Common.Boards;

namespace Skycamp.ApiService.Tests.Boards;

public sealed class RankTests
{
    // Each number picks where the next card goes. Zero puts it first, the highest puts it last.
    private static readonly Gen<int[]> _insertions = Gen.Int[0, int.MaxValue].Array[1, 200];

    [Fact]
    public void Inserted_ranks_follow_the_order_of_the_cards()
    {
        _insertions.Sample(insertions =>
        {
            var cards = new List<(int Id, string Rank)>();

            foreach (var (id, insertion) in insertions.Index())
            {
                Insert(cards, insertion % (cards.Count + 1), id);
            }

            AssertOrdered(cards);
        });
    }

    // The worst case, because every card halves the same gap.
    [Fact]
    public void Inserting_at_one_place_spreads_the_cards_and_keeps_their_order()
    {
        Gen.Int[0, 5].Select(Gen.Int[0, 1], Gen.Int[150, 400]).Sample((at, side, count) =>
        {
            var cards = new List<(int Id, string Rank)>();

            for (var id = 0; id < 6; id++)
            {
                Insert(cards, cards.Count, id);
            }

            var spreads = Enumerable.Range(6, count).Sum(id => Insert(cards, at + side + (side * (id - 6)), id));

            Assert.True(spreads > 0 || at + side is 0 or 6, $"{spreads} spreads at {at} {side}");
            AssertOrdered(cards);
        });
    }

    [Fact]
    public void Moving_cards_around_keeps_every_card_once()
    {
        Gen.Select(Gen.Int[2, 30], _insertions).Sample((size, moves) =>
        {
            var cards = Rank.Spread(size).Select((rank, id) => (Id: id, Rank: rank)).ToList();
            var expected = cards.Select(c => c.Id).ToList();

            foreach (var move in moves)
            {
                var from = move % size;
                var to = move / size % size;
                var id = cards[from].Id;

                cards.RemoveAt(from);
                expected.RemoveAt(from);
                Insert(cards, to, id);
                expected.Insert(to, id);
            }

            AssertOrdered(cards);
            Assert.Equal(expected, cards.Select(c => c.Id));
        });
    }

    [Fact]
    public void Spread_ranks_are_ordered_and_leave_out_the_avoided_one()
    {
        Gen.Select(Gen.Int[1, 2000], Gen.Int[0, 3000]).Sample((count, index) =>
        {
            var plain = Rank.Spread(count);
            var avoided = plain[index % count];
            var ranks = Rank.Spread(count, avoided);

            Assert.Equal(count, ranks.Distinct().Count());
            Assert.Equal(ranks.Order(StringComparer.Ordinal), ranks);
            Assert.DoesNotContain(avoided, ranks);
        });
    }

    [Fact]
    public void Ends_of_the_range_have_no_room()
    {
        Assert.Null(Rank.Between("FFFFFFFF", after: null));
        Assert.Null(Rank.Between(before: null, "00000001"));
        Assert.Null(Rank.Between(new string('8', Rank.MaxLength - 1) + "1", new string('8', Rank.MaxLength - 1) + "2"));
    }

    [Fact]
    public void Neighbors_in_the_wrong_order_are_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Rank.Between("80000400", "80000000"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Rank.Between("80000000", "80000000"));
    }

    // Returns the number of times the cards had to be spread out.
    private static int Insert(List<(int Id, string Rank)> cards, int index, int id)
    {
        var spreads = 0;
        string? rank;

        while ((rank = Rank.Between(RankAt(index - 1), RankAt(index))) is null)
        {
            Assert.Equal(1, ++spreads);
            var ranks = Rank.Spread(cards.Count);

            for (var i = 0; i < cards.Count; i++)
            {
                cards[i] = (cards[i].Id, ranks[i]);
            }
        }

        cards.Insert(index, (id, rank));

        return spreads;

        string? RankAt(int i) => i >= 0 && i < cards.Count ? cards[i].Rank : null;
    }

    private static void AssertOrdered(List<(int Id, string Rank)> cards)
    {
        Assert.All(cards, c => Assert.InRange(c.Rank.Length, 1, Rank.MaxLength));

        for (var i = 1; i < cards.Count; i++)
        {
            Assert.True(string.CompareOrdinal(cards[i - 1].Rank, cards[i].Rank) < 0, $"{cards[i - 1].Rank} {cards[i].Rank}");
        }
    }
}
