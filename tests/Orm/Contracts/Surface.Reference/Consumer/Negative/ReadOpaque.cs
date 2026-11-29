using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Compilation;

public static class ReadOpaque { public static T Read<T>(CapturedParameter<T> token) => token.Value; } // CS1061
