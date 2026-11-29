namespace Korda.Orm;

public static partial class DmlOperations
{
    /// <summary>Appends an AND predicate to the conflict UPDATE branch.</summary>
    public static InsertBuilder Where(this InsertBuilder command, Condition predicate) => command.AddConditions(predicate);

    /// <summary>Appends an ordered group of conditions to the UPDATE branch.</summary>
    public static InsertBuilder Where(this InsertBuilder command, params Condition[] predicates) => command.AddConditions(predicates);

    /// <summary>Appends a conjunction in enumeration order to the UPDATE branch.</summary>
    public static InsertBuilder Where(this InsertBuilder command, IEnumerable<Condition> predicates) => command.AddConditions(predicates);

    /// <summary>Appends the predicate using SQL AND.</summary>
    public static InsertBuilder And(this InsertBuilder command, Condition predicate) =>
        command.AddConditions(ConditionOperator.And, predicate);

    /// <summary>Appends the negated predicate using SQL AND.</summary>
    public static InsertBuilder AndNot(this InsertBuilder command, Condition predicate) =>
        command.And(predicate.Not());

    /// <summary>Appends the predicate using SQL OR.</summary>
    public static InsertBuilder Or(this InsertBuilder command, Condition predicate) =>
        command.AddConditions(ConditionOperator.Or, predicate);

    /// <summary>Appends the negated predicate using SQL OR.</summary>
    public static InsertBuilder OrNot(this InsertBuilder command, Condition predicate) =>
        command.Or(predicate.Not());

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static InsertBuilder Where(this InsertBuilder command, Field<bool> predicate) =>
        command.Where(Sql.Condition(predicate));

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static InsertBuilder Where(this InsertBuilder command, Field<bool?> predicate) =>
        command.Where(Sql.Condition(predicate));

    /// <summary>Uses a profile-specific declared SQL predicate.</summary>
    public static InsertBuilder Where(this InsertBuilder command, SqlFragment predicate) =>
        command.Where(DeclaredSql.Predicate(predicate));

