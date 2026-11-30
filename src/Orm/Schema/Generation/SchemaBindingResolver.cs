using System;
using System.Linq;

namespace Korda.Orm.Schema;

/// <summary>Selects static schema bindings in column, type override, declared type order.</summary>
public static class SchemaBindingResolver
{
    /// <summary>Resolves a type or column ID without consulting runtime types or providers.</summary>
    public static SchemaTypeBinding? Resolve(SchemaSnapshot snapshot, SchemaId target)
    {
        var column = snapshot.Relations.SelectMany(r => r.Columns).FirstOrDefault(c => c.Id == target);
        var typeId = column?.TypeId ?? target;
        var type = snapshot.Types.FirstOrDefault(t => t.Id == typeId);
        if (type is null) return null;
        return (column == null ? null : Override(column.Id)) ?? Override(typeId) ?? type.Binding;

        SchemaTypeBinding? Override(SchemaId id) => snapshot.Overrides.FirstOrDefault(o => o.Target == id)?.TypeBinding;
    }
}

// Accept only qualified symbol names, generic arguments, nullable annotations and array ranks.
// The compiler host subsequently resolves the named symbols and checks the exact closed SQL type.
internal sealed class BindingSyntax
{
    private readonly string text;
    private int position;
    private BindingSyntax(string text) => this.text = text;

    internal static bool Valid(SchemaTypeBinding binding)
    {
        var carrier = new BindingSyntax(binding.ClrTypeName);
        var member = new BindingSyntax(binding.SqlTypeMember);
        return carrier.Type(0) && carrier.position == carrier.text.Length &&
            member.Qualified(0, out var segments) && segments >= 2 && member.position == member.text.Length &&
            (binding.CodecId is null || !string.IsNullOrWhiteSpace(binding.CodecId) && !binding.CodecId.Any(char.IsControl));
    }

    private bool Type(int depth)
    {
        bool global = text.IndexOf("global::", position, StringComparison.Ordinal) == position;
        if (!Qualified(depth, out int segments) || (!global && segments < 2)) return false;
        Take('?');
        while (Take('['))
        {
            while (Take(',')) { }
            if (!Take(']')) return false;
            Take('?');
        }
        return true;
    }

    private bool Qualified(int depth, out int segments)
    {
        segments = 0;
        if (depth > 64) return false;
        if (text.IndexOf("global::", position, StringComparison.Ordinal) == position) position += 8;
        do
        {
            int start = position;
            while (position < text.Length && ".,<>?[] ".IndexOf(text[position]) < 0) position++;
            if (!SchemaIdentifierMap.Valid(text.Substring(start, position - start))) return false;
            segments++;
            if (Take('<'))
            {
                do
                {
                    while (Take(' ')) { }
                    if (!Type(depth + 1)) return false;
                    while (Take(' ')) { }
                } while (Take(','));
                if (!Take('>')) return false;
            }
        } while (Take('.'));
        return true;
    }

    private bool Take(char value)
    {
        if (position == text.Length || text[position] != value) return false;
        position++;
        return true;
    }
}
