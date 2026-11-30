using Microsoft.CodeAnalysis;

namespace Korda.Orm.Generation.Diagnostics;

internal static class OrmGeneratorDiagnostics
{
    internal static readonly DiagnosticDescriptor UnsupportedType = Rule("ORMGEN001", "Unsupported ORM row type");
    internal static readonly DiagnosticDescriptor Constructor = Rule("ORMGEN002", "Ambiguous or invalid row construction");
    internal static readonly DiagnosticDescriptor Alias = Rule("ORMGEN003", "Conflicting row member or alias");
    internal static readonly DiagnosticDescriptor Conversion = Rule("ORMGEN004", "Invalid row member conversion");
    internal static readonly DiagnosticDescriptor Unmapped = Rule("ORMGEN006", "No static mapping for this result");
    internal static readonly DiagnosticDescriptor Nullability = Rule("ORMGEN005", "Schema member nullability mismatch");
    internal static readonly DiagnosticDescriptor InvalidSchema = Rule("ORMGEN007", "Invalid schema input");
    internal static readonly DiagnosticDescriptor MissingExecution = Rule("ORMGEN008", "Schema mappings require Execution");
    internal static readonly DiagnosticDescriptor DuplicateSchema = Rule("ORMGEN009", "Duplicate schema ownership");
    internal static readonly DiagnosticDescriptor RuntimeType = Rule("ORMGEN010", "Runtime-only row selection");
    internal static readonly DiagnosticDescriptor InvalidMarker = Rule("ORMGEN011", "Invalid compiled mapping registration");

    internal static readonly DiagnosticDescriptor RawShape = Rule("ORMGEN012", "Unsupported Raw parameter shape");

    private static DiagnosticDescriptor Rule(string id, string title)
        => new(id, title, "{0}", "Korda.Orm", DiagnosticSeverity.Error, true);
}
