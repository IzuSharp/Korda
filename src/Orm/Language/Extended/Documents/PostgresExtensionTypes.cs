using System.Collections.Immutable;

namespace Korda.Orm;

internal static class PostgresExtensionTypes
{
    internal static PostgresTypeDeclaration<string> Citext { get; } = Sql.PostgresType<string>(
        PostgresTypeFamily.Citext, Sql.Name("public", "citext"), "postgresql.public.citext.v1", static value => value);

    internal static PostgresTypeDeclaration<string> Ltree { get; } = Sql.PostgresType<string>(
        PostgresTypeFamily.Ltree, Sql.Name("public", "ltree"), "postgresql.public.ltree.v1", static value => value);

    internal static PostgresTypeDeclaration<ImmutableDictionary<string,string?>> Hstore { get; } =
        Sql.PostgresType<ImmutableDictionary<string,string?>>(PostgresTypeFamily.Hstore, Sql.Name("public", "hstore"),
            "postgresql.public.hstore.v1", static entries => entries.WithComparers(StringComparer.Ordinal));

    internal static string? Name(SqlTypeDescriptor type)
    {
        if (type.Nullability is not (SqlNullability.NonNull or SqlNullability.Nullable)) return null;
        var required = type with { Nullability = SqlNullability.NonNull };
        return required == Citext.Type.Descriptor ? "citext" :
            required == Ltree.Type.Descriptor ? "ltree" :
            required == Hstore.Type.Descriptor ? "hstore" : null;
    }
}
