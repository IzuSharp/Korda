using System.Globalization;
using System.Text.Json;

namespace Korda.Orm;

internal static class SqliteJsonFixedInput
{
    internal static bool IsChoice(SqlNode document) => document is NullabilityNode { ConversionId: null } nullable
        ? IsChoice(nullable.Value)
        : document is CaseNode or FunctionNode { Function: FunctionId.Coalesce };

    // CASE and COALESCE preserve the selected document. An omitted ELSE produces
    // a SQL NULL document, which cannot introduce an item of a different type.
    internal static bool EveryBranch(SqlNode document, Func<SqlNode, bool> accepts) => document switch
    {
        NullabilityNode { ConversionId: null } nullable => EveryBranch(nullable.Value, accepts),
        FunctionNode { Function: FunctionId.Coalesce, ConversionId: null, Distinct: false } coalesce =>
            coalesce.Arguments.Length >= 2 && coalesce.Arguments.All(value => EveryBranch(value, accepts)),
        CaseNode { ConversionId: null } choice => !choice.Branches.IsEmpty &&
            choice.Branches.All(branch => EveryBranch(branch.Result, accepts)) &&
            (choice.Else is null || EveryBranch(choice.Else, accepts)),
        _ => accepts(document)
    };

    internal static bool StoredNumericChoice(SqlNode source) => IsChoice(source) && EveryBranch(source, branch =>
        (branch is ParameterNode { ConversionId: null } or ColumnNode or NamedFunctionNode { Category: FunctionCategory.Scalar }
            or LiteralNode { Value: TypedLiteral.NullValue }) && SqlSemanticBuilder.RelationalFieldType(branch) is { } type &&
        (type == Sql.JsonType.Descriptor || type == Sql.NullableJsonType.Descriptor));

    // A root, member or index can select any scalar leaf of a nested document.
    // QUERY casts that admit one serialized item can require singleton arrays.
    internal static bool EveryScalarLeaf(SqlNode document, Func<SqlNode, bool> accepts, bool singletonArraysOnly = false)
    {
        return EveryBranch(document, Inspect);

        bool Inspect(SqlNode leaf) => leaf switch
        {
            JsonConstructionNode { Operation: FunctionId.JsonArray, Returning: null } array =>
                (!singletonArraysOnly || array.Arguments.Length <= 1) &&
                array.Arguments.All(value => EveryScalarLeaf(value, accepts, singletonArraysOnly)),
            JsonConstructionNode { Operation: FunctionId.JsonObject, Returning: null } obj when !singletonArraysOnly =>
                obj.Members.All(member => member.Key is LiteralNode { Value: TypedLiteral.TextValue } &&
                    EveryScalarLeaf(member.Value, accepts)),
            LiteralNode or ParameterNode => accepts(leaf),
            _ => false
        };
    }

    internal static SqlNode? Select(SqlNode document, IReadOnlyList<SqliteJsonSequenceWriter.Step> steps, bool allowScalarFilters = false, bool allowRowColumns = false, bool allowScalarChoices = false)
    {
        if (!KnownDocument(document, allowRowColumns, allowScalarChoices) || steps.Count == 0) return null;
        SqlNode? value = document;
        foreach (var step in steps)
        {
            // A filter can discard a proven scalar without changing the retained
            // item's type. Subsequent structural or transforming steps still fail.
            if (allowScalarFilters && FixedScalar(value, allowScalarChoices) && SqliteJsonFilter.IsFilter(step)) continue;
            if (value is not JsonConstructionNode constructor) return null;
            value = constructor.Operation switch
            {
                FunctionId.JsonObject when step.Kind == '.' => Member(constructor, step.Path),
                FunctionId.JsonArray when step.Kind == '[' => Element(constructor, step.Path),
                FunctionId.JsonArray when step.Kind == '*' && constructor.Arguments is [var only] => only,
                _ => null
            };
        }
        return FixedScalar(value, allowScalarChoices) || allowRowColumns && value is ColumnNode { ConversionId: null } ? value : null;
    }

    private static bool FixedScalar(SqlNode? value, bool allowChoices) =>
        value is LiteralNode or ParameterNode ||
        allowChoices && value is not null && IsChoice(value) && EveryBranch(value, branch => branch is LiteralNode or ParameterNode);

    // SQLite can skip evaluation only for a fixed tree. A caller rendering the entire
    // document in row scope can also inspect direct unconverted column operands.
    private static bool KnownDocument(SqlNode node, bool allowRowColumns, bool allowScalarChoices) => node switch
    {
        ColumnNode { ConversionId: null } => allowRowColumns,
        JsonConstructionNode { Operation: FunctionId.JsonObject, Returning: null } obj =>
            obj.Members.All(m => m.Key is LiteralNode { Value: TypedLiteral.TextValue } && KnownDocument(m.Value, allowRowColumns, allowScalarChoices)),
        JsonConstructionNode { Operation: FunctionId.JsonArray, Returning: null } array =>
            array.Arguments.All(item => KnownDocument(item, allowRowColumns, allowScalarChoices)),
        _ => FixedScalar(node, allowScalarChoices)
    };

    internal static string MemberName(string path)
    {
        string name = path[2..];
        if (name[0] != '"') return name;
        using var token = JsonDocument.Parse(name);
        return token.RootElement.GetString()!;
    }

    private static SqlNode? Member(JsonConstructionNode constructor, string path)
    {
        string name = MemberName(path);
        SqlNode? selected = null;
        foreach (var member in constructor.Members)
        {
            if (member.Key is not LiteralNode { Value: TypedLiteral.TextValue key }) return null;
            if (!string.Equals(name, key.Value, StringComparison.Ordinal)) continue;
            if (selected is not null) return null;
            selected = member.Value;
        }
        return selected;
    }

    private static SqlNode? Element(JsonConstructionNode constructor, string path)
    {
        int length = constructor.Arguments.Length;
        if (constructor.NullPolicy == DocumentNullPolicy.Absent && length > 1) return null;
        return ElementIndex(length, path) is int index ? constructor.Arguments[index] : null;
    }

    internal static int? ElementIndex(int length, string path)
    {
        // The path parser normalizes last-based subscripts to SQLite's [#-n].
        bool fromEnd = path.StartsWith("$[#-", StringComparison.Ordinal);
        int start = fromEnd ? 4 : 2;
        if (!int.TryParse(path.AsSpan(start, path.Length - start - 1), NumberStyles.None,
            CultureInfo.InvariantCulture, out int offset)) return null;
        int index = fromEnd ? length - offset : offset;
        return index >= 0 && index < length ? index : null;
    }

}
