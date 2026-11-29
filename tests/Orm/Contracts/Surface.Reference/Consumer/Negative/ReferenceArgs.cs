using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Compilation;

public sealed class ReferenceArgs { public static Type Invalid() => typeof(CompiledArgumentFactory<string>); } // CS0453
