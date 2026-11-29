namespace Korda.Orm;

public static partial class DmlOperations
{
    /// <summary>Replaces the filter with the conjunction of the ordered conditions. An empty group leaves the current guard intact.</summary>
    public static UpdateBuilder Where(this UpdateBuilder command, params Condition[] predicates) =>
        command.Where((IEnumerable<Condition>)predicates);

    /// <summary>Replaces the filter with the conjunction of the supplied conditions.</summary>
    public static UpdateBuilder Where(this UpdateBuilder command, IEnumerable<Condition> predicates) =>
        MutationPredicates.Combine(null, command.Captured, ConditionOperator.And, predicates) is { } group ? command.Where(group) : command;

    /// <summary>Appends the predicate using SQL AND.</summary>
    public static UpdateBuilder And(this UpdateBuilder command, Condition predicate) =>
        command.AddConditions(ConditionOperator.And, predicate);

    /// <summary>Appends the negated predicate using SQL AND.</summary>
    public static UpdateBuilder AndNot(this UpdateBuilder command, Condition predicate) =>
        command.And(predicate.Not());

    /// <summary>Appends the predicate using SQL OR.</summary>
    public static UpdateBuilder Or(this UpdateBuilder command, Condition predicate) =>
        command.AddConditions(ConditionOperator.Or, predicate);

    /// <summary>Appends the negated predicate using SQL OR.</summary>
    public static UpdateBuilder OrNot(this UpdateBuilder command, Condition predicate) =>
        command.Or(predicate.Not());

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static UpdateBuilder Where(this UpdateBuilder command, Field<bool> predicate) =>
        command.Where(Sql.Condition(predicate));

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static UpdateBuilder Where(this UpdateBuilder command, Field<bool?> predicate) =>
        command.Where(Sql.Condition(predicate));

    /// <summary>Uses a profile-specific declared SQL predicate.</summary>
    public static UpdateBuilder Where(this UpdateBuilder command, SqlFragment predicate) =>
        command.Where(DeclaredSql.Predicate(predicate));

