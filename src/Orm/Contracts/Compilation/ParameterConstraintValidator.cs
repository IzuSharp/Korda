using System;
using System.Runtime.CompilerServices;

namespace Korda.Orm;

internal static class ParameterConstraintValidator
{
    internal static void ValidateMetadata(ParameterOccurrence occurrence)
    {
        bool rowSelector = occurrence.Constraint is ParameterValueConstraint.SqliteJsonRowPathDate or ParameterValueConstraint.MySqlJsonRowPathDate;
        bool sqliteMember = occurrence.Constraint is ParameterValueConstraint.SqliteJsonRowPathDate or ParameterValueConstraint.SqliteJsonTemporalMember or ParameterValueConstraint.SqliteJsonConditionalDateMember;
        bool mysqlConditional = occurrence.Constraint == ParameterValueConstraint.MySqlJsonConditionalDateMember;
        if (rowSelector || sqliteMember || mysqlConditional || occurrence.Constraint == ParameterValueConstraint.MySqlJsonTemporalMember)
        {
            if (occurrence.JsonTemporalMember is not { ResultType: { } result } member || member.FrozenSelectorCount != (rowSelector ? 0 : 1) ||
                rowSelector && (result.Id.Value != "date" || member.IsQuery != member.UnwrappedQuery) ||
                occurrence.Constraint == ParameterValueConstraint.MySqlJsonRowPathDate && member.IsQuery ||
                member.UnwrappedQuery && !member.IsQuery ||
                (mysqlConditional || occurrence.Constraint == ParameterValueConstraint.SqliteJsonConditionalDateMember) &&
                    (member.Name is null || result.Id.Value != "date") ||
                mysqlConditional && !member.UnwrappedQuery ||
                member.LiteralPath is { } fixedPath && !SqliteMemberIndexPath.Accepts(fixedPath,
                    allowNullCharacter: sqliteMember,
                    allowArrayWildcard: member.UnwrappedQuery || sqliteMember ||
                        !member.IsQuery && result.Id.Value != "timestamptz") ||
                !SqliteJsonFrozenTemporal.Supports(result, sqliteMember) || occurrence.ElementIndex != -1 || occurrence.Type.Id.Value != "json" ||
                occurrence.Type.ClrIdentity != (occurrence.Type.Nullability == SqlNullability.Nullable ? NullableJsonIdentity : JsonIdentity))
                throw Diagnostics.Conflict();
            return;
        }
        if (occurrence.JsonTemporalMember is not null) throw Diagnostics.Conflict();
        if (occurrence.Constraint == ParameterValueConstraint.None)
            return;
        bool valid = occurrence.Constraint switch
        {
            ParameterValueConstraint.NonNegativeInt64 => occurrence.Type.Id.Value == "int64" &&
                occurrence.Type.ClrIdentity == Int64Identity,
            ParameterValueConstraint.NonNegativeInt32 or ParameterValueConstraint.PercentageInt32 => occurrence.Type.Id.Value == "int32" &&
                occurrence.Type.ClrIdentity == Int32Identity,
            ParameterValueConstraint.SqliteJsonMemberIndexPath or ParameterValueConstraint.SqliteJsonTemporalPath or ParameterValueConstraint.MySqlJsonMemberIndexPath => occurrence.Type.Id.Value == "text" &&
                occurrence.Type.ClrIdentity == StringIdentity,
            _ => false
        };
        if (!valid || occurrence.ElementIndex != -1 || occurrence.Type.Nullability != SqlNullability.NonNull)
            throw Diagnostics.Conflict();
    }

    // Metadata-only descriptors and runtime descriptors use the same portable identity.
    private static readonly ClrTypeIdentity Int64Identity =
        ClrTypeIdentity.FromRuntime(typeof(long));

    private static readonly ClrTypeIdentity Int32Identity =
        ClrTypeIdentity.FromRuntime(typeof(int));

    private static readonly ClrTypeIdentity JsonIdentity = ClrTypeIdentity.FromRuntime(typeof(JsonText));
    private static readonly ClrTypeIdentity NullableJsonIdentity = ClrTypeIdentity.FromRuntime(typeof(JsonText?));

    private static readonly ClrTypeIdentity StringIdentity =
        ClrTypeIdentity.FromRuntime(typeof(string));

    internal static void Validate<T>(SqlType<T> type, T value, ParameterOccurrence occurrence)
    {
        if (occurrence.Constraint == ParameterValueConstraint.None && occurrence.JsonTemporalMember is null)
            return;
        ValidateMetadata(occurrence);
        if (type.Descriptor != occurrence.Type)
            throw Diagnostics.Conflict();
        if (occurrence.JsonTemporalMember is { } member)
        {
            if (member.PathSlot.HasValue && member.ResolvedPath is null) throw Diagnostics.Conflict();
            if (value is JsonText json)
                SqliteJsonFrozenTemporal.Validate(json, member, occurrence.Constraint);
            else if (value is not null) throw Diagnostics.Conflict();
            return;
        }
        if (occurrence.Constraint == ParameterValueConstraint.PercentageInt32 && typeof(T) == typeof(int))
        {
            if (Unsafe.As<T, int>(ref value) is < 0 or > 100)
                throw new KordaOrmException("KORM-BIND-005", "Bind", "The percentage must be between zero and one hundred.");
            return;
        }
        if (occurrence.Constraint is ParameterValueConstraint.SqliteJsonMemberIndexPath or ParameterValueConstraint.SqliteJsonTemporalPath &&
            value is string path)
        {
            bool wildcard = occurrence.Constraint == ParameterValueConstraint.SqliteJsonTemporalPath;
            if (!SqliteMemberIndexPath.Accepts(path, allowArrayWildcard: wildcard))
                throw new KordaOrmException("KORM-DIALECT-001", "document.sqlite.json-path.path",
                    wildcard ? "The bound SQLite temporal path requires members, nonnegative indices or array wildcards." :
                    "The bound SQLite SQL/JSON path requires a root, named members and nonnegative array indices.");
            return;
        }
        if (occurrence.Constraint == ParameterValueConstraint.MySqlJsonMemberIndexPath && value is string mysqlPath)
        {
            if (!SqliteMemberIndexPath.Accepts(mysqlPath, allowNullCharacter: false, allowArrayWildcard: true,
                allowItemMethods: true, allowRelativeIndex: true, allowIndexRange: true, allowSubscriptList: true))
                throw new KordaOrmException("KORM-DIALECT-001", "document.json-table-path.path-parameter",
                    "The bound MySQL-family SQL/JSON path requires member names without a null character, nonnegative Int32 indices, last-relative indices, inclusive index ranges and ordered subscript lists, array wildcards or type() and size() item methods.");
            return;
        }
        bool negative = occurrence.Constraint switch
        {
            ParameterValueConstraint.NonNegativeInt64 when typeof(T) == typeof(long) => Unsafe.As<T, long>(ref value) < 0,
            ParameterValueConstraint.NonNegativeInt32 when typeof(T) == typeof(int) => Unsafe.As<T, int>(ref value) < 0,
            _ => throw Diagnostics.Conflict()
        };
        if (negative)
            throw new KordaOrmException("KORM-BIND-005", "Bind", "The parameter must be nonnegative.");
    }
}
