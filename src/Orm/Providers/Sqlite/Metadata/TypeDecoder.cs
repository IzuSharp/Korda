using Korda.Orm.Schema;

namespace Korda.Orm.Sqlite;

internal static class TypeDecoder
{
    internal enum Affinity { Integer, Text, Blob, Real, Numeric }

    // SQLite matches these substrings in order, independent of the named CLR binding.
    internal static Affinity StorageAffinity(string declaration)
    {
        if (declaration.Contains("INT", StringComparison.OrdinalIgnoreCase)) return Affinity.Integer;
        if (declaration.Contains("CHAR", StringComparison.OrdinalIgnoreCase) ||
            declaration.Contains("CLOB", StringComparison.OrdinalIgnoreCase) ||
            declaration.Contains("TEXT", StringComparison.OrdinalIgnoreCase)) return Affinity.Text;
        if (declaration.Length == 0 || declaration.Contains("BLOB", StringComparison.OrdinalIgnoreCase)) return Affinity.Blob;
        if (declaration.Contains("REAL", StringComparison.OrdinalIgnoreCase) ||
            declaration.Contains("FLOA", StringComparison.OrdinalIgnoreCase) ||
            declaration.Contains("DOUB", StringComparison.OrdinalIgnoreCase)) return Affinity.Real;
        return Affinity.Numeric;
    }

    internal static SchemaType Decode(string declaration)
    {
        // Schema v1 retains the declaration. Only explicitly supported names can select a default codec.
        var name = new SchemaQualifiedName(null, null, declaration.Length == 0 ? "<undeclared>" : declaration);
        string declaredName = declaration.ToUpperInvariant();
        var known = declaredName is "INTEGER" or "BIGINT" or "INT" or "TEXT" or "REAL" or "DOUBLE" or "BLOB";
        SchemaTypeBinding? binding = known ? StorageAffinity(declaration) switch
        {
            Affinity.Integer => new("System.Int64", "Korda.Orm.SqlTypes.Int64"),
            Affinity.Text => new("System.String", "Korda.Orm.SqlTypes.Text"),
            Affinity.Real => new("System.Double", "Korda.Orm.SqlTypes.Float64"),
            Affinity.Blob => new("System.Byte[]", "Korda.Orm.SqlTypes.Binary"),
            _ => null
        } : null;
        return new(SchemaIdentity.Type(name), name, binding is null ? SchemaTypeKind.Unresolved : SchemaTypeKind.Scalar,
            null, null, null, [], [], new(), binding);
    }
}
