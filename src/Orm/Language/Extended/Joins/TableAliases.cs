using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A relation produced by an alias or a table-local filter.</summary>
public sealed class TableView : TableLike
{
    internal override ResultShape? ProjectedShape { get; }
    internal string Alias => ((DerivedTableNode)Node).Alias;

    internal TableView(DerivedTableNode node, ResultShape? shape, ParameterValues captured)
        : base(node.Relation, node with { Columns = shape }, captured) => ProjectedShape = shape;

    internal TableView(JoinedRelationNode group, RelationId id, ParameterValues captured) : base(id, group, captured) { }

    /// <summary>Resolves a column against its declared output type, or supplies the type for an open physical schema.</summary>
    public Field<T> Column<T>(string name, SqlType<T> type)
    {
        if (Node is JoinedRelationNode)
        {
            var columns = TableAliases.SourceColumns(this);
            if (!columns.IsDefault && columns.Where(c => c.Name.Segments[^1] == name).ToArray() is [var column] &&
                column.Type == type.Descriptor) return new(type, column, Captured);
            throw new KordaOrmException("KORM-QUERY-002", "TableFilter.Column", "A grouped column requires a unique declared name and matching SQL type.");
        }
        return ProjectedShape is { } shape
            ? ProjectedColumn.Create(this, Alias, shape, name, type)
            : new(type, new ColumnNode(Id, new SqlName([name]), type.Descriptor), Captured, null, this, new SqlName([Alias]));
    }
}

/// <summary>Table aliases and their ordered column declarations.</summary>
public static partial class TableAliases
{
    /// <summary>Retains the table and its current lexical bindings.</summary>
    public static TableLike AsTable(this TableLike source) => source;

    /// <summary>Introduces an alias and retains all column names.</summary>
    public static TableView AsTable(this TableLike source, string alias) => CreateAlias(source, alias, [], null);

    /// <summary>Introduces an alias using the last segment of the given SQL name.</summary>
    public static TableView AsTable(this TableLike source, SqlName alias) => source.AsTable(NameOperations.QuotedAlias(alias));

    /// <summary>Introduces an alias using another relation's unqualified name.</summary>
    public static TableView AsTable(this TableLike source, TableLike alias) => source.AsTable(RelationName(alias));

    /// <summary>Returns the unqualified alias of an explicitly aliased relation.</summary>
    public static SqlName GetAlias(this TableLike source)
    {
        _ = source.GetAliased();
        return new([RelationName(source)]);
    }

    /// <summary>Returns the declaration wrapped by an alias.</summary>
    public static TableLike GetAliased(this TableLike source) => Original(source) ??
        throw new KordaOrmException("KORM-QUERY-002", "TableAlias", "The relation has no explicit alias declaration.");

    /// <summary>Returns the source relation of the alias.</summary>
    public static TableLike GetTable(this TableLike source) => source.GetAliased();

    private static TableLike? Original(TableLike source)
    {
        if (source.AliasSource is { } declaration) return declaration;
        if (source.Node is TableNode { DeclarationRelation: { } id } table)
            return new Table(table with { Relation = id, Alias = null, DeclarationRelation = null,
                DeclaredColumns = [.. table.DeclaredColumns.Select(c => c with { Relation = id })] });
        if (source.Node is not DerivedTableNode { IsTableAlias: true } alias) return null;
        var input = alias.Query switch
        {
            TableProjectionNode n => n.Source,
            SelectNode { From: { } from } => from,
            _ => throw new KordaOrmException("KORM-MODEL-001", "TableAlias", "The alias has no source relation.")
        };
        return MutationModel.ModelSource(input, source.Captured);
    }

    private static string RelationName(TableLike source) => source.Node switch
    {
        TableNode n => n.Alias ?? n.Name.Segments[^1],
        DerivedTableNode n => n.Alias,
        CteReferenceNode n => n.Alias,
        SqlFragmentTableNode n => n.Alias,
        TableFunctionNode n => n.Alias,
        RelationDecorationNode n => n.Alias,
        JsonTableNode n => n.Alias,
        XmlTableNode n => n.Alias,
        DataChangeDeltaNode n => n.Alias,
        _ => throw new KordaOrmException("KORM-SCOPE-001", "TableAlias", "A grouped relation has no single lexical name.")
    };

