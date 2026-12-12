using System.Data.Common;

namespace ProtectYou.Infrastructure.Data;

public interface IDbConnectionFactory
{
    /// <summary>
    /// Creates a new, unopened connection. The caller owns it and must dispose it.
    /// </summary>
    DbConnection CreateConnection();
}
