using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Ordered fields and result mapping metadata for a row.</summary>
public sealed class Projection<TRow>
{
    /// <summary>The declared physical and logical result layout.</summary>
    public ResultShape Shape { get; }
    internal ImmutableArray<IField> Fields { get; }
    internal ParameterValues Captured { get; }

    internal Projection(ResultShape shape, ImmutableArray<IField> fields)
    {
        Shape = shape;
        Fields = Frozen.Copy(fields);
        var captured = ParameterValues.Empty;
        foreach (var field in Fields)
        {
            if (field is not IFieldPayload source)
                throw Diagnostics.Argument("KORM-MODEL-001", nameof(fields), "A field must carry a SQL expression.");
            captured = ParameterValues.MergeCaptured(captured, source.Captured);
        }
        Captured = captured;
    }
}
