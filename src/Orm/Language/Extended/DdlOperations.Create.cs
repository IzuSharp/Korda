using System.Collections.Immutable;
using D = Korda.Orm.Ddl;

namespace Korda.Orm;

public static partial class DdlOperations
{
    /// <summary>Sets the CREATE TABLE AS query.</summary>
    public static DdlBuilder<D.Create, D.Table> As<T>(this DdlBuilder<D.Create, D.Table> b, Query<T> query)
    {
        var t = State<DefineTable>(b.Node);
        Require(t.As is null, "The SELECT body was already selected.");
        return With(b, t with { As = query.Node, SourceShape = query.Projection.Shape }, query.Captured);
    }

    /// <summary>Requests CTAS data population.</summary>
    public static DdlBuilder<D.Create, D.Table> WithData(this DdlBuilder<D.Create, D.Table> b) => Data(b, DdlDataMode.WithData);

    /// <summary>Requests CTAS without populating rows.</summary>
    public static DdlBuilder<D.Create, D.Table> WithNoData(this DdlBuilder<D.Create, D.Table> b) => Data(b, DdlDataMode.WithNoData);

    private static DdlBuilder<D.Create, D.Table> Data(DdlBuilder<D.Create, D.Table> b, DdlDataMode mode)
    {
        var t = State<DefineTable>(b.Node);
        Require(t.As is not null && t.Data == DdlDataMode.Default, "Data mode needs a SELECT and may be set once.");
        return With(b, t with { Data = mode });
    }

    /// <summary>Sets a table comment as literal metadata.</summary>
    public static DdlBuilder<D.Create, D.Table> Comment(this DdlBuilder<D.Create, D.Table> b, string comment)
    {
        ArgumentNullException.ThrowIfNull(comment);
        var t = State<DefineTable>(b.Node);
        Require(t.Comment is null, "A table comment already exists.");
        return With(b, t with { Comment = comment });
    }

    /// <summary>Sets the temporary table's ON COMMIT DeleteRows behavior.</summary>
    public static DdlBuilder<D.Create, D.Table> OnCommitDeleteRows(this DdlBuilder<D.Create, D.Table> b) => OnCommit(b, DdlCommitMode.DeleteRows);

    /// <summary>Sets the temporary table's ON COMMIT PreserveRows behavior.</summary>
    public static DdlBuilder<D.Create, D.Table> OnCommitPreserveRows(this DdlBuilder<D.Create, D.Table> b) => OnCommit(b, DdlCommitMode.PreserveRows);

    /// <summary>Sets the temporary table's ON COMMIT Drop behavior.</summary>
    public static DdlBuilder<D.Create, D.Table> OnCommitDrop(this DdlBuilder<D.Create, D.Table> b) => OnCommit(b, DdlCommitMode.Drop);

    private static DdlBuilder<D.Create, D.Table> OnCommit(DdlBuilder<D.Create, D.Table> b, DdlCommitMode mode)
    {
        var t = State<DefineTable>(b.Node);
        Require(t.OnCommit == DdlCommitMode.Default && t.Scope != DdlTableScope.Persistent,
            "ON COMMIT requires a temporary table and can be set once.");
        return With(b, t with { OnCommit = mode });
    }

    /// <summary>Supplies the ordered SELECT body of the view.</summary>
    public static DdlBuilder<D.Create, D.View> As<T>(this DdlBuilder<D.Create, D.View> b, Query<T> query) => ViewAs(b, query);

    /// <summary>Supplies the ordered SELECT body of the view.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> As<T>(this DdlBuilder<D.Create, D.MaterializedView> b, Query<T> query) => ViewAs(b, query);

    private static DdlBuilder<D.Create, O> ViewAs<T, O>(DdlBuilder<D.Create, O> b, Query<T> query)
    {
        var view = State<DefineView>(b.Node);
        Require(view.As is null, "A SELECT body already exists.");
        var names = view.OutputNames;
        if (b.ViewOutputName is { } nameOf)
        {
            var outputs = ImmutableArray.CreateBuilder<SqlName>(query.Projection.Fields.Length);
            foreach (var field in query.Projection.Fields) outputs.Add(One(nameOf(field, outputs.Count)));
            names = outputs.MoveToImmutable();
        }
        return With(b, view with { As = query.Node, SourceShape = query.Projection.Shape, OutputNames = names }, query.Captured);
    }

