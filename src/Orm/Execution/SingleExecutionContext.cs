using System.Data;
using System.Data.Common;

namespace Korda.Orm.Execution;

internal readonly record struct SingleExecutionContext(DbConnection Connection, DbTransaction? Transaction,
    string Sql, CommandType CommandType, int TimeoutSeconds, ProviderServices Services, PendingOutputValues Outputs,
    bool RequiresZeroRowsets = false, Func<DbCommand, DbCommand>? OwnCommand = null);
