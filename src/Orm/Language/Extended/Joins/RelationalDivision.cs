using System.Collections.Immutable;
using System.Globalization;

namespace Korda.Orm;

/// <summary>A relational division awaiting the matching predicate between the dividend and divisor.</summary>
public sealed class DivideByOnStep
{
    private readonly TableLike dividend;
    private readonly TableLike divisor;
    internal DivideByOnStep(TableLike dividend, TableLike divisor) => (this.dividend, this.divisor) = (dividend, divisor);

    /// <summary>Supplies the condition that matches each required divisor row.</summary>
    public DivideByCondition On(Condition condition) => new(dividend, divisor, condition);
    /// <summary>Conjoins the fixed list of matching conditions.</summary>
    public DivideByCondition On(params Condition[] conditions) => On(Sql.And(conditions));
    /// <summary>Uses the truth value of a Boolean field.</summary>
    public DivideByCondition On(Field<bool> condition) => On(Sql.Condition(condition));
    /// <summary>Uses a nullable Boolean match condition.</summary>
    public DivideByCondition On(Field<bool?> condition) => On(Sql.Condition(condition));
    /// <summary>Uses a declared predicate fragment.</summary>
    public DivideByCondition On(SqlFragment condition) => On(condition.AsCondition());
    /// <summary>Uses predicate text with typed children for one SQL profile.</summary>
    public DivideByCondition On(SqlProfile profile, string text, params SqlTemplatePart[] children) => On(Sql.Fragment(profile, text, children));
}

/// <summary>An immutable relational division with a match predicate.</summary>
public sealed partial class DivideByCondition
{
    private readonly TableLike dividend;
    private readonly TableLike divisor;
    private readonly Condition predicate;
    internal DivideByCondition(TableLike dividend, TableLike divisor, Condition predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        (this.dividend, this.divisor, this.predicate) = (dividend, divisor, predicate);
    }