    /// <summary>Sets the domain's underlying SQL descriptor.</summary>
    public static DdlBuilder<D.Create, D.Domain> As<T>(this DdlBuilder<D.Create, D.Domain> b, SqlType<T> type)
    {
        var domain = State<DefineDomain>(b.Node);
        Require(domain.BaseType is null, "A domain base type already exists.");
        return With(b, domain with { BaseType = type.Descriptor });
    }

    /// <summary>Sets the domain's default expression.</summary>
    public static DdlBuilder<D.Create, D.Domain> Default<T>(this DdlBuilder<D.Create, D.Domain> b, Field<T> value)
    {
        var domain = State<DefineDomain>(b.Node);
        Require(domain.Default is null && domain.BaseType == value.TypeDescriptor, "A compatible domain default can be supplied once.");
        return With(b, domain with { Default = value.Node, DefaultType = value.TypeDescriptor }, value.Captured);
    }

    /// <summary>Sets an explicitly typed literal domain default.</summary>
    public static DdlBuilder<D.Create, D.Domain> Default<T>(this DdlBuilder<D.Create, D.Domain> b, T value, SqlType<T> type) =>
        b.Default(new Field<T>(type, SqlSemanticBuilder.Literal(LiteralValue.Create(value, type), type.Descriptor), ParameterValues.Empty));

    /// <summary>Appends the domain's check constraints.</summary>
    public static DdlBuilder<D.Create, D.Domain> Constraints(this DdlBuilder<D.Create, D.Domain> b, params SqlConstraint[] constraints)
    {
        var domain = State<DefineDomain>(b.Node);
        var result = domain.Constraints.ToBuilder();
        var captures = b.Captured;
        foreach (var constraint in constraints)
        {
            Require(constraint.Node.Kind == DdlConstraintKind.Check, "A domain constraint requires a CHECK predicate.");
            result.Add(constraint.Node);
            captures = ParameterValues.MergeCaptured(captures, constraint.Captured);
        }
        return new(b.Node with { Actions = [domain with { Constraints = result.ToImmutable() }] }, captures);
    }

    /// <summary>Defines a named enum representation, including an explicitly empty label list.</summary>
    public static DdlBuilder<D.Create, D.Type> AsEnum(this DdlBuilder<D.Create, D.Type> b, params string[] labels)
    {
        Require(b.Node.Actions.IsEmpty, "The type representation is already selected.");
        return With(b, new DefineEnum([.. labels]));
    }

    /// <summary>Defines the ordered attributes of a composite type.</summary>
    public static DdlBuilder<D.Create, D.Type> As(this DdlBuilder<D.Create, D.Type> b, params SqlColumnDefinition[] attributes)
    {
        Require(b.Node.Actions.IsEmpty && attributes.All(a => a.Column.Default is null && a.Column.GeneratedExpression is null &&
            a.Column.Identity == DdlIdentity.Default), "A composite type requires plain attribute definitions.");
        return With(b, new DefineComposite(attributes.Select(a => a.Column).ToImmutableArray()));
    }

    /// <summary>Sets an index target and ordered expression keys.</summary>
    public static DdlBuilder<D.Create, D.Index> On(this DdlBuilder<D.Create, D.Index> b, Table table, params SortField[] keys)
    {
        var index = State<DefineIndex>(b.Node);
        Require(index.Table is null && keys.Length > 0 && table.Node.Alias is null, "An unnamed or aliased index target or missing keys are invalid.");
        var result = ImmutableArray.CreateBuilder<SortNode>(keys.Length);
        var captures = b.Captured;
        foreach (var key in keys)
        {
            if (key.Field is not IFieldPayload field || !Enum.IsDefined(key.Direction) || !Enum.IsDefined(key.Nulls))
                throw Invalid("An index key requires a known SQL expression and order.");
            QueryValidator.ValidateExpression(field.Node, [table.Id], [], "DDL.Index.Key");
            result.Add(new(field.Node, key.Direction, key.Nulls));
            captures = ParameterValues.MergeCaptured(captures, field.Captured);
        }
        return new(b.Node with { Actions = [index with { Table = table.Node.Name, TargetRelation = table.Id, Keys = result.MoveToImmutable() }] }, captures);
    }

