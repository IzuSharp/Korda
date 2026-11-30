using System.Globalization;

namespace Korda.Orm;

internal static class MySqlLiteralWriter
{
    internal static bool Write(LiteralNode literal, ISqlWriter writer)
    {
        switch (literal.Type.Id.Value, literal.Value)
        {
            case ("binary", TypedLiteral.BytesValue bytes):
                writer.Write("X'" + Convert.ToHexString(bytes.Value.AsSpan()) + "'");
                return true;
            case ("date", TypedLiteral.DateValue date):
                writer.Write("DATE '" + date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "'");
                return true;
            default:
                return false;
        }
    }
}
