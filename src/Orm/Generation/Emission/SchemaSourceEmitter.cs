using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Korda.Orm.Generation.Model;
using Korda.Orm.Schema;
using static Korda.Orm.Generation.Emission.SchemaDeclarationWriter;

namespace Korda.Orm.Generation.Emission;

internal sealed record GeneratedSource(string HintName, string Text);

internal static partial class SchemaSourceEmitter
{
    internal static ImmutableArray<GeneratedSource> Generate(SchemaSnapshot snapshot)
    {
        if (snapshot.Generation.GenerateMappings)
            throw new InvalidOperationException("Schema mappings require the target row mapping context.");
        return GenerateDeclarations(snapshot);
    }

    internal static ImmutableArray<GeneratedSource> GenerateDeclarations(SchemaSnapshot snapshot)
    {
        var plan = SchemaPlanBuilder.Build(snapshot);
        var result = ImmutableArray.CreateBuilder<GeneratedSource>();
        var metadata = new StringBuilder();
        foreach (var chunk in global::Korda.Orm.Schema.SchemaMetadata.Create(snapshot))
            metadata.AppendLine($"[assembly: global::Korda.Orm.CompiledSchemaAttribute({Literal(chunk.SchemaId)}, {Literal(chunk.CanonicalHash)}, " +
                $"{Number(chunk.ChunkIndex)}, {Number(chunk.ChunkCount)}, {Literal(chunk.CanonicalJsonChunk)})]");
        result.Add(Source("schema", plan.Namespace, metadata));

        var tables = new StringBuilder($"namespace {plan.Namespace};\npublic static class Tables\n{{\n");
        foreach (var table in plan.Tables)
        {
            string wrapper = $"global::{plan.Namespace}.TableRefs.{table.Name}";
            string qualified = List(new[] { table.Relation.Name.Schema, table.Relation.Name.Name }
                .Where(n => n != null), Literal);
            var columns = table.Relation.Columns.ToDictionary(c => c.Id);
            string Key(SchemaKey key) => $"new({List(key.Columns, id => Literal(columns[id].Name))}, " +
                $"{Bool(key.Kind == SchemaKeyKind.Primary)}, {Bool(key.Columns.All(id => !columns[id].Nullable))})";
            var keys = table.Relation.Keys.OrderBy(k => k.Id.Value, StringComparer.Ordinal);
            tables.AppendLine($"    public static {wrapper} {table.Name} {{ get; }} = new(global::Korda.Orm.Table.Define(new({qualified}), {List(keys, Key)}));");
            result.Add(Source("table", table.Relation.Id.Value + "|" + plan.Namespace, Wrapper(plan.Namespace, table)));
            if (snapshot.Generation.GenerateRows)
            {
                var arguments = string.Join(", ", table.Columns.Select(c => c.Carrier + " " + c.Name));
                result.Add(Source("row", table.Relation.Id.Value + "|" + plan.Namespace, new StringBuilder(
                    $"namespace {plan.Namespace}.Rows;\npublic sealed record @{table.Name.TrimStart('@')}({arguments});\n")));
            }
        }
        result.Add(Source("tables", plan.Namespace, tables.AppendLine("}")));
        var typeNames = new HashSet<string>(snapshot.Types.Select(t => plan.Names[t.Id].TrimStart('@')), StringComparer.Ordinal);
        foreach (var type in snapshot.Types.Where(t => t.Kind == SchemaTypeKind.Enum).OrderBy(t => t.Id.Value, StringComparer.Ordinal))
        {
            var name = plan.Names[type.Id];
            var code = new StringBuilder($"namespace {plan.Namespace}.Types;\npublic enum @{name.TrimStart('@')}\n{{\n");
            foreach (var label in type.EnumLabels)
                code.AppendLine("    " + plan.Names[SchemaIdentity.EnumLabel(type.Id, label)] + ",");
            code.AppendLine("}");
            string labels = name.TrimStart('@') + "Labels";
            while (!typeNames.Add(labels)) labels += "_";
            code.AppendLine($"public static class {labels}\n{{");
            code.AppendLine($"    public static global::System.Collections.Immutable.ImmutableArray<({name} Value, string Label)> Values {{ get; }} =");
            code.AppendLine("    [");
            foreach (string label in type.EnumLabels)
                code.AppendLine($"        ({name}.{plan.Names[SchemaIdentity.EnumLabel(type.Id, label)]}, {Literal(label)}),");
            code.AppendLine("    ];");
            code.AppendLine("}");
            result.Add(Source("enum", type.Id.Value + "|" + plan.Namespace, code));
        }
        return result.ToImmutable();
    }

