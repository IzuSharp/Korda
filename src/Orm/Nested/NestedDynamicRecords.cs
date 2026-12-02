using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Korda.Orm;

/// <summary>Reads positional collections of runtime-degree, statically typed SQL cells.</summary>
public static class NestedDynamicRecords
{
    private sealed record Layout(ResultShape Shape, ImmutableArray<NestedElementReader<DynamicCell>> Readers);
    private static readonly ConditionalWeakTable<NestedShapeDescriptor, Layout> Layouts = new();

    /// <summary>Checks the declared row layout and every cell's encoding for the active profile before binding the collection.</summary>
    public static void Validate(NestedShapeDescriptor shape, SqlProfile profile)
    {
        ArgumentNullException.ThrowIfNull(shape);
        ArgumentNullException.ThrowIfNull(profile);
        NestedValidator.ValidateCellEncoding(shape, profile);
        _ = Layouts.GetValue(shape, Bind);
    }

    /// <summary>Reads one array for a validated shape and leaves the reader on its closing delimiter.</summary>
    public static DynamicRecord Read(ref Utf8JsonReader reader, NestedReadContext context)
    {
        if (!Layouts.TryGetValue(context.Shape, out var layout)) throw Mismatch();
        if (reader.TokenType != JsonTokenType.StartArray) throw NestedDiagnostics.Payload(context);
        var cells = ImmutableArray.CreateBuilder<DynamicCell>(layout.Readers.Length);
        foreach (var read in layout.Readers)
        {
            if (!reader.Read()) throw NestedDiagnostics.Payload(context);
            cells.Add(read(ref reader, context));
        }
        if (!reader.Read() || reader.TokenType != JsonTokenType.EndArray) throw NestedDiagnostics.Payload(context);
        return new(layout.Shape, cells.MoveToImmutable());
    }

    private static Layout Bind(NestedShapeDescriptor shape)
    {
        int count = shape.JsonMembers.Length;
        if (count == 0 || shape.RowColumns.Length != count || shape.RowMembers.Length != count ||
            shape.Presence != NestedPresencePolicy.Required || shape.MappingId != ClrTypeIdentity.FromRuntime(typeof(DynamicRecord)).CanonicalName)
            throw Mismatch();
        var readers = ImmutableArray.CreateBuilder<NestedElementReader<DynamicCell>>(count);
        for (int i = 0; i < count; i++)
        {
            var cell = shape.JsonMembers[i];
            var column = shape.RowColumns[i];
            var member = shape.RowMembers[i];
            if (member is not { Kind: ResultMemberKind.Scalar, Width: 1, Nested: null } || member.FirstOrdinal != i ||
                cell is not { Kind: ResultMemberKind.Scalar, Nested: null } || member.Name != cell.Name ||
                member.LogicalType != cell.LogicalType || column.Type != cell.LogicalType || column.ConversionId != cell.ConversionId)
                throw Mismatch();
            readers.Add(Cell(cell));
        }
        return new(new(shape.RowColumns, shape.RowMembers), readers.MoveToImmutable());
    }

    private static NestedElementReader<DynamicCell> Cell(NestedJsonMember cell)
    {
        var type = cell.LogicalType;
        int precision = type.Facets.Precision ?? 6;
        return type.Id.Value switch
        {
            "boolean" => Value<bool>(type, NestedJsonCells.Boolean),
            "int16" => Value<short>(type, (ref Utf8JsonReader r, NestedReadContext c) => NestedJsonCells.Int16(ref r, c, cell.ConversionId, cell.Name)),
            "int32" => Value<int>(type, (ref Utf8JsonReader r, NestedReadContext c) => NestedJsonCells.Int32(ref r, c, cell.ConversionId, cell.Name)),
            "int64" => Value<long>(type, NestedJsonCells.Int64),
            "float32" => Value<float>(type, NestedJsonCells.Single),
            "float64" => Value<double>(type, (ref Utf8JsonReader r, NestedReadContext c) => NestedJsonCells.Double(ref r, c, cell.ConversionId, cell.Name)),
            "decimal" => Value<decimal>(type, (ref Utf8JsonReader r, NestedReadContext c) => NestedJsonCells.Decimal(ref r, c, type.Facets, cell.ConversionId, cell.Name)),
            "uuid" => Value<Guid>(type, NestedJsonCells.Uuid),
            "date" => Value<DateOnly>(type, NestedJsonCells.Date),
            "time" => Value<TimeOnly>(type, (ref Utf8JsonReader r, NestedReadContext c) => NestedJsonCells.Time(ref r, c, precision)),
            "timestamp" => Value<DateTime>(type, (ref Utf8JsonReader r, NestedReadContext c) => NestedJsonCells.Timestamp(ref r, c, precision)),
            "timestamptz" => Value<DateTimeOffset>(type, (ref Utf8JsonReader r, NestedReadContext c) => NestedJsonCells.Instant(ref r, c, precision)),
            "text" => Reference<string>(type, NestedJsonCells.Text),
            "binary" => Reference<byte[]>(type, NestedJsonCells.Binary),
            "json" => Envelope<JsonText>(type, (ref Utf8JsonReader r, NestedReadContext c) => NestedJsonCells.Json(ref r, c, type.Nullability != SqlNullability.NonNull)),
            "pg.jsonb" => Envelope<JsonbText>(type, (ref Utf8JsonReader r, NestedReadContext c) => NestedJsonCells.Jsonb(ref r, c, type.Nullability != SqlNullability.NonNull)),
            _ => throw Mismatch()
        };
    }

    private static NestedElementReader<DynamicCell> Value<T>(SqlTypeDescriptor type, NestedElementReader<T> read) where T : struct =>
        Envelope<T>(type, (ref Utf8JsonReader r, NestedReadContext c) =>
            r.TokenType == JsonTokenType.Null ? null : read(ref r, c));

    private static NestedElementReader<DynamicCell> Envelope<T>(SqlTypeDescriptor type, NestedElementReader<T?> read) where T : struct
    {
        if (type.RuntimeClrType == typeof(T) && type.Nullability == SqlNullability.NonNull)
        {
            var declaration = SqlTypes.Define(type, Sql.GetDataType<T>());
            return (ref Utf8JsonReader r, NestedReadContext c) => DynamicCells.Create(declaration, read(ref r, c) ?? throw NestedDiagnostics.Payload(c));
        }
        if (type.RuntimeClrType != typeof(T?) || type.Nullability != SqlNullability.Nullable) throw Mismatch();
        var nullable = SqlTypes.Define(type, Sql.GetDataType<T?>());
        return (ref Utf8JsonReader r, NestedReadContext c) => DynamicCells.Create(nullable, read(ref r, c));
    }

    private static NestedElementReader<DynamicCell> Reference<T>(SqlTypeDescriptor type, NestedElementReader<T> read) where T : class
    {
        if (type.RuntimeClrType != typeof(T)) throw Mismatch();
        var declaration = SqlTypes.Define<T?>(type);
        return (ref Utf8JsonReader r, NestedReadContext c) => DynamicCells.Create(declaration,
            r.TokenType == JsonTokenType.Null && type.Nullability != SqlNullability.NonNull ? null : read(ref r, c));
    }

    private static KordaOrmException Mismatch() =>
        new("KORM-MAP-002", "Nested.DynamicRecord", "The variable record requires a matching flat scalar row layout.");
}
