using System.Net;
using Korda.Orm;

internal readonly record struct ClientHost(SqlInet Address);
internal readonly record struct ClientPrefix(IPNetwork Network);
