// Adapted from jOOQ 3.21.10 SampleTable and QOM.SampleTable (Apache-2.0).
namespace Korda.Orm;

/// <summary>A sampled table source with the original relation identity and declared columns.</summary>
public sealed class SampleTable : TableLike
{
    private readonly TableLike source;
    private readonly IField size;
    private readonly IField? seed;
    internal new RelationDecorationNode Node => (RelationDecorationNode)base.Node;
    /// <summary>The statically declared columns of this source.</summary>
    public ResultShape Shape => Node.Shape;

    internal SampleTable(TableLike source, IField size, SampleMethod? method, SampleSizeType? unit, IField? seed)
        : base(source.Id, Create(source, size, method, unit, seed), Captures(source, size, seed)) =>
        (this.source, this.size, this.seed) = (source, size, seed);

    /// <summary>Obtains a typed column from a declared or physical table.</summary>
    public Field<T> Column<T>(string name, SqlType<T> type) =>
        Shape.Columns.IsEmpty && source is Table physical ? physical.Column(name, type) :
        ProjectedColumn.Create(this, Node.Alias, Shape, name, type);

    /// <summary>Reads the table supplied to TABLESAMPLE.</summary>
    public TableLike GetTable() => source;
    /// <summary>Replaces the sampled table and uses that table's exposed columns and identity.</summary>
    public SampleTable WithTable(TableLike table) => new(table, size, GetMethod(), GetSizeType(), seed);
    /// <summary>Reads the numeric sample size with its captured values.</summary>
    public SqlFieldOperand GetSize() => new(Node.Sample!.Size, Captured);
    /// <summary>Replaces the sample size.</summary>
    public SampleTable WithSize(IField value) => new(source, value, GetMethod(), GetSizeType(), seed);
    /// <summary>Reads the requested algorithm, including its absence.</summary>
    public SampleMethod? GetMethod() => Node.Sample!.Method;
    /// <summary>Replaces or clears the requested algorithm.</summary>
    public SampleTable WithMethod(SampleMethod? method) => new(source, size, method, GetSizeType(), seed);
    /// <summary>Reads the requested size unit, including its absence.</summary>
    public SampleSizeType? GetSizeType() => Node.Sample!.Unit;
    /// <summary>Replaces or clears the size unit.</summary>
    public SampleTable WithSizeType(SampleSizeType? unit) => new(source, size, GetMethod(), unit, seed);
    /// <summary>Requests a percentage of the sampled source.</summary>
    public SampleTable Percent() => WithSizeType(SampleSizeType.Percent);
    /// <summary>Requests an absolute number of rows.</summary>
    public SampleTable Rows() => WithSizeType(SampleSizeType.Rows);
    /// <summary>Reads the optional repeatability seed.</summary>
    public SqlFieldOperand? GetSeed() => Node.Sample!.Seed is { } value ? new(value, Captured) : null;
    /// <summary>Replaces or clears the repeatability seed.</summary>
    public SampleTable WithSeed(IField? value) => new(source, size, GetMethod(), GetSizeType(), value);
    /// <summary>Uses a captured integer repeatability seed.</summary>
    public SampleTable Repeatable(int value) => WithSeed(Sql.Value(value, SqlTypes.Int32));
    /// <summary>Uses a numeric SQL expression as repeatability seed.</summary>
    public SampleTable Repeatable(IField value) => WithSeed(value ?? throw new ArgumentNullException(nameof(value)));

    private static ParameterValues Captures(TableLike table, IField size, IField? seed) =>
        ParameterValues.MergeCaptured(ParameterValues.MergeCaptured(table.Captured, QueryProjection.Payload(size).Captured),
            seed is null ? ParameterValues.Empty : QueryProjection.Payload(seed).Captured);

    private static RelationDecorationNode Create(TableLike table, IField size, SampleMethod? method, SampleSizeType? unit, IField? seed)
    {
        ArgumentNullException.ThrowIfNull(table);
        if ((method.HasValue && !Enum.IsDefined(method.Value)) || (unit.HasValue && !Enum.IsDefined(unit.Value)))
            throw new KordaOrmException("KORM-QUERY-002", "TableSample", "Unknown sampling algorithm or unit.");
        var sample = new SampleNode(method, Number(size), unit, seed is null ? null : Number(seed));
        var (alias, shape) = SourceShape(table);
        return new(table.Node, shape, false, sample, false, null, table.Id, alias, []);
    }