    private static StringBuilder Wrapper(string ns, SchemaTablePlan table)
    {
        var code = new StringBuilder($"namespace {ns}.TableRefs;\npublic sealed class @{table.Name.TrimStart('@')}\n{{\n");
        code.AppendLine("    public global::Korda.Orm.Table Table { get; }");
        code.AppendLine($"    public static global::Korda.Orm.Schema.SchemaRelation Metadata {{ get; }} = {Relation(table.Relation)};");
        foreach (var column in table.Columns)
            code.AppendLine($"    public global::Korda.Orm.Field<{column.Carrier}> {column.Name} {{ get; }}");
        code.AppendLine($"    internal {table.Name}(global::Korda.Orm.Table table)\n    {{");

        foreach (var c in table.Columns)
        {
            var f = c.Column.Facets;
            string member = c.Member.StartsWith("global::", StringComparison.Ordinal) ? c.Member : "global::" + c.Member;
            code.AppendLine($"        this.{c.Name} = table.Column({Literal(c.Column.Name)}, Refine<{c.Carrier}>({member}, " +
                $"{Literal(c.SqlIdentity)}, {Bool(c.Column.Nullable)}, {Number(f.Length ?? c.TypeFacets.Length)}, {Number(f.FractionalSeconds ?? f.Precision ?? c.TypeFacets.FractionalSeconds ?? c.TypeFacets.Precision)}, " +
                $"{Number(f.Scale ?? c.TypeFacets.Scale)}), {Literal(c.Codec)});");
        }
        code.AppendLine(table.Columns.IsEmpty ? "        Table = table;" :
            "        Table = table.WithColumns(" + string.Join(", ", table.Columns.Select(c => "this." + c.Name)) + ");");
        if (table.Columns.Length != 0)
            code.AppendLine(@"        static global::Korda.Orm.SqlType<T> Refine<T>(global::Korda.Orm.SqlType<T> source,
        string? identity, bool nullable, int? length, int? precision, int? scale)
    {
        var declared = source.Descriptor;
        // Catalog precision for integer and floating-point storage describes the wire type.
        // Only facets applicable to the closed logical declaration constrain a parameter.
        var facets = declared.Id.Value switch
        {
            ""text"" or ""binary"" => declared.Facets with { Length = length ?? declared.Facets.Length },
            ""decimal"" => declared.Facets with { Precision = precision ?? declared.Facets.Precision, Scale = scale ?? declared.Facets.Scale },
            ""timestamp"" or ""timestamptz"" or ""time"" or ""timetz"" or ""interval-day-second"" =>
                declared.Facets with { Precision = precision ?? declared.Facets.Precision },
            _ => declared.Facets
        };
        var type = new global::Korda.Orm.SqlTypeDescriptor(identity == null ? declared.Id : new(identity),
            typeof(T), nullable ? global::Korda.Orm.SqlNullability.Nullable : global::Korda.Orm.SqlNullability.NonNull, facets);
        return global::Korda.Orm.SqlTypes.Define<T>(type, source);
    }");
        code.AppendLine("    }");
        code.AppendLine($"    public {table.Name} As(string alias) => new(Table.As(alias));");
        return code.AppendLine("}");
    }

    private static GeneratedSource Source(string role, string identity, StringBuilder text)
    {
        using var sha = SHA256.Create();
        var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(identity));
        string hex = BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        string source = "// <auto-generated/>\n#nullable enable\n" + text.ToString().Replace("\r\n", "\n");
        return new(role + "_" + hex + ".g.cs", source);
    }
}
