using System.Collections.Immutable;
using D = Korda.Orm.Ddl;

namespace Korda.Orm;

/// <summary>An index key declared by an identifier or an ordered SQL expression.</summary>
public sealed class SqlIndexKey
{
    /// <summary>The identifier when the caller supplied an untyped name.</summary>
    public SqlName? Name { get; }
    /// <summary>The expression, its exact declared SQL type and its ordering.</summary>
    public SqlSortOperand? Sort { get; }
    internal SqlIndexKey(SqlName? name, SqlSortOperand? sort) => (Name, Sort) = (name, sort);

    /// <summary>Uses an unqualified column name.</summary>
    public static SqlIndexKey From(SqlName name) => new(DdlOperations.One(name), null);

    /// <summary>Uses the typed field in ascending order.</summary>
    public static SqlIndexKey From(IField field) => From(new SortField(field, SortDirection.Ascending, NullOrder.Unspecified));

    /// <summary>Retains the complete direction and null ordering of the typed key.</summary>
    public static SqlIndexKey From(SortField sort)
    {
        if (sort.Field is not IFieldPayload field || !Enum.IsDefined(sort.Direction) || !Enum.IsDefined(sort.Nulls))
            throw DdlOperations.Invalid("An index key requires a declared SQL expression and ordering.");
        return new(null, new(new(field.Node, sort.Direction, sort.Nulls), field.Captured));
    }
}

public static partial class DdlModel
{
    private static DefineIndex IndexState(DdlBuilder<D.Create, D.Index> b) => (DefineIndex)b.Node.Actions[0];

    private static DdlBuilder<D.Create, D.Index> IndexCopy(DdlBuilder<D.Create, D.Index> b, DefineIndex i, ParameterValues? captured = null)
    {
        var nodes = i.Keys.Select(key => key.Expression);
        if (i.Predicate is { } condition) nodes = nodes.Append(condition);
        return new(b.Node with { Actions = [i] }, ModelCaptures.From(captured ?? b.Captured, nodes));
    }

    /// <summary>Gets the optional CREATE index name or the identity used in ALTER and DROP.</summary>
    public static SqlIndex? GetIndex<V>(this DdlBuilder<V, D.Index> b) => b.Node.Name is { } n ? Sql.Index(n) : null;

    /// <summary>Replaces the index identity. CREATE permits an anonymous declaration.</summary>
    public static DdlBuilder<V, D.Index> WithIndex<V>(this DdlBuilder<V, D.Index> b, SqlIndex? index) =>
        index is not null ? Target(b, index.Name) : b.Node.Verb == DdlVerb.Create ? Copy(b, b.Node with { Name = null }) :
        throw DdlOperations.Invalid("An ALTER or DROP index requires its name.");

    /// <summary>Gets the complete index target table declaration.</summary>
    public static Table? GetTable(this DdlBuilder<D.Create, D.Index> b) => IndexState(b).SourceTable is { } t ? new(t) : null;

    /// <summary>Replaces the index target. The surviving expressions must bind to the new target before completion.</summary>
    public static DdlBuilder<D.Create, D.Index> WithTable(this DdlBuilder<D.Create, D.Index> b, Table? table)
    {
        if (table is not null) DdlOperations.TableName(table);
        return IndexCopy(b, IndexState(b) with { Table = table?.Node.Name, TargetRelation = table?.Id, SourceTable = table?.Node });
    }

    /// <summary>Gets the name and typed expression keys in their original order.</summary>
    public static ImmutableArray<SqlIndexKey> GetOn(this DdlBuilder<D.Create, D.Index> b) =>
        [.. IndexState(b).OrderedKeys().Select(key => new SqlIndexKey(key.Name, key.Sort is { } sort ? new(sort, b.Captured) : null))];

    /// <summary>Replaces all ordered keys, including names without a declared field type.</summary>
    public static DdlBuilder<D.Create, D.Index> WithOn(this DdlBuilder<D.Create, D.Index> b, IEnumerable<SqlIndexKey> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var names = ImmutableArray.CreateBuilder<SqlName>();
        var sorts = ImmutableArray.CreateBuilder<SortNode>();
        var order = ImmutableArray.CreateBuilder<bool>();
        var captures = b.Captured;
        foreach (var key in keys)
        {
            if (key?.Name is { } n) { names.Add(n); order.Add(true); }
            else if (key?.Sort is { } sort)
            {
                sorts.Add(new(sort.Field.Node, sort.Direction, sort.Nulls)); order.Add(false);
                captures = ParameterValues.MergeCaptured(captures, sort.Field.Captured);
            }
            else throw DdlOperations.Invalid("An index key declaration is required.");
        }
        return IndexCopy(b, IndexState(b) with { Keys = sorts.ToImmutable(), NamedKeys = names.ToImmutable(),
            KeyIsNamed = names.Count > 0 && sorts.Count > 0 ? order.ToImmutable() : [] }, captures);
    }