    /// <summary>Sets an index target with ascending expression keys.</summary>
    public static DdlBuilder<D.Create, D.Index> On(this DdlBuilder<D.Create, D.Index> b, Table table, params IField[] keys) =>
        b.On(table, keys.Select(k => new SortField(k, SortDirection.Ascending, NullOrder.Unspecified)).ToArray());

    /// <summary>Appends index include columns from the target table.</summary>
    public static DdlBuilder<D.Create, D.Index> Include(this DdlBuilder<D.Create, D.Index> b, params IField[] columns)
    {
        var index = State<DefineIndex>(b.Node);
        var names = index.Include.ToBuilder();
        foreach (var field in columns)
        {
            if (field is not IFieldPayload { Node: ColumnNode column } || index.TargetRelation != column.Relation)
                throw Invalid("An INCLUDE column must belong to the index target.");
            names.Add(column.Name);
        }
        return With(b, index with { Include = names.ToImmutable() });
    }

    /// <summary>Sets the predicate of a partial index.</summary>
    public static DdlBuilder<D.Create, D.Index> Where(this DdlBuilder<D.Create, D.Index> b, Condition condition)
    {
        var index = State<DefineIndex>(b.Node);
        Require(index.TargetRelation.HasValue && index.Predicate is null, "A partial index requires its target and a single predicate.");
        QueryValidator.ValidateExpression(condition.Node, [index.TargetRelation!.Value], [], "DDL.Index.Where");
        return With(b, index with { Predicate = condition.Node }, condition.Captured);
    }

    /// <summary>Requests an index that excludes null keys.</summary>
    public static DdlBuilder<D.Create, D.Index> ExcludeNullKeys(this DdlBuilder<D.Create, D.Index> b)
    {
        var index = State<DefineIndex>(b.Node);
        Require(!index.ExcludeNullKeys && index.Table is not null, "ExcludeNullKeys needs a complete index target and may be set once.");
        return With(b, index with { ExcludeNullKeys = true });
    }

    /// <summary>Appends inline definitions of indexes on the new table.</summary>
    public static DdlBuilder<D.Create, D.Table> Indexes(this DdlBuilder<D.Create, D.Table> b, params DdlBuilder<D.Create, D.Index>[] indexes)
    {
        var table = State<DefineTable>(b.Node);
        var elements = table.Elements.ToBuilder();
        var captures = b.Captured;
        foreach (var index in indexes)
        {
            var definition = State<DefineIndex>(index.ToCommand().Node);
            Require(definition.Table!.Segments.SequenceEqual(b.Node.Name!.Segments), "The inline index targets a different table.");
            elements.Add(new TableIndexElement(index.Node.Name, definition));
            captures = ParameterValues.MergeCaptured(captures, index.Captured);
        }
        return new(b.Node with { Actions = [table with { Elements = elements.ToImmutable() }] }, captures);
    }

    /// <summary>Appends a single inline index.</summary>
    public static DdlBuilder<D.Create, D.Table> Index(this DdlBuilder<D.Create, D.Table> b, DdlBuilder<D.Create, D.Index> index) => b.Indexes(index);

    private static SqlNode SequenceLiteral(long value) => SqlSemanticBuilder.Literal(new TypedLiteral.IntegerValue(value), SqlTypes.Int64.Descriptor);

    private static SequenceOption Option(SequenceOption original, SqlNode? value)
    {
        Require(original.Choice == DdlSequenceChoice.Unspecified, "The sequence option was already set.");
        return new(value is null ? DdlSequenceChoice.None : DdlSequenceChoice.Explicit, value);
    }

