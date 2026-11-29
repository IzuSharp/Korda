namespace Korda.Orm;

/// <summary>A relation exposing the row image of one data-changing command.</summary>
public sealed class DataChangeDeltaTable<T> : TableLike
{
    internal new DataChangeDeltaNode Node => (DataChangeDeltaNode)base.Node;
    /// <summary>The column names, types and conversions of the row image.</summary>
    public ResultShape Shape => Node.Shape;
    /// <summary>The original source command before the row image projection was applied.</summary>
    public Mutation Command { get; }
    /// <summary>The requested row image and its event timing.</summary>
    public DataChangeImage Image => Node.Image;

    internal DataChangeDeltaTable(DataChangeDeltaNode node, ParameterValues captured, Mutation command)
        : base(node.Relation, node, captured) => Command = command;

    /// <summary>Creates a distinct relation reference to the same data change.</summary>
    public DataChangeDeltaTable<T> As(string alias) =>
        new(Node with { Relation = RelationId.Allocate(), Alias = SqlName.Segment(alias) }, Captured, Command);

    /// <summary>Binds a column of the projected image by its declared alias and SQL type.</summary>
    public Field<TField> Column<TField>(string alias, SqlType<TField> type) =>
        ProjectedColumn.Create(this, Node.Alias, Shape, alias, type);
}

public static partial class Sql
{
    /// <summary>Exposes the old row image of a completed UPDATE using the target's declared columns.</summary>
    public static DataChangeDeltaTable<DynamicRecord> OldTable(UpdateBuilder command) =>
        Delta(command, DataChangeImage.Old);

    /// <summary>Exposes a typed projection of physical target columns from the old UPDATE image.</summary>
    public static DataChangeDeltaTable<T> OldTable<T>(UpdateBuilder command, Projection<T> projection) =>
        Delta(command, projection, DataChangeImage.Old);

    /// <summary>Exposes the old row image of a completed DELETE using the target's declared columns.</summary>
    public static DataChangeDeltaTable<DynamicRecord> OldTable(DeleteBuilder command) =>
        Delta(command, DataChangeImage.Old);

    /// <summary>Exposes a typed projection of physical target columns from the old DELETE image.</summary>
    public static DataChangeDeltaTable<T> OldTable<T>(DeleteBuilder command, Projection<T> projection) =>
        Delta(command, projection, DataChangeImage.Old);

    /// <summary>Exposes the old row image of a completed MERGE using the target's declared columns.</summary>
    public static DataChangeDeltaTable<DynamicRecord> OldTable(MergeBuilder command) =>
        Delta(command, DataChangeImage.Old);

    /// <summary>Exposes a typed projection of physical target columns from the old MERGE image.</summary>
    public static DataChangeDeltaTable<T> OldTable<T>(MergeBuilder command, Projection<T> projection) =>
        Delta(command, projection, DataChangeImage.Old);

    /// <summary>Exposes the new row image of a completed INSERT using the target's declared columns.</summary>
    public static DataChangeDeltaTable<DynamicRecord> NewTable(InsertBuilder command) =>
        Delta(command, DataChangeImage.New);

    /// <summary>Exposes a typed projection of physical target columns from the new INSERT image.</summary>
    public static DataChangeDeltaTable<T> NewTable<T>(InsertBuilder command, Projection<T> projection) =>
        Delta(command, projection, DataChangeImage.New);

    /// <summary>Exposes the new row image of a completed UPDATE using the target's declared columns.</summary>
    public static DataChangeDeltaTable<DynamicRecord> NewTable(UpdateBuilder command) =>
        Delta(command, DataChangeImage.New);

    /// <summary>Exposes a typed projection of physical target columns from the new UPDATE image.</summary>
    public static DataChangeDeltaTable<T> NewTable<T>(UpdateBuilder command, Projection<T> projection) =>
        Delta(command, projection, DataChangeImage.New);

    /// <summary>Exposes the new row image of a completed MERGE using the target's declared columns.</summary>
    public static DataChangeDeltaTable<DynamicRecord> NewTable(MergeBuilder command) =>
        Delta(command, DataChangeImage.New);

    /// <summary>Exposes a typed projection of physical target columns from the new MERGE image.</summary>
    public static DataChangeDeltaTable<T> NewTable<T>(MergeBuilder command, Projection<T> projection) =>
        Delta(command, projection, DataChangeImage.New);

    /// <summary>Exposes the final row image of a completed INSERT using the target's declared columns.</summary>
    public static DataChangeDeltaTable<DynamicRecord> FinalTable(InsertBuilder command) =>
        Delta(command, DataChangeImage.Final);

    /// <summary>Exposes a typed projection of physical target columns from the final INSERT image.</summary>
    public static DataChangeDeltaTable<T> FinalTable<T>(InsertBuilder command, Projection<T> projection) =>
        Delta(command, projection, DataChangeImage.Final);

    /// <summary>Exposes the final row image of a completed UPDATE using the target's declared columns.</summary>
    public static DataChangeDeltaTable<DynamicRecord> FinalTable(UpdateBuilder command) =>
        Delta(command, DataChangeImage.Final);

    /// <summary>Exposes a typed projection of physical target columns from the final UPDATE image.</summary>
    public static DataChangeDeltaTable<T> FinalTable<T>(UpdateBuilder command, Projection<T> projection) =>
        Delta(command, projection, DataChangeImage.Final);

    /// <summary>Exposes the final row image of a completed MERGE using the target's declared columns.</summary>
    public static DataChangeDeltaTable<DynamicRecord> FinalTable(MergeBuilder command) =>
        Delta(command, DataChangeImage.Final);

    /// <summary>Exposes a typed projection of physical target columns from the final MERGE image.</summary>
    public static DataChangeDeltaTable<T> FinalTable<T>(MergeBuilder command, Projection<T> projection) =>
        Delta(command, projection, DataChangeImage.Final);

    private static DataChangeDeltaTable<DynamicRecord> Delta(Mutation command, DataChangeImage image)
    {
        ArgumentNullException.ThrowIfNull(command);
        return Delta(command, ReturningFields.All(DmlValidator.Target(command.Node)), image);
    }

    private static DataChangeDeltaTable<T> Delta<T>(Mutation command, Projection<T> projection, DataChangeImage image)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(projection);
        var target = DmlValidator.Target(command.Node);
        foreach (var field in projection.Fields)
            if (SqlSemanticBuilder.Unalias(QueryProjection.Payload(field).Node) is not ColumnNode column || column.Relation != target.Relation)
                throw DmlValidator.Invalid("DataChangeDeltaTable", "A row image contains only columns of the data-changing target.");
        var returning = command.Returning(projection);
        return new(new(CteId.Allocate(), RelationId.Allocate(), target.Alias ?? target.Name.Segments[^1],
            image, returning.Node, projection.Shape), returning.Captured, command);
    }
}
