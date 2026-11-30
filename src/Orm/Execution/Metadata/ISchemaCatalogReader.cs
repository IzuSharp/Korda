using System.Data.Common;
using Korda.Orm.Schema;

namespace Korda.Orm.Execution.Metadata;

/// <summary>Reads catalog metadata from a caller-owned open connection.</summary>
public interface ISchemaCatalogReader
{
    /// <summary>Reads an offline snapshot using the supplied selection and generation options.</summary>
    Task<SchemaSnapshot> ReadAsync(DbConnection connection, SchemaReadOptions options,
        CancellationToken cancellationToken = default);
}
