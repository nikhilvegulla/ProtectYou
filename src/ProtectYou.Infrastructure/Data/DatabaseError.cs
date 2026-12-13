using Microsoft.Data.SqlClient;

namespace ProtectYou.Infrastructure.Data;

/// <summary>What kind of database failure an exception represents, as far as a caller needs to know.</summary>
public enum DatabaseErrorKind
{
    /// <summary>Not a recognised database error.</summary>
    None,

    /// <summary>Deadlock victim, lock timeout or command timeout: the work was rolled back and may succeed if retried.</summary>
    Transient,

    /// <summary>The database could not be reached or opened (server down, database missing, login refused).</summary>
    Unavailable,

    /// <summary>A unique or primary key was violated, typically by a concurrent request writing the same record.</summary>
    UniqueKeyViolation
}

/// <summary>
/// Classifies SQL Server exceptions so the API can answer with a meaningful status code without knowing
/// SQL Server error numbers. Searches the inner-exception chain, because callers may wrap the exception.
/// </summary>
public static class DatabaseError
{
    // https://learn.microsoft.com/sql/relational-databases/errors-events/database-engine-events-and-errors
    private static readonly HashSet<int> TransientNumbers =
    [
        -2,     // Command timeout (client side).
        1205,   // Chosen as deadlock victim.
        1222    // Lock request timeout.
    ];

    private static readonly HashSet<int> UnavailableNumbers =
    [
        -1, 2, 53,      // Server not found or not accessible.
        233, 10053, 10054, 10060, 10061, // Connection closed, reset, timed out or refused.
        4060,           // Cannot open the database requested by the login.
        18456,          // Login failed.
        40613           // Azure SQL database not currently available.
    ];

    private static readonly HashSet<int> UniqueKeyNumbers =
    [
        2601,   // Duplicate key in a unique index.
        2627    // Violation of a PRIMARY KEY or UNIQUE constraint.
    ];

    public static DatabaseErrorKind Classify(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sql)
            {
                return Classify(sql);
            }
        }

        return DatabaseErrorKind.None;
    }

    private static DatabaseErrorKind Classify(SqlException exception)
    {
        // A SqlException can carry several errors; the most specific recognised one decides.
        IEnumerable<int> numbers = exception.Errors.Cast<SqlError>().Select(e => e.Number).Append(exception.Number);

        foreach (int number in numbers)
        {
            if (UniqueKeyNumbers.Contains(number))
            {
                return DatabaseErrorKind.UniqueKeyViolation;
            }

            if (TransientNumbers.Contains(number))
            {
                return DatabaseErrorKind.Transient;
            }

            if (UnavailableNumbers.Contains(number))
            {
                return DatabaseErrorKind.Unavailable;
            }
        }

        return DatabaseErrorKind.None;
    }
}
