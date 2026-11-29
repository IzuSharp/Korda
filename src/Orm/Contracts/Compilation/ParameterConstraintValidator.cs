using System;
using System.Runtime.CompilerServices;

namespace Korda.Orm;

internal static class ParameterConstraintValidator
{
    internal static void ValidateMetadata(ParameterOccurrence occurrence)
    {
        if (occurrence.Constraint == ParameterValueConstraint.None)
            return;
        if (occurrence.Constraint != ParameterValueConstraint.NonNegativeInt64 ||
            occurrence.ElementIndex != -1 ||
            occurrence.Type.Nullability != SqlNullability.NonNull ||
            occurrence.Type.Id.Value != "int64" ||
            occurrence.Type.ClrIdentity != Int64Identity)
            throw Diagnostics.Conflict();
    }

    // Metadata-only descriptors and runtime descriptors use the same portable identity.
    private static readonly ClrTypeIdentity Int64Identity =
        ClrTypeIdentity.FromRuntime(typeof(long));

    internal static void Validate<T>(SqlType<T> type, T value, ParameterOccurrence occurrence)
    {
        if (occurrence.Constraint == ParameterValueConstraint.None)
            return;
        ValidateMetadata(occurrence);
        if (typeof(T) != typeof(long) || type.Descriptor != occurrence.Type)
            throw Diagnostics.Conflict();
        if (Unsafe.As<T, long>(ref value) < 0)
            throw new KordaOrmException("KORM-BIND-005", "Bind", "The frame offset must be nonnegative.");
    }
}