    /// <summary>Uses a declared SQL predicate with ordered typed expression holes.</summary>
    public static InsertBuilder Where(this InsertBuilder command, SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        command.Where(Sql.Fragment(profile, text, children));

    /// <summary>Binds the supplied SQL fields in the declared predicate.</summary>
    public static InsertBuilder Where(this InsertBuilder command, SqlProfile profile, string text, IField firstBinding, params IField[] remainingBindings) =>
        command.Where(Sql.Fragment(profile, text, DeclaredSql.FieldParts(firstBinding, remainingBindings)));

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static InsertBuilder And(this InsertBuilder command, Field<bool> predicate) =>
        command.And(Sql.Condition(predicate));

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static InsertBuilder And(this InsertBuilder command, Field<bool?> predicate) =>
        command.And(Sql.Condition(predicate));

    /// <summary>Uses a profile-specific declared SQL predicate.</summary>
    public static InsertBuilder And(this InsertBuilder command, SqlFragment predicate) =>
        command.And(DeclaredSql.Predicate(predicate));

    /// <summary>Uses a declared SQL predicate with ordered typed expression holes.</summary>
    public static InsertBuilder And(this InsertBuilder command, SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        command.And(Sql.Fragment(profile, text, children));

    /// <summary>Binds the supplied SQL fields in the declared predicate.</summary>
    public static InsertBuilder And(this InsertBuilder command, SqlProfile profile, string text, IField firstBinding, params IField[] remainingBindings) =>
        command.And(Sql.Fragment(profile, text, DeclaredSql.FieldParts(firstBinding, remainingBindings)));

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static InsertBuilder Or(this InsertBuilder command, Field<bool> predicate) =>
        command.Or(Sql.Condition(predicate));

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static InsertBuilder Or(this InsertBuilder command, Field<bool?> predicate) =>
        command.Or(Sql.Condition(predicate));

    /// <summary>Uses a profile-specific declared SQL predicate.</summary>
    public static InsertBuilder Or(this InsertBuilder command, SqlFragment predicate) =>
        command.Or(DeclaredSql.Predicate(predicate));

    /// <summary>Uses a declared SQL predicate with ordered typed expression holes.</summary>
    public static InsertBuilder Or(this InsertBuilder command, SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        command.Or(Sql.Fragment(profile, text, children));

    /// <summary>Binds the supplied SQL fields in the declared predicate.</summary>
    public static InsertBuilder Or(this InsertBuilder command, SqlProfile profile, string text, IField firstBinding, params IField[] remainingBindings) =>
        command.Or(Sql.Fragment(profile, text, DeclaredSql.FieldParts(firstBinding, remainingBindings)));

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static InsertBuilder AndNot(this InsertBuilder command, Field<bool> predicate) =>
        command.AndNot(Sql.Condition(predicate));

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static InsertBuilder AndNot(this InsertBuilder command, Field<bool?> predicate) =>
        command.AndNot(Sql.Condition(predicate));

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static InsertBuilder OrNot(this InsertBuilder command, Field<bool> predicate) =>
        command.OrNot(Sql.Condition(predicate));

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static InsertBuilder OrNot(this InsertBuilder command, Field<bool?> predicate) =>
        command.OrNot(Sql.Condition(predicate));

    /// <summary>Uses EXISTS with the complete correlated query.</summary>
    public static InsertBuilder WhereExists<T>(this InsertBuilder command, Query<T> query) =>
        command.Where(Sql.Exists(query));

    /// <summary>Tests the existence of rows in the supplied relation.</summary>
    public static InsertBuilder WhereExists(this InsertBuilder command, TableLike table) =>
        command.Where(MutationPredicates.Exists(table));

    /// <summary>Uses NOT EXISTS with the complete correlated query.</summary>
    public static InsertBuilder WhereNotExists<T>(this InsertBuilder command, Query<T> query) =>
        command.Where(Sql.NotExists(query));

    /// <summary>Tests the existence of rows in the supplied relation.</summary>
    public static InsertBuilder WhereNotExists(this InsertBuilder command, TableLike table) =>
        command.Where(MutationPredicates.Exists(table).Not());

    /// <summary>Uses EXISTS with the complete correlated query.</summary>
    public static InsertBuilder AndExists<T>(this InsertBuilder command, Query<T> query) =>
        command.And(Sql.Exists(query));

    /// <summary>Tests the existence of rows in the supplied relation.</summary>
    public static InsertBuilder AndExists(this InsertBuilder command, TableLike table) =>
        command.And(MutationPredicates.Exists(table));

    /// <summary>Uses NOT EXISTS with the complete correlated query.</summary>
    public static InsertBuilder AndNotExists<T>(this InsertBuilder command, Query<T> query) =>
        command.And(Sql.NotExists(query));

    /// <summary>Tests the existence of rows in the supplied relation.</summary>
    public static InsertBuilder AndNotExists(this InsertBuilder command, TableLike table) =>
        command.And(MutationPredicates.Exists(table).Not());

    /// <summary>Uses EXISTS with the complete correlated query.</summary>
    public static InsertBuilder OrExists<T>(this InsertBuilder command, Query<T> query) =>
        command.Or(Sql.Exists(query));

    /// <summary>Tests the existence of rows in the supplied relation.</summary>
    public static InsertBuilder OrExists(this InsertBuilder command, TableLike table) =>
        command.Or(MutationPredicates.Exists(table));

    /// <summary>Uses NOT EXISTS with the complete correlated query.</summary>
    public static InsertBuilder OrNotExists<T>(this InsertBuilder command, Query<T> query) =>
        command.Or(Sql.NotExists(query));

    /// <summary>Tests the existence of rows in the supplied relation.</summary>
    public static InsertBuilder OrNotExists(this InsertBuilder command, TableLike table) =>
        command.Or(MutationPredicates.Exists(table).Not());

    /// <summary>Appends a conjunction of ordered predicates.</summary>
    public static InsertBuilder AddConditions(this InsertBuilder command, params Condition[] predicates) =>
        command.AddConditions(ConditionOperator.And, (IEnumerable<Condition>)predicates);

    /// <summary>Appends a conjunction of ordered predicates.</summary>
    public static InsertBuilder AddConditions(this InsertBuilder command, IEnumerable<Condition> predicates) =>
        command.AddConditions(ConditionOperator.And, predicates);

    /// <summary>Appends an ordered group under the given SQL connective.</summary>
    public static InsertBuilder AddConditions(this InsertBuilder command, ConditionOperator kind, params Condition[] predicates) =>
        command.AddConditions(kind, (IEnumerable<Condition>)predicates);

    /// <summary>Appends an ordered group under the given SQL connective.</summary>
    public static InsertBuilder AddConditions(this InsertBuilder command, ConditionOperator kind, IEnumerable<Condition> predicates) =>
        MutationPredicates.Combine(((InsertNode)command.Node).Conflict?.UpdateWhere, command.Captured, kind, predicates) is { } group ?
            command.ConflictUpdateWhere(group) : command;


    /// <summary>Appends the predicate to the conflict target's index predicate.</summary>
    public static ConflictBuilder Where(this ConflictBuilder command, Condition predicate) =>
        command.Where(new[] { predicate });

    /// <summary>Appends a conjunction to the target's index predicate.</summary>
    public static ConflictBuilder Where(this ConflictBuilder command, params Condition[] predicates) =>
        command.Where((IEnumerable<Condition>)predicates);

    /// <summary>Appends the conditions in enumeration order to the conflict index predicate.</summary>
    public static ConflictBuilder Where(this ConflictBuilder command, IEnumerable<Condition> predicates) =>
        MutationPredicates.Combine(command.Target.Predicate, command.Captured, ConditionOperator.And, predicates) is { } group
            ? command.TargetWhere(group) : command;

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static ConflictBuilder Where(this ConflictBuilder command, Field<bool> predicate) =>
        command.Where(Sql.Condition(predicate));

    /// <summary>Uses a SQL Boolean field, preserving its three-valued result.</summary>
    public static ConflictBuilder Where(this ConflictBuilder command, Field<bool?> predicate) =>
        command.Where(Sql.Condition(predicate));

    /// <summary>Uses a profile-specific declared SQL predicate.</summary>
    public static ConflictBuilder Where(this ConflictBuilder command, SqlFragment predicate) =>
        command.Where(DeclaredSql.Predicate(predicate));

    /// <summary>Uses a declared SQL predicate with ordered typed expression holes.</summary>
    public static ConflictBuilder Where(this ConflictBuilder command, SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        command.Where(Sql.Fragment(profile, text, children));

    /// <summary>Binds the supplied SQL fields in the declared predicate.</summary>
    public static ConflictBuilder Where(this ConflictBuilder command, SqlProfile profile, string text, IField firstBinding, params IField[] remainingBindings) =>
        command.Where(Sql.Fragment(profile, text, DeclaredSql.FieldParts(firstBinding, remainingBindings)));

}