    /// <summary>Gets ordered include columns with the original field type and conversion when supplied.</summary>
    public static ImmutableArray<SqlKeyColumn> GetInclude(this DdlBuilder<D.Create, D.Index> b)
    {
        var i = IndexState(b);
        return [.. i.Include.Select((name, ordinal) => new SqlKeyColumn(name, i.IncludeFields.IsEmpty ? null : i.IncludeFields[ordinal]))];
    }

    /// <summary>Replaces the included column declarations.</summary>
    public static DdlBuilder<D.Create, D.Index> WithInclude(this DdlBuilder<D.Create, D.Index> b, IEnumerable<SqlKeyColumn> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        var items = columns.ToImmutableArray();
        if (items.Any(c => c is null)) throw DdlOperations.Invalid("An included column is required.");
        return IndexCopy(b, IndexState(b) with { Include = [.. items.Select(c => c.Name)],
            IncludeFields = [.. items.Select(c => (ColumnNode?)c.Field?.Node)] });
    }

    /// <summary>Gets the declared partial index predicate.</summary>
    public static Condition? GetWhere(this DdlBuilder<D.Create, D.Index> b) =>
        IndexState(b).Predicate is { } p ? new(p, ModelCaptures.From(b.Captured, [p])) : null;

    /// <summary>Replaces the partial index predicate or clears it.</summary>
    public static DdlBuilder<D.Create, D.Index> WithWhere(this DdlBuilder<D.Create, D.Index> b, Condition? condition) =>
        IndexCopy(b, IndexState(b) with { Predicate = condition?.Node },
            condition is null ? b.Captured : ParameterValues.MergeCaptured(b.Captured, condition.Captured));

    /// <summary>Gets whether the index is unique.</summary>
    public static bool GetUnique(this DdlBuilder<D.Create, D.Index> b) => IndexState(b).Unique;

    /// <summary>Replaces the unique-index flag.</summary>
    public static DdlBuilder<D.Create, D.Index> WithUnique(this DdlBuilder<D.Create, D.Index> b, bool unique) =>
        IndexCopy(b, IndexState(b) with { Unique = unique });

    /// <summary>Gets the independent null-key exclusion flag.</summary>
    public static bool GetExcludeNullKeys(this DdlBuilder<D.Create, D.Index> b) => IndexState(b).ExcludeNullKeys;

    /// <summary>Replaces the null-key exclusion flag.</summary>
    public static DdlBuilder<D.Create, D.Index> WithExcludeNullKeys(this DdlBuilder<D.Create, D.Index> b, bool enabled) =>
        IndexCopy(b, IndexState(b) with { ExcludeNullKeys = enabled });

    /// <summary>Gets the owner table used for an index rename.</summary>
    public static Table? GetOn(this DdlBuilder<D.Alter, D.Index> b) => b.Node.IndexOwnerTable is { } table ? new(table) : null;

    /// <summary>Gets the owner table used for an index drop.</summary>
    public static Table? GetOn(this DdlBuilder<D.Drop, D.Index> b) => b.Node.IndexOwnerTable is { } table ? new(table) : null;

    /// <summary>Gets the rename destination, independently of the optional table operand.</summary>
    public static SqlIndex? GetRenameTo(this DdlBuilder<D.Alter, D.Index> b) => b.Node.Actions.SingleOrDefault() switch
    {
        RenameObject r => Sql.Index(r.NewName), AlterIndexOn { NewName: { } name } => Sql.Index(name), _ => null
    };

    private static DdlBuilder<D.Alter, D.Index> AlterIndex(DdlBuilder<D.Alter, D.Index> b, Table? table, SqlName? destination)
    {
        ImmutableArray<DdlAction> actions = table is not null ? [new AlterIndexOn(DdlOperations.TableName(table), destination)] :
            destination is not null ? [new RenameObject(b.Node.Name!, destination)] : [];
        return Copy(b, b.Node with { IndexOwnerTable = table?.Node, Actions = actions });
    }

    /// <summary>Replaces the index rename destination.</summary>
    public static DdlBuilder<D.Alter, D.Index> WithRenameTo(this DdlBuilder<D.Alter, D.Index> b, SqlIndex? target) =>
        AlterIndex(b, b.GetOn(), target?.Name);

    /// <summary>Replaces the owning table independently of the rename destination.</summary>
    public static DdlBuilder<D.Alter, D.Index> WithOn(this DdlBuilder<D.Alter, D.Index> b, Table? table) =>
        AlterIndex(b, table, b.GetRenameTo()?.Name);

    /// <summary>Replaces the owning table of a DROP INDEX.</summary>
    public static DdlBuilder<D.Drop, D.Index> WithOn(this DdlBuilder<D.Drop, D.Index> b, Table? table)
    {
        var drop = (DropObject)b.Node.Actions[0];
        if (table is not null) DdlOperations.TableName(table);
        return Copy(b, b.Node with { IndexOwnerTable = table?.Node, Actions = [drop with { OnTable = table?.Node.Name }] });
    }
}