    private static DdlBuilder<V, D.Sequence> Sequence<V>(DdlBuilder<V, D.Sequence> b,
        Func<DefineSequence, DefineSequence> apply, ParameterValues? captured = null)
    {
        var state = b.Node.Actions.IsEmpty && b.Node.Verb == DdlVerb.Alter ? EmptySequence() : State<DefineSequence>(b.Node);
        return With(b, apply(state), captured);
    }

    /// <summary>Selects the integral SQL representation of a sequence.</summary>
    public static DdlBuilder<D.Create, D.Sequence> As<T>(this DdlBuilder<D.Create, D.Sequence> b, SqlType<T> type)
    {
        Require(type.Descriptor.Id.Value is "int16" or "int32" or "int64", "A sequence requires an integral SQL type.");
        return Sequence(b, s => s.Type is null ? s with { Type = type.Descriptor } : throw Invalid("Sequence type already selected."));
    }

    /// <summary>Restarts a sequence at its declared start value.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> Restart(this DdlBuilder<D.Alter, D.Sequence> b) => AlterAction(b, new RestartSequence(null));

    /// <summary>Restarts a sequence at an explicit value.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> RestartWith(this DdlBuilder<D.Alter, D.Sequence> b, long value) =>
        AlterAction(b, new RestartSequence(SequenceLiteral(value)));

    /// <summary>Sets the sequence StartWith option.</summary>
    public static DdlBuilder<D.Create, D.Sequence> StartWith(this DdlBuilder<D.Create, D.Sequence> b, long value) =>
        Sequence(b, s => s with { Start = Option(s.Start, SequenceLiteral(value)) });

    /// <summary>Sets the sequence StartWith option.</summary>
    public static DdlBuilder<D.Create, D.Sequence> StartWith(this DdlBuilder<D.Create, D.Sequence> b, Field<long> value) =>
        Sequence(b, s => s with { Start = Option(s.Start, value.Node) }, value.Captured);

