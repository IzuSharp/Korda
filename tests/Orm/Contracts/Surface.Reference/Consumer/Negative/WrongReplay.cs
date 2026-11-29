using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Compilation;

public static class WrongReplay { public static Condition Apply(Field<long> value, ImmutableArray<CapturedParameter<string>> elements) => CompiledSqlValues.In(value, elements); } // CS0411
