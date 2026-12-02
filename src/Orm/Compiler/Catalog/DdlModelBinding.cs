using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class DdlModelBinding
{
    private const string Owner = "Korda.Orm.DdlModel";
    private const string Prefix = "Korda.Orm.DdlBuilder";
    private const string Marker = "Korda.Orm.Ddl.";
    private sealed record Shape(string Receiver, string GetterType, string SetterType, string[] Operations, string? GetterOperand = null);
    private static readonly Dictionary<string, Shape> Methods = CreateMethods();

    internal static bool Requires(string documentationId) => Methods.ContainsKey(documentationId);

    private static Dictionary<string, Shape> CreateMethods()
    {
        var methods = new Dictionary<string, Shape>(StringComparer.Ordinal);
        (string Name, string Family)[] objects = [
            ("Table", "d01"), ("Database", "d02"), ("Schema", "d02"), ("Domain", "d03"),
            ("Type", "d03"), ("Index", "d04"), ("View", "d05"), ("Sequence", "d06")];
        foreach (var verb in new[] { "Create", "Alter", "Drop" })
        {
            string[] operations = [.. objects.Where(o => verb != "Alter" || o.Name != "Table")
                .Select(o => $"model.{o.Family}.{verb.ToLowerInvariant()}{o.Name.ToLowerInvariant()}")];
            Add(verb == "Create" ? "IfNotExists" : "IfExists", Marker + verb, "!!0", "System.Boolean", "System.Boolean", operations);
        }
        foreach (var (name, suffix, read, write) in new[] {
            ("Database", "Database", "Korda.Orm.SqlName", "Korda.Orm.SqlName"),
            ("Schema", "Schema", "Korda.Orm.SqlName", "Korda.Orm.SqlName"),
            ("Domain", "Domain", "Korda.Orm.SqlDomainDeclaration", "Korda.Orm.SqlDomainDeclaration"),
            ("Index", "Index", "Korda.Orm.SqlIndex", "Korda.Orm.SqlIndex"),
            ("View", "View", "Korda.Orm.Table", "Korda.Orm.Table"),
            ("MaterializedView", "View", "Korda.Orm.Table", "Korda.Orm.Table"),
            ("View", "Materialized", "System.Boolean", "System.Boolean"),
            ("MaterializedView", "Materialized", "System.Boolean", "System.Boolean") })
        {
            var ordinary = name == "MaterializedView" ? "View" : name;
            string family = objects.Single(o => o.Name == ordinary).Family;
            Add(suffix, "!!0", Marker + name, read, write, [.. new[] { "alter", "create", "drop" }
                .Select(verb => $"model.{family}.{verb}{ordinary.ToLowerInvariant()}")]);
        }
        string[] privilegeOperations = ["model.d09.grant", "model.d09.revoke"];
        Add("On", "!!0", Marker + "PrivilegeTarget", "Korda.Orm.SqlName", "Korda.Orm.Table", privilegeOperations);
        Add("Privileges", "!!0", Marker + "PrivilegeTarget", "System.Collections.Immutable.ImmutableArray`1<Korda.Orm.SqlPrivilege>",
            "System.Collections.Generic.IEnumerable`1<Korda.Orm.SqlPrivilege>", privilegeOperations, "System.Collections.Generic.IEnumerable{Korda.Orm.SqlPrivilege}");
        const string sequence = "Korda.Orm.SqlSequence`1<!!1>";
        const string sequenceReceiver = Prefix + "`2<!!0,Korda.Orm.Ddl.Sequence>";
        var sequenceShape = new Shape(sequenceReceiver, sequence, sequence,
            ["model.d06.altersequence", "model.d06.createsequence", "model.d06.dropsequence"], "Korda.Orm.SqlType`1<!!1>");
        const string target = "Korda.Orm.DdlBuilder{``0,Korda.Orm.Ddl.Sequence}";
        methods.Add($"M:{Owner}.GetSequence``2({target},Korda.Orm.SqlType{{``1}})", sequenceShape);
        methods.Add($"M:{Owner}.WithSequence``2({target},Korda.Orm.SqlSequence{{``1}})", sequenceShape);
        return methods;

        void Add(string suffix, string verb, string target, string read, string write, string[] operations, string? writeXml = null)
        {
            string receiver = $"{Prefix}`2<{verb},{target}>";
            string xml = Prefix + "{" + (verb + "," + target).Replace("!!0", "``0") + "}";
            var shape = new Shape(receiver, read, write, operations.Order(StringComparer.Ordinal).ToArray());
            methods.Add($"M:{Owner}.Get{suffix}``1({xml})", shape);
            methods.Add($"M:{Owner}.With{suffix}``1({xml},{writeXml ?? write})", shape);
        }
    }

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity method)
    {
        var shape = Methods[method.DocumentationId];
        bool setter = method.MethodName.StartsWith("With", StringComparison.Ordinal);
        string[] parameters = setter ? [shape.Receiver, shape.SetterType] :
            shape.GetterOperand is { } operand ? [shape.Receiver, operand] : [shape.Receiver];
        int arity = shape.GetterOperand is null ? 1 : 2;
        string recipe = Owner + "." + method.MethodName;
        if (method.Assembly != "Korda.Orm.Language, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null" ||
            method.DeclaringType != Owner || method.GenericArity != arity || !method.DocumentationId.StartsWith($"M:{recipe}``{arity}(", StringComparison.Ordinal) ||
            !method.ParameterTypes.SequenceEqual(parameters) || !method.RefKinds.SequenceEqual(parameters.Select(_ => "none")) ||
            method.ReturnType != (setter ? shape.Receiver : shape.GetterType) ||
            row.GetProperty("ReceiverRole").GetString() != "DdlBuilder" ||
            row.GetProperty("ResultRuleId").GetString() != (setter ? "ddl.builder" : "ddl.inspection") ||
            row.GetProperty("SemanticRecipeId").GetString() != recipe || row.GetProperty("ReplayRecipeId").GetString() != recipe ||
            row.GetProperty("OperationId").ValueKind != JsonValueKind.Null || row.GetProperty("AvailabilityId").ValueKind != JsonValueKind.Null)
            throw CatalogValidator.Invalid("The DDL model signature or recipe does not match its receiver contract.");
        var entries = row.GetProperty("ReceiverOperations").EnumerateArray().ToArray();
        if (entries.Length != shape.Operations.Length) throw CatalogValidator.Invalid("Incomplete DDL model receiver table.");
        var routes = ImmutableArray.CreateBuilder<ReceiverOperation>(entries.Length);
        foreach (var (entry, prefix) in entries.Zip(shape.Operations))
        {
            string kind = prefix[(prefix.LastIndexOf('.') + 1)..];
            string operation = prefix + "." + method.MethodName;
            CatalogValidator.Keys(entry, "ReceiverKind", "OperationId", "AvailabilityId");
            if (entry.GetProperty("ReceiverKind").GetString() != kind || entry.GetProperty("OperationId").GetString() != operation ||
                entry.GetProperty("AvailabilityId").GetString() != operation)
                throw CatalogValidator.Invalid("Incorrect DDL model receiver kind, operation or availability.");
            routes.Add(new(kind, operation, operation));
        }
        return routes.MoveToImmutable();
    }
}