    /// <summary>Sets the sequence StartWith option.</summary>
    public static DdlBuilder<D.Create, D.Sequence> StartWith(this DdlBuilder<D.Create, D.Sequence> b, Param<long> value) =>
        Sequence(b, s => s with { Start = Option(s.Start, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor)) });

    /// <summary>Sets the sequence IncrementBy option.</summary>
    public static DdlBuilder<D.Create, D.Sequence> IncrementBy(this DdlBuilder<D.Create, D.Sequence> b, long value) =>
        Sequence(b, s => s with { Increment = Option(s.Increment, SequenceLiteral(value)) });

    /// <summary>Sets the sequence IncrementBy option.</summary>
    public static DdlBuilder<D.Create, D.Sequence> IncrementBy(this DdlBuilder<D.Create, D.Sequence> b, Field<long> value) =>
        Sequence(b, s => s with { Increment = Option(s.Increment, value.Node) }, value.Captured);

    /// <summary>Sets the sequence IncrementBy option.</summary>
    public static DdlBuilder<D.Create, D.Sequence> IncrementBy(this DdlBuilder<D.Create, D.Sequence> b, Param<long> value) =>
        Sequence(b, s => s with { Increment = Option(s.Increment, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor)) });

    /// <summary>Sets the sequence MinValue option.</summary>
    public static DdlBuilder<D.Create, D.Sequence> MinValue(this DdlBuilder<D.Create, D.Sequence> b, long value) =>
        Sequence(b, s => s with { Min = Option(s.Min, SequenceLiteral(value)) });

    /// <summary>Sets the sequence MinValue option.</summary>
    public static DdlBuilder<D.Create, D.Sequence> MinValue(this DdlBuilder<D.Create, D.Sequence> b, Field<long> value) =>
        Sequence(b, s => s with { Min = Option(s.Min, value.Node) }, value.Captured);

    /// <summary>Sets the sequence MinValue option.</summary>
    public static DdlBuilder<D.Create, D.Sequence> MinValue(this DdlBuilder<D.Create, D.Sequence> b, Param<long> value) =>
        Sequence(b, s => s with { Min = Option(s.Min, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor)) });

    /// <summary>Explicitly disables the sequence MinValue option.</summary>
    public static DdlBuilder<D.Create, D.Sequence> NoMinValue(this DdlBuilder<D.Create, D.Sequence> b) =>
        Sequence(b, s => s with { Min = Option(s.Min, null) });

    /// <summary>Sets the sequence MaxValue option.</summary>
    public static DdlBuilder<D.Create, D.Sequence> MaxValue(this DdlBuilder<D.Create, D.Sequence> b, long value) =>
        Sequence(b, s => s with { Max = Option(s.Max, SequenceLiteral(value)) });

    /// <summary>Sets the sequence MaxValue option.</summary>
    public static DdlBuilder<D.Create, D.Sequence> MaxValue(this DdlBuilder<D.Create, D.Sequence> b, Field<long> value) =>
        Sequence(b, s => s with { Max = Option(s.Max, value.Node) }, value.Captured);

    /// <summary>Sets the sequence MaxValue option.</summary>
    public static DdlBuilder<D.Create, D.Sequence> MaxValue(this DdlBuilder<D.Create, D.Sequence> b, Param<long> value) =>
        Sequence(b, s => s with { Max = Option(s.Max, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor)) });

    /// <summary>Explicitly disables the sequence MaxValue option.</summary>
    public static DdlBuilder<D.Create, D.Sequence> NoMaxValue(this DdlBuilder<D.Create, D.Sequence> b) =>
        Sequence(b, s => s with { Max = Option(s.Max, null) });

    /// <summary>Sets the sequence Cache option.</summary>
    public static DdlBuilder<D.Create, D.Sequence> Cache(this DdlBuilder<D.Create, D.Sequence> b, long value) =>
        Sequence(b, s => s with { Cache = Option(s.Cache, SequenceLiteral(value)) });

    /// <summary>Sets the sequence Cache option.</summary>
    public static DdlBuilder<D.Create, D.Sequence> Cache(this DdlBuilder<D.Create, D.Sequence> b, Field<long> value) =>
        Sequence(b, s => s with { Cache = Option(s.Cache, value.Node) }, value.Captured);

    /// <summary>Sets the sequence Cache option.</summary>
    public static DdlBuilder<D.Create, D.Sequence> Cache(this DdlBuilder<D.Create, D.Sequence> b, Param<long> value) =>
        Sequence(b, s => s with { Cache = Option(s.Cache, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor)) });

    /// <summary>Explicitly disables the sequence Cache option.</summary>
    public static DdlBuilder<D.Create, D.Sequence> NoCache(this DdlBuilder<D.Create, D.Sequence> b) =>
        Sequence(b, s => s with { Cache = Option(s.Cache, null) });

    /// <summary>Sets the sequence cycling mode.</summary>
    public static DdlBuilder<D.Create, D.Sequence> Cycle(this DdlBuilder<D.Create, D.Sequence> b) =>
        Sequence(b, s => s.Cycle is null ? s with { Cycle = true } : throw Invalid("Cycle mode was already selected."));

    /// <summary>Sets the sequence cycling mode.</summary>
    public static DdlBuilder<D.Create, D.Sequence> NoCycle(this DdlBuilder<D.Create, D.Sequence> b) =>
        Sequence(b, s => s.Cycle is null ? s with { Cycle = false } : throw Invalid("Cycle mode was already selected."));

    /// <summary>Sets the sequence StartWith option.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> StartWith(this DdlBuilder<D.Alter, D.Sequence> b, long value) =>
        Sequence(b, s => s with { Start = Option(s.Start, SequenceLiteral(value)) });

    /// <summary>Sets the sequence StartWith option.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> StartWith(this DdlBuilder<D.Alter, D.Sequence> b, Field<long> value) =>
        Sequence(b, s => s with { Start = Option(s.Start, value.Node) }, value.Captured);

    /// <summary>Sets the sequence StartWith option.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> StartWith(this DdlBuilder<D.Alter, D.Sequence> b, Param<long> value) =>
        Sequence(b, s => s with { Start = Option(s.Start, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor)) });

    /// <summary>Sets the sequence IncrementBy option.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> IncrementBy(this DdlBuilder<D.Alter, D.Sequence> b, long value) =>
        Sequence(b, s => s with { Increment = Option(s.Increment, SequenceLiteral(value)) });

    /// <summary>Sets the sequence IncrementBy option.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> IncrementBy(this DdlBuilder<D.Alter, D.Sequence> b, Field<long> value) =>
        Sequence(b, s => s with { Increment = Option(s.Increment, value.Node) }, value.Captured);

    /// <summary>Sets the sequence IncrementBy option.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> IncrementBy(this DdlBuilder<D.Alter, D.Sequence> b, Param<long> value) =>
        Sequence(b, s => s with { Increment = Option(s.Increment, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor)) });

    /// <summary>Sets the sequence MinValue option.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> MinValue(this DdlBuilder<D.Alter, D.Sequence> b, long value) =>
        Sequence(b, s => s with { Min = Option(s.Min, SequenceLiteral(value)) });

    /// <summary>Sets the sequence MinValue option.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> MinValue(this DdlBuilder<D.Alter, D.Sequence> b, Field<long> value) =>
        Sequence(b, s => s with { Min = Option(s.Min, value.Node) }, value.Captured);

    /// <summary>Sets the sequence MinValue option.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> MinValue(this DdlBuilder<D.Alter, D.Sequence> b, Param<long> value) =>
        Sequence(b, s => s with { Min = Option(s.Min, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor)) });

    /// <summary>Explicitly disables the sequence MinValue option.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> NoMinValue(this DdlBuilder<D.Alter, D.Sequence> b) =>
        Sequence(b, s => s with { Min = Option(s.Min, null) });

    /// <summary>Sets the sequence MaxValue option.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> MaxValue(this DdlBuilder<D.Alter, D.Sequence> b, long value) =>
        Sequence(b, s => s with { Max = Option(s.Max, SequenceLiteral(value)) });

    /// <summary>Sets the sequence MaxValue option.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> MaxValue(this DdlBuilder<D.Alter, D.Sequence> b, Field<long> value) =>
        Sequence(b, s => s with { Max = Option(s.Max, value.Node) }, value.Captured);

    /// <summary>Sets the sequence MaxValue option.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> MaxValue(this DdlBuilder<D.Alter, D.Sequence> b, Param<long> value) =>
        Sequence(b, s => s with { Max = Option(s.Max, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor)) });

    /// <summary>Explicitly disables the sequence MaxValue option.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> NoMaxValue(this DdlBuilder<D.Alter, D.Sequence> b) =>
        Sequence(b, s => s with { Max = Option(s.Max, null) });

    /// <summary>Sets the sequence Cache option.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> Cache(this DdlBuilder<D.Alter, D.Sequence> b, long value) =>
        Sequence(b, s => s with { Cache = Option(s.Cache, SequenceLiteral(value)) });

    /// <summary>Sets the sequence Cache option.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> Cache(this DdlBuilder<D.Alter, D.Sequence> b, Field<long> value) =>
        Sequence(b, s => s with { Cache = Option(s.Cache, value.Node) }, value.Captured);

    /// <summary>Sets the sequence Cache option.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> Cache(this DdlBuilder<D.Alter, D.Sequence> b, Param<long> value) =>
        Sequence(b, s => s with { Cache = Option(s.Cache, SqlSemanticBuilder.Parameter(value.Id, value.Type.Descriptor)) });

    /// <summary>Explicitly disables the sequence Cache option.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> NoCache(this DdlBuilder<D.Alter, D.Sequence> b) =>
        Sequence(b, s => s with { Cache = Option(s.Cache, null) });

    /// <summary>Sets the sequence cycling mode.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> Cycle(this DdlBuilder<D.Alter, D.Sequence> b) =>
        Sequence(b, s => s.Cycle is null ? s with { Cycle = true } : throw Invalid("Cycle mode was already selected."));

    /// <summary>Sets the sequence cycling mode.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> NoCycle(this DdlBuilder<D.Alter, D.Sequence> b) =>
        Sequence(b, s => s.Cycle is null ? s with { Cycle = false } : throw Invalid("Cycle mode was already selected."));
}