    /// <summary>Extends the relational division match predicate.</summary>
    public DivideByCondition And(Condition other) => new(dividend, divisor, predicate.And(other));
    /// <summary>Extends the relational division match predicate.</summary>
    public DivideByCondition And(Field<bool> other) => And(Sql.Condition(other));
    /// <summary>Extends the relational division match predicate.</summary>
    public DivideByCondition And(Field<bool?> other) => And(Sql.Condition(other));
    /// <summary>Extends the match with a declared predicate fragment.</summary>
    public DivideByCondition And(SqlFragment other) => And(other.AsCondition());
    /// <summary>Extends the match with a typed predicate template.</summary>
    public DivideByCondition And(SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        And(Sql.Fragment(profile, text, children));
    /// <summary>Tests existence of matching rows.</summary>
    public DivideByCondition AndExists(TableLike source) => And(MutationPredicates.Exists(source));
    /// <summary>Tests existence of matching rows.</summary>
    public DivideByCondition AndExists<T>(Query<T> source) => And(Sql.Exists(source));
    /// <summary>Extends the relational division match predicate.</summary>
    public DivideByCondition AndNot(Condition other) => new(dividend, divisor, predicate.And(other.Not()));
    /// <summary>Extends the relational division match predicate.</summary>
    public DivideByCondition AndNot(Field<bool> other) => AndNot(Sql.Condition(other));
    /// <summary>Extends the relational division match predicate.</summary>
    public DivideByCondition AndNot(Field<bool?> other) => AndNot(Sql.Condition(other));
    /// <summary>Tests existence of matching rows.</summary>
    public DivideByCondition AndNotExists(TableLike source) => AndNot(MutationPredicates.Exists(source));
    /// <summary>Tests existence of matching rows.</summary>
    public DivideByCondition AndNotExists<T>(Query<T> source) => AndNot(Sql.Exists(source));
    /// <summary>Extends the relational division match predicate.</summary>
    public DivideByCondition Or(Condition other) => new(dividend, divisor, predicate.Or(other));
    /// <summary>Extends the relational division match predicate.</summary>
    public DivideByCondition Or(Field<bool> other) => Or(Sql.Condition(other));
    /// <summary>Extends the relational division match predicate.</summary>
    public DivideByCondition Or(Field<bool?> other) => Or(Sql.Condition(other));
    /// <summary>Extends the match with a declared predicate fragment.</summary>
    public DivideByCondition Or(SqlFragment other) => Or(other.AsCondition());
    /// <summary>Extends the match with a typed predicate template.</summary>
    public DivideByCondition Or(SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        Or(Sql.Fragment(profile, text, children));
    /// <summary>Tests existence of matching rows.</summary>
    public DivideByCondition OrExists(TableLike source) => Or(MutationPredicates.Exists(source));
    /// <summary>Tests existence of matching rows.</summary>
    public DivideByCondition OrExists<T>(Query<T> source) => Or(Sql.Exists(source));
    /// <summary>Extends the relational division match predicate.</summary>
    public DivideByCondition OrNot(Condition other) => new(dividend, divisor, predicate.Or(other.Not()));
    /// <summary>Extends the relational division match predicate.</summary>
    public DivideByCondition OrNot(Field<bool> other) => OrNot(Sql.Condition(other));
    /// <summary>Extends the relational division match predicate.</summary>
    public DivideByCondition OrNot(Field<bool?> other) => OrNot(Sql.Condition(other));
    /// <summary>Tests existence of matching rows.</summary>
    public DivideByCondition OrNotExists(TableLike source) => OrNot(MutationPredicates.Exists(source));
    /// <summary>Tests existence of matching rows.</summary>
    public DivideByCondition OrNotExists<T>(Query<T> source) => OrNot(Sql.Exists(source));

    /// <summary>Returns distinct dividend groups having a match for every divisor row.</summary>
    public DerivedTable<T> Returning<T>(string alias, Projection<T> projection)
    {
        ArgumentNullException.ThrowIfNull(projection);
        var source = QueryProjection.Items(projection);
        var local = SqlSemanticBuilder.SourceRelations(dividend.Node).ToHashSet();
        var name = UniqueAlias(dividend.Node, divisor.Node, predicate.Node, source);
        var id = RelationId.Allocate();
        var keys = new List<ProjectionItem>();
        var output = ImmutableArray.CreateBuilder<ProjectionItem>(source.Length);
        SqlNode? correlate = null;
        foreach (var item in source)
        {
            var expression = SqlSemanticBuilder.Unalias(item.Expression);
            if (expression is ColumnNode column && local.Contains(column.Relation))
            {
                var key = keys.Find(k => QueryExpressions.Equivalent(k.Expression, column));
                if (key is null)
                {
                    string label = "k" + keys.Count.ToString(CultureInfo.InvariantCulture);
                    key = new(column, label, column.Type);
                    keys.Add(key);
                    var outer = new ColumnNode(id, new([label]), column.Type, column.ConversionId);
                    var eq = SqlSemanticBuilder.Compare(ComparisonKind.Eq, outer, column);
                    correlate = correlate is null ? eq : SqlSemanticBuilder.CombineTruth(BooleanKind.And, correlate, eq);
                }
                expression = new ColumnNode(id, new([key.Alias]), column.Type, column.ConversionId);
            }
            output.Add(item with { Expression = expression });
        }

        var unit = Sql.Literal(1);
        var one = new ProjectionItem(unit.Node, "unit", unit.TypeDescriptor);
        if (keys.Count == 0) keys.Add(one);
        var outerRows = SqlSemanticBuilder.DerivedTable(Select(dividend.Node, [.. keys], null), id, name);
        var matches = Select(dividend.Node, [one], correlate is null ? predicate.Node :
            SqlSemanticBuilder.CombineTruth(BooleanKind.And, correlate, predicate.Node));
        var missing = Select(divisor.Node, [one], new NotNode(new ExistsNode(matches)));
        var all = Select(outerRows, output.MoveToImmutable(), new NotNode(new ExistsNode(missing))) with
            { Distinct = new(SelectDistinctKind.Distinct, []) };
        var captures = ParameterValues.MergeCaptured(ParameterValues.MergeCaptured(dividend.Captured, divisor.Captured),
            ParameterValues.MergeCaptured(predicate.Captured, projection.Captured));
        return new Query<T>(projection, all, captures).AsTable(alias);
    }

    /// <summary>Returns a dynamic row over the declared scalar result columns.</summary>
    public DerivedTable<DynamicRecord> Returning(string alias, params IField[] fields) =>
        Returning(alias, Sql.SelectDynamic(fields).Projection);
    /// <summary>Freezes the ordered returning columns.</summary>
    public DerivedTable<DynamicRecord> Returning(string alias, IEnumerable<IField> fields) => Returning(alias, fields.ToArray());

    private static SelectNode Select(SqlNode from, ImmutableArray<ProjectionItem> projection, SqlNode? predicate) =>
        SqlSemanticBuilder.SelectProjection(projection) with { From = from, Where = predicate };

    private static string UniqueAlias(SqlNode dividend, SqlNode divisor, SqlNode condition, ImmutableArray<ProjectionItem> returning)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var visited = new HashSet<SqlNode>(ReferenceEqualityComparer.Instance);
        Add(dividend); Add(divisor); Add(condition);
        foreach (var item in returning) Add(item.Expression);
        string alias = "__korda_dividend";
        for (int i = 1; names.Contains(alias); i++) alias = "__korda_dividend" + i.ToString(CultureInfo.InvariantCulture);
        return alias;

        void Add(SqlNode node)
        {
            if (!visited.Add(node)) return;
            string? value = node switch
            {
                TableNode t => t.Alias ?? t.Name.Segments[^1], DerivedTableNode d => d.Alias,
                CteReferenceNode c => c.Alias, TableFunctionNode f => f.Alias, DataChangeDeltaNode d => d.Alias,
                SqlFragmentTableNode f => f.Alias, RelationDecorationNode d => d.Alias,
                JsonTableNode j => j.Alias, XmlTableNode x => x.Alias, _ => null
            };
            if (value is not null) names.Add(value);
            foreach (var child in QueryExpressions.Children(node)) Add(child);
        }
    }
}

public static partial class JoinOperations
{
    /// <summary>Starts relational division over the dividend and divisor relations.</summary>
    public static DivideByOnStep DivideBy(this TableLike dividend, TableLike divisor)
    {
        ArgumentNullException.ThrowIfNull(dividend);
        ArgumentNullException.ThrowIfNull(divisor);
        if (SqlSemanticBuilder.SourceRelations(dividend.Node).Intersect(SqlSemanticBuilder.SourceRelations(divisor.Node)).Any())
            throw new KordaOrmException("KORM-SCOPE-002", "DivideBy", "The dividend and divisor must have distinct lexical identities.");
        return new(dividend, divisor);
    }
}
