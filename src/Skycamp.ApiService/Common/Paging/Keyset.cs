using System.Linq.Expressions;

namespace Skycamp.ApiService.Common.Paging;

// Orders by a list of columns and continues after the values of the last row seen. The columns must be unique together.
public sealed class Keyset<T>
{
    private readonly List<Func<IQueryable<T>, bool, IQueryable<T>>> _orderings = [];
    private readonly List<(Expression Column, Expression Value, bool IsTrue)> _columns = [];
    private readonly ParameterExpression _row = Expression.Parameter(typeof(T), "row");

    // The value may be anything on the first page.
    public Keyset<T> By<TColumn>(Expression<Func<T, TColumn>> column, TColumn value)
    {
        var isFirst = _orderings.Count == 0;

        _orderings.Add((query, isDescending) => (isFirst, isDescending) switch
        {
            (true, false) => query.OrderBy(column),
            (true, true) => query.OrderByDescending(column),
            (false, false) => ((IOrderedQueryable<T>)query).ThenBy(column),
            (false, true) => ((IOrderedQueryable<T>)query).ThenByDescending(column)
        });

        // A captured value becomes a query parameter, while a plain constant would end up in the SQL text.
        var box = new Box<TColumn>(value);
        _columns.Add((
            new ParameterReplacer(column.Parameters[0], _row).Visit(column.Body),
            Expression.Property(Expression.Constant(box), nameof(Box<>.Value)),
            value is true));

        return this;
    }

    public IQueryable<T> Apply(IQueryable<T> query, bool isDescending, bool isFirstPage)
    {
        if (!isFirstPage)
        {
            query = query.Where(Expression.Lambda<Func<T, bool>>(After(isDescending), _row));
        }

        return _orderings.Aggregate(query, (current, order) => order(current, isDescending));
    }

    // (a > x) OR (a = x AND b > y) OR (a = x AND b = y AND c > z)
    private Expression After(bool isDescending)
    {
        Expression? result = null;

        for (var i = 0; i < _columns.Count; i++)
        {
            var step = IsBeyond(_columns[i], isDescending);

            for (var j = i - 1; j >= 0; j--)
            {
                step = Expression.AndAlso(Expression.Equal(_columns[j].Column, _columns[j].Value), step);
            }

            result = result is null ? step : Expression.OrElse(result, step);
        }

        return result!;
    }

    private static Expression IsBeyond((Expression Column, Expression Value, bool IsTrue) c, bool isDescending)
    {
        if (c.Column.Type == typeof(bool))
        {
            // False sorts before true.
            return c.IsTrue == isDescending ? Expression.Equal(c.Column, Expression.Constant(!isDescending)) : Expression.Constant(false);
        }

        var (left, right) = c.Column.Type == typeof(string)
            ? (Expression.Call(typeof(string), nameof(string.Compare), null, c.Column, c.Value), Expression.Constant(0))
            : (c.Column, c.Value);

        return isDescending ? Expression.LessThan(left, right) : Expression.GreaterThan(left, right);
    }

    private sealed record Box<TValue>(TValue Value);

    private sealed class ParameterReplacer(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : node;
    }
}