    /// <summary>Uses a declared SQL predicate with ordered typed expression holes.</summary>
    public static UpdateBuilder Where(this UpdateBuilder command, SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        command.Where(Sql.Fragment(profile, text, children));

    /// <summary>Binds the supplied SQL fields in the declared predicate.</summary>
    public static UpdateBuilder Where(this UpdateBuilder command, SqlProfile profile, string text, IField firstBinding, params IField[] remainingBindings) =>
        command.Where(Sql.Fragment(profile, text, DeclaredSql.FieldParts(firstBinding, remainingBindings)));

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static UpdateBuilder And(this UpdateBuilder command, Field<bool> predicate) =>
        command.And(Sql.Condition(predicate));

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static UpdateBuilder And(this UpdateBuilder command, Field<bool?> predicate) =>
        command.And(Sql.Condition(predicate));

    /// <summary>Uses a profile-specific declared SQL predicate.</summary>
    public static UpdateBuilder And(this UpdateBuilder command, SqlFragment predicate) =>
        command.And(DeclaredSql.Predicate(predicate));

    /// <summary>Uses a declared SQL predicate with ordered typed expression holes.</summary>
    public static UpdateBuilder And(this UpdateBuilder command, SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        command.And(Sql.Fragment(profile, text, children));

    /// <summary>Binds the supplied SQL fields in the declared predicate.</summary>
    public static UpdateBuilder And(this UpdateBuilder command, SqlProfile profile, string text, IField firstBinding, params IField[] remainingBindings) =>
        command.And(Sql.Fragment(profile, text, DeclaredSql.FieldParts(firstBinding, remainingBindings)));

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static UpdateBuilder Or(this UpdateBuilder command, Field<bool> predicate) =>
        command.Or(Sql.Condition(predicate));

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static UpdateBuilder Or(this UpdateBuilder command, Field<bool?> predicate) =>
        command.Or(Sql.Condition(predicate));

    /// <summary>Uses a profile-specific declared SQL predicate.</summary>
    public static UpdateBuilder Or(this UpdateBuilder command, SqlFragment predicate) =>
        command.Or(DeclaredSql.Predicate(predicate));

    /// <summary>Uses a declared SQL predicate with ordered typed expression holes.</summary>
    public static UpdateBuilder Or(this UpdateBuilder command, SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        command.Or(Sql.Fragment(profile, text, children));

    /// <summary>Binds the supplied SQL fields in the declared predicate.</summary>
    public static UpdateBuilder Or(this UpdateBuilder command, SqlProfile profile, string text, IField firstBinding, params IField[] remainingBindings) =>
        command.Or(Sql.Fragment(profile, text, DeclaredSql.FieldParts(firstBinding, remainingBindings)));

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static UpdateBuilder AndNot(this UpdateBuilder command, Field<bool> predicate) =>
        command.AndNot(Sql.Condition(predicate));

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static UpdateBuilder AndNot(this UpdateBuilder command, Field<bool?> predicate) =>
        command.AndNot(Sql.Condition(predicate));

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static UpdateBuilder OrNot(this UpdateBuilder command, Field<bool> predicate) =>
        command.OrNot(Sql.Condition(predicate));

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static UpdateBuilder OrNot(this UpdateBuilder command, Field<bool?> predicate) =>
        command.OrNot(Sql.Condition(predicate));

    /// <summary>Uses EXISTS with the complete correlated query.</summary>
    public static UpdateBuilder WhereExists<T>(this UpdateBuilder command, Query<T> query) =>
        command.Where(Sql.Exists(query));

    /// <summary>Tests the existence of rows in the supplied relation.</summary>
    public static UpdateBuilder WhereExists(this UpdateBuilder command, TableLike table) =>
        command.Where(MutationPredicates.Exists(table));

    /// <summary>Uses NOT EXISTS with the complete correlated query.</summary>
    public static UpdateBuilder WhereNotExists<T>(this UpdateBuilder command, Query<T> query) =>
        command.Where(Sql.NotExists(query));

    /// <summary>Tests the existence of rows in the supplied relation.</summary>
    public static UpdateBuilder WhereNotExists(this UpdateBuilder command, TableLike table) =>
        command.Where(MutationPredicates.Exists(table).Not());

    /// <summary>Uses EXISTS with the complete correlated query.</summary>
    public static UpdateBuilder AndExists<T>(this UpdateBuilder command, Query<T> query) =>
        command.And(Sql.Exists(query));

    /// <summary>Tests the existence of rows in the supplied relation.</summary>
    public static UpdateBuilder AndExists(this UpdateBuilder command, TableLike table) =>
        command.And(MutationPredicates.Exists(table));

    /// <summary>Uses NOT EXISTS with the complete correlated query.</summary>
    public static UpdateBuilder AndNotExists<T>(this UpdateBuilder command, Query<T> query) =>
        command.And(Sql.NotExists(query));

    /// <summary>Tests the existence of rows in the supplied relation.</summary>
    public static UpdateBuilder AndNotExists(this UpdateBuilder command, TableLike table) =>
        command.And(MutationPredicates.Exists(table).Not());

    /// <summary>Uses EXISTS with the complete correlated query.</summary>
    public static UpdateBuilder OrExists<T>(this UpdateBuilder command, Query<T> query) =>
        command.Or(Sql.Exists(query));

    /// <summary>Tests the existence of rows in the supplied relation.</summary>
    public static UpdateBuilder OrExists(this UpdateBuilder command, TableLike table) =>
        command.Or(MutationPredicates.Exists(table));

    /// <summary>Uses NOT EXISTS with the complete correlated query.</summary>
    public static UpdateBuilder OrNotExists<T>(this UpdateBuilder command, Query<T> query) =>
        command.Or(Sql.NotExists(query));

    /// <summary>Tests the existence of rows in the supplied relation.</summary>
    public static UpdateBuilder OrNotExists(this UpdateBuilder command, TableLike table) =>
        command.Or(MutationPredicates.Exists(table).Not());

    /// <summary>Appends a conjunction of ordered predicates.</summary>
    public static UpdateBuilder AddConditions(this UpdateBuilder command, params Condition[] predicates) =>
        command.AddConditions(ConditionOperator.And, (IEnumerable<Condition>)predicates);

    /// <summary>Appends a conjunction of ordered predicates.</summary>
    public static UpdateBuilder AddConditions(this UpdateBuilder command, IEnumerable<Condition> predicates) =>
        command.AddConditions(ConditionOperator.And, predicates);

    /// <summary>Appends an ordered group under the given SQL connective.</summary>
    public static UpdateBuilder AddConditions(this UpdateBuilder command, ConditionOperator kind, params Condition[] predicates) =>
        command.AddConditions(kind, (IEnumerable<Condition>)predicates);

    /// <summary>Appends an ordered group under the given SQL connective.</summary>
    public static UpdateBuilder AddConditions(this UpdateBuilder command, ConditionOperator kind, IEnumerable<Condition> predicates) =>
        MutationPredicates.Combine(((UpdateNode)command.Node).Where, command.Captured, kind, predicates) is { } group ?
            command.Where(group) : command;

    /// <summary>Uses a trusted table-expression fragment with an independent alias and declared column shape.</summary>
    public static UpdateBuilder From(this UpdateBuilder command, SqlFragment fragment, string alias, ResultShape shape) =>
        command.From(fragment.AsTable(alias, shape));

    /// <summary>Declares a table expression with fixed SQL text and typed template children.</summary>
    public static UpdateBuilder From(this UpdateBuilder command, SqlProfile profile, string text, string alias, ResultShape shape,
        params SqlTemplatePart[] children) =>
        command.From(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Declares a table expression using the supplied typed fields for its placeholders.</summary>
    public static UpdateBuilder From(this UpdateBuilder command, SqlProfile profile, string text, string alias, ResultShape shape,
        IField firstBinding, params IField[] remainingBindings) =>
        command.From(Sql.Fragment(profile, text, DeclaredSql.FieldParts(firstBinding, remainingBindings)), alias, shape);

    /// <summary>Uses a fixed SQL name as the relation source.</summary>
    public static UpdateBuilder From(this UpdateBuilder command, SqlName name) =>
        command.From(Table.Define(name));

    /// <summary>Replaces the source list with this ordered collection.</summary>
    public static UpdateBuilder From(this UpdateBuilder command, IEnumerable<TableLike> tables) =>
        command.From(tables.ToArray());

    /// <summary>Appends the source list in the supplied order.</summary>
    public static UpdateBuilder AddFrom(this UpdateBuilder command, params TableLike[] tables) =>
        command.AddFrom((IEnumerable<TableLike>)tables);

    /// <summary>Appends an ordered collection of relation sources and their captured values.</summary>
    public static UpdateBuilder AddFrom(this UpdateBuilder command, IEnumerable<TableLike> tables)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(tables);
        var original = (UpdateNode)command.Node;
        var (nodes, captured) = DmlValidator.Sources(tables.ToArray(), command.Captured);
        return new(original with { From = original.From.AddRange(nodes) }, captured);
    }
}
