using System;
using System.Runtime.CompilerServices;

namespace Korda.Orm;

internal static class ParameterConstraintValidator
{
    internal static void ValidateMetadata(ParameterOccurrence occurrence)
    {
        if (occurrence.Constraint == ParameterValueConstraint.None)
            return;
        bool valid = occurrence.Constraint switch
        {
            ParameterValueConstraint.NonNegativeInt64 => occurrence.Type.Id.Value == "int64" &&
                occurrence.Type.ClrIdentity == Int64Identity,
            ParameterValueConstraint.NonNegativeInt32 or ParameterValueConstraint.PercentageInt32 => occurrence.Type.Id.Value == "int32" &&
                occurrence.Type.ClrIdentity == Int32Identity,
            ParameterValueConstraint.SqliteJsonMemberIndexPath or ParameterValueConstraint.MySqlJsonMemberIndexPath => occurrence.Type.Id.Value == "text" &&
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

    private static readonly ClrTypeIdentity StringIdentity =
        ClrTypeIdentity.FromRuntime(typeof(string));

    internal static void Validate<T>(SqlType<T> type, T value, ParameterOccurrence occurrence)
    {
        if (occurrence.Constraint == ParameterValueConstraint.None)
            return;
        ValidateMetadata(occurrence);
        if (type.Descriptor != occurrence.Type)
            throw Diagnostics.Conflict();
        if (occurrence.Constraint == ParameterValueConstraint.PercentageInt32 && typeof(T) == typeof(int))
        {
            if (Unsafe.As<T, int>(ref value) is < 0 or > 100)
                throw new KordaOrmException("KORM-BIND-005", "Bind", "The percentage must be between zero and one hundred.");
            return;
        }
        if (occurrence.Constraint == ParameterValueConstraint.SqliteJsonMemberIndexPath && value is string path)
        {
            if (!SqliteMemberIndexPath.Accepts(path))
                throw new KordaOrmException("KORM-DIALECT-001", "document.sqlite.json-path.path",
                    "The bound SQLite SQL/JSON path requires a root, named members and nonnegative array indices.");
            return;
        }
        if (occurrence.Constraint == ParameterValueConstraint.MySqlJsonMemberIndexPath && value is string mysqlPath)
        {
            if (!SqliteMemberIndexPath.Accepts(mysqlPath) || !PortableMemberIndexTokens(mysqlPath))
                throw new KordaOrmException("KORM-DIALECT-001", "document.json-table-path.path-parameter",
                    "The bound MySQL-family SQL/JSON path requires ASCII member names and nonnegative Int32 array indices.");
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

    private static bool PortableMemberIndexTokens(string path)
    {
        for (int i = 0; i < path.Length; i++)
        {
            char token = path[i];
            if (token == '[')
            {
                int start = ++i;
                while (i < path.Length && char.IsAsciiDigit(path[i])) i++;
                if (i == start || i == path.Length || path[i] != ']') return false;
            }
            else if (!char.IsAsciiLetterOrDigit(token) && token is not ('_' or '$' or '.' or ' ' or '\t' or '\r' or '\n'))
                return false;
        }
        return true;
    }
}