    internal static (string Alias, ResultShape Shape) SourceShape(TableLike table) => table.Node switch
        {
            TableNode n => (n.Alias ?? n.Name.Segments[^1], ResultShape.Flat([.. n.DeclaredColumns.Select((c, i) =>
                new ResultColumn(i, c.Name.Segments[^1], c.Type, c.ConversionId))])),
            DerivedTableNode n => (n.Alias, ResultShape.Flat([.. SqlSemanticBuilder.QueryOutputs(n.Query).Select((c, i) =>
                new ResultColumn(i, c.Alias, c.Type, SqlSemanticBuilder.EffectiveConversion(c.Expression)))])),
            CteReferenceNode n when table is ICteReferenceShape c => (n.Alias, c.DeclaredShape),
            TableFunctionNode n => (n.Alias, ResultShape.Flat(n.Columns)),
            SqlFragmentTableNode n => (n.Alias, n.Shape),
            JsonTableNode n => (n.Alias, n.Shape), XmlTableNode n => (n.Alias, n.Shape),
            DataChangeDeltaNode n => (n.Alias, n.Shape), RelationDecorationNode n => (n.Alias, n.Shape),
            _ => throw new KordaOrmException("KORM-QUERY-002", "Table.Source", "The relation must have one declared qualifier.")
        };

    private static SqlNode Number(IField value)
    {
        var field = QueryProjection.Payload(value);
        if (value.TypeDescriptor.Id.Value is not ("int16" or "int32" or "int64" or "uint64" or "float32" or "float64" or "decimal"))
            throw SqlSemanticBuilder.TypeMismatch("TableSample.Number");
        return field.Node;
    }
}

/// <summary>Constructs a TABLESAMPLE relation while retaining the declared sample options.</summary>
public static class TableSampling
{
    /// <summary>Samples the source using the resolved profile's default method.</summary>
    public static SampleTable TableSample(this TableLike table, IField size) => new(table, size, null, null, null);
    /// <summary>Captures the percentage or row count of a sample.</summary>
    public static SampleTable TableSample(this TableLike table, decimal size) => table.TableSample(Sql.Value(size, SqlTypes.Decimal));
    /// <summary>Captures an approximate numeric sampling size.</summary>
    public static SampleTable TableSample(this TableLike table, double size) => table.TableSample(Sql.Value(size, SqlTypes.Float64));
    /// <summary>Captures an integral sampling size.</summary>
    public static SampleTable TableSample(this TableLike table, long size) => table.TableSample(Sql.Value(size, SqlTypes.Int64));
    /// <summary>Uses independent row sampling.</summary>
    public static SampleTable TableSampleBernoulli(this TableLike table, IField size) => table.TableSample(size).WithMethod(SampleMethod.Bernoulli);
    /// <summary>Uses block sampling.</summary>
    public static SampleTable TableSampleSystem(this TableLike table, IField size) => table.TableSample(size).WithMethod(SampleMethod.System);
    /// <summary>Uses independent row sampling with a captured size.</summary>
    public static SampleTable TableSampleBernoulli(this TableLike table, long size) => table.TableSample(size).WithMethod(SampleMethod.Bernoulli);
    /// <summary>Uses independent row sampling with a captured size.</summary>
    public static SampleTable TableSampleBernoulli(this TableLike table, decimal size) => table.TableSample(size).WithMethod(SampleMethod.Bernoulli);
    /// <summary>Uses independent row sampling with a captured size.</summary>
    public static SampleTable TableSampleBernoulli(this TableLike table, double size) => table.TableSample(size).WithMethod(SampleMethod.Bernoulli);
    /// <summary>Uses block sampling with a captured size.</summary>
    public static SampleTable TableSampleSystem(this TableLike table, long size) => table.TableSample(size).WithMethod(SampleMethod.System);
    /// <summary>Uses block sampling with a captured size.</summary>
    public static SampleTable TableSampleSystem(this TableLike table, decimal size) => table.TableSample(size).WithMethod(SampleMethod.System);
    /// <summary>Uses block sampling with a captured size.</summary>
    public static SampleTable TableSampleSystem(this TableLike table, double size) => table.TableSample(size).WithMethod(SampleMethod.System);
}
