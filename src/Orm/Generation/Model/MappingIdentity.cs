using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Korda.Orm.Generation.Model;

internal static class MappingIdentity
{
    internal static string Compute(RowPlan plan)
    {
        using var bytes = new MemoryStream();
        Write(bytes, "korda.orm.mapping/1");
        Write(bytes, plan.ClrIdentity);
        Count(bytes, plan.Members.Length);
        foreach (var member in plan.Members)
        {
            Write(bytes, member.DeclaringClrIdentity);
            Write(bytes, member.Name);
            Write(bytes, member.Alias);
            Write(bytes, member.ClrIdentity);
            Write(bytes, member.Nullable ? "nullable" : "required");
            Write(bytes, member.ConversionId ?? "");
            Write(bytes, member.Nested?.Kind ?? "scalar");
            if (member.Nested is { } nested)
            {
                Write(bytes, nested.ElementIdentity);
                Write(bytes, nested.Row is not null ? Compute(nested.Row) : nested.VariableRecord ? "variable-record" : "scalar");
            }
        }
        Write(bytes, ".ctor");
        Count(bytes, plan.Constructor.Parameters.Length);
        foreach (var index in plan.Constructor.Parameters)
            Write(bytes, plan.Members[index].Name);
        Count(bytes, plan.Constructor.Assignments.Length);
        foreach (var index in plan.Constructor.Assignments)
            Write(bytes, plan.Members[index].Name);
        return Hash(bytes.ToArray());
    }

    internal static string HashName(string name) => Hash(Encoding.UTF8.GetBytes(name));

    private static string Hash(byte[] value)
    {
        using var sha = SHA256.Create();
        return string.Concat(sha.ComputeHash(value).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
    }

    private static void Write(Stream stream, string value)
    {
        var payload = Encoding.UTF8.GetBytes(value);
        Count(stream, payload.Length);
        stream.Write(payload, 0, payload.Length);
    }

    private static void Count(Stream stream, int count)
    {
        stream.WriteByte((byte)(count >> 24));
        stream.WriteByte((byte)(count >> 16));
        stream.WriteByte((byte)(count >> 8));
        stream.WriteByte((byte)count);
    }
}
