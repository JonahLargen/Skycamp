using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Skycamp.ApiService.Data;

public static class SqlErrors
{
    // Shared by foreign keys and check constraints.
    private const int ConstraintConflict = 547;
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    public static bool IsUniqueViolation(this DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: UniqueConstraintViolation or UniqueIndexViolation };

    public static bool IsForeignKeyViolation(this DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: ConstraintConflict } inner
        && !inner.Message.Contains("CHECK constraint", StringComparison.Ordinal);
}
