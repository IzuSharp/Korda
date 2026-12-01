using System.Collections.Immutable;
using NpgsqlTypes;

namespace Korda.Orm.PostgreSql;

internal sealed partial class ScalarCodecs
{
    private void RegisterExtensions()
    {
        var citext = AdvancedTypeCatalog.Citext;
        Add<string,string>(citext.Type.Descriptor.Id.Value, NpgsqlDbType.Citext, ["citext"],
            v => v, v => v, [citext.CodecId], wireSchema: "public");
        var ltree = AdvancedTypeCatalog.Ltree;
        Add<string,string>(ltree.Type.Descriptor.Id.Value, NpgsqlDbType.LTree, ["ltree"],
            v => v, v => v, [ltree.CodecId], wireSchema: "public");
        var hstore = AdvancedTypeCatalog.Hstore;
        Add<ImmutableDictionary<string,string?>,Dictionary<string,string?>>(hstore.Type.Descriptor.Id.Value, NpgsqlDbType.Hstore,
            ["hstore"], v => v.ToDictionary(StringComparer.Ordinal), v => v.ToImmutableDictionary(StringComparer.Ordinal),
            [hstore.CodecId], wireSchema: "public");
    }
}
