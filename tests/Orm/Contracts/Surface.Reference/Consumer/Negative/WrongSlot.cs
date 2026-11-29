using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Compilation;

public static class WrongSlot { public static Condition Bind(Field<long> f, Param<string> p) => f.Eq(p); } // CS1503
