using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Compilation;

public static class WrongRowDegree { public static Condition Apply(RowExpression<int, long> left, RowExpression<int, long, int> right) => left.Eq(right); } // CS1929
