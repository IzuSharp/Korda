using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Schema;
using Microsoft.CodeAnalysis.CSharp;

namespace Korda.Orm.SchemaTool;

internal sealed record AcquireOptions(DatabaseFamily Family, string ProfileId, string EnvironmentName, string Output,
    ImmutableArray<SchemaNameFilter> Includes, ImmutableArray<SchemaNameFilter> Excludes,
    SchemaGenerationOptions Generation, UnresolvedTypePolicy Unresolved, ImmutableArray<SchemaOverride> Overrides)
{
    internal static AcquireOptions Parse(string[] args)
    {
        var options = new Dictionary<string,string>(StringComparer.Ordinal);
        var includes = ImmutableArray.CreateBuilder<SchemaNameFilter>();
        var excludes = ImmutableArray.CreateBuilder<SchemaNameFilter>();
        for (int i = 1; i < args.Length; i += 2)
        {
            if (i + 1 == args.Length || string.IsNullOrWhiteSpace(args[i + 1]) || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException();
            switch (args[i])
            {
                case "--include": includes.Add(Filter(args[i + 1])); break;
                case "--exclude": excludes.Add(Filter(args[i + 1])); break;
                case "--provider": case "--profile": case "--connection-env": case "--output":
                case "--overrides": case "--namespace": case "--rows": case "--mappings": case "--unresolved":
                    if (!options.TryAdd(args[i], args[i + 1])) throw new ArgumentException();
                    break;
                default: throw new ArgumentException();
            }
        }
        string Required(string key) => options.TryGetValue(key, out var value) ? value : throw new ArgumentException();
        (DatabaseFamily family, string profile) = Required("--provider") switch
        {
            "postgresql" => (DatabaseFamily.PostgreSql, "postgres-18"), "sqlite" => (DatabaseFamily.Sqlite, "sqlite-3.45"),
            "mysql" => (DatabaseFamily.MySql, "mysql-8.4"), "mariadb" => (DatabaseFamily.MariaDb, "mariadb-11.8"),
            _ => throw new ArgumentException()
        };
        if (Required("--profile") != profile) throw new ArgumentException();
        var ns = options.GetValueOrDefault("--namespace", "Korda.Generated");
        bool Flag(string key) => options.GetValueOrDefault(key, "true") switch
        { "true" => true, "false" => false, _ => throw new ArgumentException() };
        var generation = new SchemaGenerationOptions(ns, Flag("--rows"), Flag("--mappings"));
        if (!ns.Split('.').All(SyntaxFacts.IsValidIdentifier) || generation.GenerateMappings && !generation.GenerateRows)
            throw new ArgumentException();
        var unresolved = options.GetValueOrDefault("--unresolved", "error") switch
        { "record" => UnresolvedTypePolicy.Record, "error" => UnresolvedTypePolicy.Error, _ => throw new ArgumentException() };
        string output = Path.GetFullPath(Required("--output"));
        if (Directory.Exists(output) || new FileInfo(output).LinkTarget != null) throw new ArgumentException();
        ImmutableArray<SchemaOverride> overrides = [];
        if (options.TryGetValue("--overrides", out var file))
        {
            if (Path.GetFullPath(file) == output) throw new ArgumentException();
            overrides = ReadOverrides(File.ReadAllBytes(file));
        }
        return new(family, profile, Required("--connection-env"), output, includes.ToImmutable(), excludes.ToImmutable(),
            generation, unresolved, overrides);
    }

    private static SchemaNameFilter Filter(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() != 3) throw new ArgumentException();
        string? Pattern(JsonElement item)
        {
            var text = item.GetString();
            if (text != null)
                for (int i = 0; i < text.Length; i++)
                    if (text[i] == '\\' && (++i == text.Length || text[i] is not ('*' or '\\'))) throw new ArgumentException();
            return text;
        }
        string? name = Pattern(root[2]);
        if (string.IsNullOrEmpty(name)) throw new ArgumentException();
        return new(Pattern(root[0]), Pattern(root[1]), name);
    }

    private static ImmutableArray<SchemaOverride> ReadOverrides(byte[] bytes)
    {
        using var doc = JsonDocument.Parse(bytes);
        var root = doc.RootElement;
        Fields(root, "formatVersion", "overrides");
        if (!root.GetProperty("formatVersion").TryGetInt32(out int version) || version != 1) throw new ArgumentException();
        var result = ImmutableArray.CreateBuilder<SchemaOverride>();
        var targets = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in root.GetProperty("overrides").EnumerateArray())
        {
            Fields(entry, "target", "clrName", "typeBinding");
            string target = Text(entry, "target");
            if (!targets.Add(target)) throw new ArgumentException();
            var type = entry.GetProperty("typeBinding");
            SchemaTypeBinding? binding = null;
            if (type.ValueKind != JsonValueKind.Null)
            {
                Fields(type, "clrTypeName", "sqlTypeMember", "codecId");
                binding = new(Text(type, "clrTypeName"), Text(type, "sqlTypeMember"), type.GetProperty("codecId").GetString());
            }
            result.Add(new(new(target), entry.GetProperty("clrName").GetString(), binding));
        }
        return result.ToImmutable();
    }

    private static string Text(JsonElement element, string key)
        => element.GetProperty(key).GetString() is { Length: > 0 } s ? s : throw new ArgumentException();
    private static void Fields(JsonElement element, params string[] names)
    {
        var remaining = new HashSet<string>(names, StringComparer.Ordinal);
        if (element.ValueKind != JsonValueKind.Object || element.EnumerateObject().Any(p => !remaining.Remove(p.Name)) ||
            remaining.Count != 0) throw new ArgumentException();
    }
}
