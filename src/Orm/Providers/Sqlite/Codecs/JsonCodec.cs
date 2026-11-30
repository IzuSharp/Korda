using System.Text;
using Microsoft.Data.Sqlite;

namespace Korda.Orm.Sqlite;

internal sealed partial class ScalarCodecs
{
    private static readonly UTF8Encoding Utf8 = new(false, true);

    private void RegisterJson()
    {
        Scalar<JsonText>("json", SqliteType.Text, v => v.ToString(), (r,i) => JsonText.Parse(r.GetString(i)));
        builder.AddRead<ReadOnlyMemory<byte>>(new("text"), "nested.payload.utf8",
            new SqliteCodec<ReadOnlyMemory<byte>>("text", SqliteType.Text, (r,i) => Utf8.GetBytes(r.GetString(i))));
    }
}