    private static ResultShape? SourceShape(TableLike source) => source.ProjectedShape ?? (source.Node switch
    {
        TableNode { DeclaredColumns.IsEmpty: false } n => ResultShape.Flat([.. n.DeclaredColumns.Select((c, i) =>
            new ResultColumn(i, c.Name.Segments[^1], c.Type, c.ConversionId))]),
        DerivedTableNode n => n.Columns,
        CteReferenceNode n => n.Columns,
        TableFunctionNode n => ResultShape.Flat(n.Columns),
        RelationDecorationNode n => n.Shape,
        JsonTableNode n => n.Shape,
        XmlTableNode n => n.Shape,
        SqlFragmentTableNode n => n.Shape,
        DataChangeDeltaNode n => n.Shape,
        _ => null
    });

    private static string FieldName(IField field) => ((IFieldPayload)field).Node switch
    {
        ColumnNode n => n.Name.Segments[^1],
        AliasNode n => n.Alias,
        _ => throw new KordaOrmException("KORM-QUERY-002", "TableAlias", "A column alias requires a named field.")
    };

    // JoinTable.fields0 exports both sides in source order, including USING keys. A semi-join exposes its left side.
    internal static ImmutableArray<ColumnNode> SourceColumns(TableLike source, bool nullable = false)
    {
        if (source.Node is JoinedRelationNode join)
        {
            var kind = join.Join.JoinKind;
            var left = SourceColumns(MutationModel.ModelSource(join.Left, source.Captured), nullable || kind is JoinKind.Right or JoinKind.Full or JoinKind.NaturalRight or JoinKind.NaturalFull);
            if (kind is JoinKind.LeftSemi or JoinKind.LeftAnti || left.IsDefault) return left;
            var right = SourceColumns(MutationModel.ModelSource(join.Join.Right, source.Captured), nullable || kind is JoinKind.Left or JoinKind.Full or JoinKind.LateralLeft or JoinKind.NaturalLeft or JoinKind.NaturalFull);
            return right.IsDefault ? default : left.AddRange(right);
        }
        if (SourceShape(source) is not { } shape) return default;
        return [.. shape.Columns.Select(c => new ColumnNode(source.Id, new SqlName([c.Alias]),
            nullable ? SqlSemanticBuilder.OuterJoinColumn(c.Type) : c.Type, c.ConversionId))];
    }

    private static TableView CreateAlias(TableLike source, string alias, ImmutableArray<string> names,
        Func<ResultColumn, int, string>? mapper)
    {
        alias = SqlName.Segment(alias);
        var original = Original(source) ?? source;
        var shape = SourceShape(original);
        QueryNode query = new TableProjectionNode(original.Node, null);
        if (!names.IsEmpty || mapper is not null || original.Node is JoinedRelationNode)
        {
            var fields = SourceColumns(original);
            if (fields.IsDefault || names.Length > fields.Length)
                throw new KordaOrmException("KORM-QUERY-002", "TableAlias", "Supply declared columns or an explicit join projection of sufficient degree.");
            var previous = mapper is null ? null : SourceShape(source);
            var items = ImmutableArray.CreateBuilder<ProjectionItem>(fields.Length);
            var columns = ImmutableArray.CreateBuilder<ResultColumn>(fields.Length);
            for (int i = 0; i < fields.Length; i++)
            {
                var field = fields[i];
                var column = new ResultColumn(i, field.Name.Segments[^1], field.Type, field.ConversionId);
                var target = SqlName.Segment(mapper is not null ? mapper(previous?.Columns[i] ?? column, i)
                    : i < names.Length ? names[i] : column.Alias);
                items.Add(new(field, target, field.Type));
                columns.Add(column with { Alias = target });
            }
            var result = columns.MoveToImmutable();
            shape = shape is null ? ResultShape.Flat(result) : new ResultShape(result, shape.Members);
            query = SqlSemanticBuilder.SelectProjection(items.MoveToImmutable()) with { From = original.Node };
        }
        return new(new DerivedTableNode(query, RelationId.Allocate(), alias) { IsTableAlias = true }, shape, original.Captured) { AliasSource = original };
    }
}
