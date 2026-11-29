using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Compilation;

public static class ConstructEntry { public static ExecutionCommand Create() => new(); } // CS1729
