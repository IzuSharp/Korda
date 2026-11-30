using System.Text;
using Korda.Orm.Execution;
using NpgsqlTypes;

namespace Korda.Orm.PostgreSql;

internal sealed partial class ScalarCodecs
{
    private void RegisterJson()
    {
        Add<JsonText, string>("json", NpgsqlDbType.Json, ["json"], v => v.ToString(), JsonText.Parse);
        Add<JsonText?, string?>("json", NpgsqlDbType.Json, ["json"], v => v?.ToString(), s => JsonText.Parse(s!));
        Add<JsonbText, string>("pg.jsonb", NpgsqlDbType.Jsonb, ["jsonb"], v => v.ToString(), JsonbText.Parse);
        Add<JsonbText?, string?>("pg.jsonb", NpgsqlDbType.Jsonb, ["jsonb"], v => v?.ToString(), s => JsonbText.Parse(s!));
        var utf8 = new UTF8Encoding(false, true);
        foreach (var (id, store, wire) in new[] { ("json", NpgsqlDbType.Json, "json"), ("pg.jsonb", NpgsqlDbType.Jsonb, "jsonb") })
            builder.AddRead<ReadOnlyMemory<byte>>(new(id), "nested.payload.utf8", new PgCodec<ReadOnlyMemory<byte>, string>(
                id, store, [wire], _ => throw OrmSession.Incompatible(), s => utf8.GetBytes(s)));
    }
}
