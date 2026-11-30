using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Korda.Orm.Generation.Model;
using Korda.Orm.Schema;

namespace Korda.Orm.Generation.Emission;

internal static partial class SchemaSourceEmitter
{
    internal static ImmutableArray<GeneratedSource> Generate(SchemaSnapshot snapshot, SchemaMappingContext context)
    {
        if (!snapshot.Generation.GenerateMappings) return Generate(snapshot);
        if (SchemaSnapshotCodec.Fingerprint(snapshot) != context.SnapshotHash ||
            context.Rows.Length != snapshot.Relations.Length)
            throw new ArgumentException("Schema mapping context belongs to a different snapshot.", nameof(context));
        var sources = GenerateDeclarations(snapshot).ToBuilder();
        string group = MappingIdentity.HashName(snapshot.Generation.Namespace);
        var initializer = new StringBuilder("namespace Korda.Orm.Generated;\n");
        initializer.AppendLine($"internal static class SchemaRegistrations_{group}\n{{");
        initializer.AppendLine("    [global::System.Runtime.CompilerServices.ModuleInitializer]");
        initializer.AppendLine("    internal static void Initialize()\n    {");
        foreach (var row in context.Rows.OrderBy(r => r.MetadataName, StringComparer.Ordinal))
        {
            string name = MappingIdentity.HashName(row.MetadataName);
            sources.Add(new("Row_" + name + ".g.cs", RowFactoryWriter.Emit(row)));
            initializer.AppendLine($"        RowRegistrar_{name}.EnsureRegistered();");
        }
        sources.Add(Source("schema_roots", group, initializer.AppendLine("    }\n}")));
        return sources.ToImmutable();
    }
}
