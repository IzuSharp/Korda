using System.Collections.Immutable;

namespace Korda.Orm;

internal static class MutationTail
{
    internal static (ImmutableArray<SortNode> Order, SqlNode? Limit) Get(DmlNode node) => node switch
    {
        UpdateNode update => (update.OrderBy, update.Limit),
        DeleteNode delete => (delete.OrderBy, delete.Limit),
        _ => throw DmlValidator.Invalid("MutationTail", "Expected an UPDATE or DELETE.")
    };

    internal static SortField[] Ordinals(int[] indexes)
    {
        ArgumentNullException.ThrowIfNull(indexes);
        return indexes.Select(index => index > 0 ? Sql.Literal(index, SqlTypes.Int32).Asc() :
            throw DmlValidator.Invalid("OrderBy", "An ORDER BY position must be positive.")).ToArray();
    }

    internal static void RequireLimit(SqlNode node)
    {
        if (node is LiteralNode { Value: TypedLiteral.IntegerValue { Value: >= 0 }, Type.Id.Value: "int32" or "int64" }
            or ParameterNode { Type.Id.Value: "int32" or "int64", Type.Nullability: SqlNullability.NonNull }) return;
        throw DmlValidator.Invalid("Limit", "A mutation requires a nonnegative integer literal or a checked parameter.");
    }

    internal static bool KeySelection(DmlNode command, SqlProfile profile)
    {
        var (_, limit) = Get(command);
        return limit is not null && (profile.Family is DatabaseFamily.PostgreSql or DatabaseFamily.Sqlite ||
            command is DeleteNode { Using.IsEmpty: false });
    }

    internal static ImmutableArray<string> KeyColumns(TableNode target, SqlProfile profile)
    {
        var key = target.Keys.FirstOrDefault(k => k.IsPrimary) ?? target.Keys.FirstOrDefault();
        if (key is null && profile.Family == DatabaseFamily.PostgreSql) return ["tableoid", "ctid"];
        if (key is not null && !key.IsPartial && (key.AllNotNull || key.IsPrimary && profile.Family != DatabaseFamily.Sqlite))
            return key.Columns;
        throw Unsupported(profile, "MutationLimitIdentity",
            "Selecting a bounded target set requires an unconditional non-null row identity.");
    }

    internal static void ValidateProfile(DmlNode command, SqlProfile profile)
    {
        var (order, limit) = Get(command);
        if (order.IsEmpty && limit is null) return;
        if (profile.Family == DatabaseFamily.Sqlite && command is DeleteNode { Using.IsEmpty: false }) return;
        if (limit is not null) RequireLimit(limit);
        bool select = KeySelection(command, profile);
        if (limit is null && profile.Family is DatabaseFamily.PostgreSql or DatabaseFamily.Sqlite)
            throw Unsupported(profile, "MutationOrderWithoutLimit", "This mutation profile requires LIMIT to select ordered rows.");
        if (profile.Family == DatabaseFamily.MySql && command is UpdateNode { From.IsEmpty: false })
            throw Unsupported(profile, "UpdateJoinOrderOrLimit", "A joined MySQL UPDATE cannot have ORDER BY or LIMIT.");
        if (command is DeleteNode { Using.IsEmpty: false } && profile.Family == DatabaseFamily.MySql && !select)
            throw Unsupported(profile, "DeleteJoinOrder", "A joined MySQL DELETE cannot have an unbounded ORDER BY.");

        var keys = select ? KeyColumns(DmlValidator.Target(command), profile) : [];
        foreach (var item in order)
        {
            if (profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb && ReorderNulls(item) &&
                item.Expression is not (ColumnNode or ParameterNode or LiteralNode))
                throw Unsupported(profile, "MutationOrderSingleEvaluation", "Changing NULL order would duplicate this expression.");
            if (item.Expression is not LiteralNode { Value: TypedLiteral.IntegerValue ordinal }) continue;
            if (select && (ordinal.Value <= 0 || ordinal.Value > keys.Length))
                throw Unsupported(profile, "MutationOrderOrdinal", "The ordinal lies outside the key selection projection.");
            if (!select && (profile.Family == DatabaseFamily.MySql ||
                profile.Family == DatabaseFamily.MariaDb && command is DeleteNode))
                throw Unsupported(profile, "MutationOrderOrdinal", "The native mutation has no output column at this ordinal.");
        }
    }

    internal static bool ReorderNulls(SortNode sort) =>
        sort.Direction != SortDirection.Descending && sort.Nulls == NullOrder.Last ||
        sort.Direction == SortDirection.Descending && sort.Nulls == NullOrder.First;

    private static KordaOrmException Unsupported(SqlProfile profile, string feature, string message) =>
        new("KORM-DIALECT-001", feature, message) { Profile = profile };
}

internal static partial class DmlValidator
{
    internal static void ValidateTail(ImmutableArray<SortNode> order, SqlNode? limit, ImmutableHashSet<RelationId> scope,
        ImmutableHashSet<CteId> ctes, string path)
    {
        foreach (var key in order)
        {
            QueryValidator.ValidateExpression(key.Expression, scope, ctes, path + ".OrderBy");
            if (QueryExpressions.ContainsAggregate(key.Expression) || QueryExpressions.ContainsWindow(key.Expression))
                throw Invalid("OrderBy", "A mutation cannot order its target rows by a direct aggregate or window function.");
        }
        if (limit is not null) MutationTail.RequireLimit(limit);
    }
}
