#nullable enable
namespace Korda.Orm;

public static partial class SelectFilters
{
    /// <summary>Gets the current WHERE condition with its own captured values.</summary>
    public static Condition? GetWhere<T>(this Query<T> query) =>
        Get(query, SelectFilterClause.Where);

    /// <summary>Replaces or clears the WHERE condition.</summary>
    public static Query<T> WithWhere<T>(this Query<T> query, Condition? predicate) =>
        Set(query, SelectFilterClause.Where, predicate);

    /// <summary>Sets the conjunction of conditions in WHERE.</summary>
    public static Query<T> Where<T>(this Query<T> query, IEnumerable<Condition> predicates) =>
        Add(query, SelectFilterClause.Where, ConditionOperator.And, predicates, append: false);

    /// <summary>Sets the conjunction of the supplied WHERE conditions.</summary>
    public static Query<T> Where<T>(this Query<T> query, params Condition[] predicates) =>
        query.Where((IEnumerable<Condition>)predicates);

    /// <summary>Uses a typed SQL Boolean in WHERE.</summary>
    public static Query<T> Where<T>(this Query<T> query, Field<bool> predicate) =>
        query.Where(Sql.Condition(predicate));

    /// <summary>Uses a typed SQL Boolean in WHERE.</summary>
    public static Query<T> Where<T>(this Query<T> query, Field<bool?> predicate) =>
        query.Where(Sql.Condition(predicate));

    /// <summary>Uses a declared predicate in WHERE.</summary>
    public static Query<T> Where<T>(this Query<T> query, SqlFragment predicate) =>
        query.Where(DeclaredSql.Predicate(predicate));

    /// <summary>Uses typed SQL parts in the WHERE predicate.</summary>
    public static Query<T> Where<T>(this Query<T> query, SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        query.Where(Sql.Fragment(profile, text, children));

    /// <summary>Uses typed field bindings in the WHERE predicate.</summary>
    public static Query<T> Where<T>(this Query<T> query, SqlProfile profile, string text, IField firstBinding, params IField[] remainingBindings) =>
        query.Where(Sql.Fragment(profile, text, DeclaredSql.FieldParts(firstBinding, remainingBindings)));

    /// <summary>Uses SQL EXISTS in WHERE.</summary>
    public static Query<T> WhereExists<T>(this Query<T> query, TableLike relation) =>
        query.Where(MutationPredicates.Exists(relation));

    /// <summary>Uses SQL NOT EXISTS in WHERE.</summary>
    public static Query<T> WhereNotExists<T>(this Query<T> query, TableLike relation) =>
        query.Where(MutationPredicates.Exists(relation).Not());

    /// <summary>Appends the condition in WHERE using SQL AND.</summary>
    public static Query<T> AndWhere<T>(this Query<T> query, Condition predicate) =>
        Add(query, SelectFilterClause.Where, ConditionOperator.And, [predicate], append: true);

    /// <summary>Uses a typed SQL Boolean in WHERE.</summary>
    public static Query<T> AndWhere<T>(this Query<T> query, Field<bool> predicate) =>
        query.AndWhere(Sql.Condition(predicate));

    /// <summary>Uses a typed SQL Boolean in WHERE.</summary>
    public static Query<T> AndWhere<T>(this Query<T> query, Field<bool?> predicate) =>
        query.AndWhere(Sql.Condition(predicate));

    /// <summary>Uses a declared predicate in WHERE.</summary>
    public static Query<T> AndWhere<T>(this Query<T> query, SqlFragment predicate) =>
        query.AndWhere(DeclaredSql.Predicate(predicate));

    /// <summary>Uses typed SQL parts in the WHERE predicate.</summary>
    public static Query<T> AndWhere<T>(this Query<T> query, SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        query.AndWhere(Sql.Fragment(profile, text, children));

    /// <summary>Uses typed field bindings in the WHERE predicate.</summary>
    public static Query<T> AndWhere<T>(this Query<T> query, SqlProfile profile, string text, IField firstBinding, params IField[] remainingBindings) =>
        query.AndWhere(Sql.Fragment(profile, text, DeclaredSql.FieldParts(firstBinding, remainingBindings)));

    /// <summary>Appends a three-valued negation in WHERE.</summary>
    public static Query<T> AndWhereNot<T>(this Query<T> query, Condition predicate) =>
        query.AndWhere(predicate.Not());

    /// <summary>Appends a three-valued negation in WHERE.</summary>
    public static Query<T> AndWhereNot<T>(this Query<T> query, Field<bool> predicate) =>
        query.AndWhere(Sql.Condition(predicate).Not());

    /// <summary>Appends a three-valued negation in WHERE.</summary>
    public static Query<T> AndWhereNot<T>(this Query<T> query, Field<bool?> predicate) =>
        query.AndWhere(Sql.Condition(predicate).Not());

    /// <summary>Uses SQL EXISTS in WHERE.</summary>
    public static Query<T> AndWhereExists<T>(this Query<T> query, TableLike relation) =>
        query.AndWhere(MutationPredicates.Exists(relation));

    /// <summary>Uses SQL NOT EXISTS in WHERE.</summary>
    public static Query<T> AndWhereNotExists<T>(this Query<T> query, TableLike relation) =>
        query.AndWhere(MutationPredicates.Exists(relation).Not());

    /// <summary>Appends the condition in WHERE using SQL OR.</summary>
    public static Query<T> OrWhere<T>(this Query<T> query, Condition predicate) =>
        Add(query, SelectFilterClause.Where, ConditionOperator.Or, [predicate], append: true);

    /// <summary>Uses a typed SQL Boolean in WHERE.</summary>
    public static Query<T> OrWhere<T>(this Query<T> query, Field<bool> predicate) =>
        query.OrWhere(Sql.Condition(predicate));

    /// <summary>Uses a typed SQL Boolean in WHERE.</summary>
    public static Query<T> OrWhere<T>(this Query<T> query, Field<bool?> predicate) =>
        query.OrWhere(Sql.Condition(predicate));

    /// <summary>Uses a declared predicate in WHERE.</summary>
    public static Query<T> OrWhere<T>(this Query<T> query, SqlFragment predicate) =>
        query.OrWhere(DeclaredSql.Predicate(predicate));

    /// <summary>Uses typed SQL parts in the WHERE predicate.</summary>
    public static Query<T> OrWhere<T>(this Query<T> query, SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        query.OrWhere(Sql.Fragment(profile, text, children));

    /// <summary>Uses typed field bindings in the WHERE predicate.</summary>
    public static Query<T> OrWhere<T>(this Query<T> query, SqlProfile profile, string text, IField firstBinding, params IField[] remainingBindings) =>
        query.OrWhere(Sql.Fragment(profile, text, DeclaredSql.FieldParts(firstBinding, remainingBindings)));

    /// <summary>Appends a three-valued negation in WHERE.</summary>
    public static Query<T> OrWhereNot<T>(this Query<T> query, Condition predicate) =>
        query.OrWhere(predicate.Not());

    /// <summary>Appends a three-valued negation in WHERE.</summary>
    public static Query<T> OrWhereNot<T>(this Query<T> query, Field<bool> predicate) =>
        query.OrWhere(Sql.Condition(predicate).Not());

    /// <summary>Appends a three-valued negation in WHERE.</summary>
    public static Query<T> OrWhereNot<T>(this Query<T> query, Field<bool?> predicate) =>
        query.OrWhere(Sql.Condition(predicate).Not());

    /// <summary>Uses SQL EXISTS in WHERE.</summary>
    public static Query<T> OrWhereExists<T>(this Query<T> query, TableLike relation) =>
        query.OrWhere(MutationPredicates.Exists(relation));

    /// <summary>Uses SQL NOT EXISTS in WHERE.</summary>
    public static Query<T> OrWhereNotExists<T>(this Query<T> query, TableLike relation) =>
        query.OrWhere(MutationPredicates.Exists(relation).Not());

    /// <summary>Appends the supplied predicate group within WHERE.</summary>
    public static Query<T> AddConditions<T>(this Query<T> query, Condition predicate) =>
        Add(query, SelectFilterClause.Where, ConditionOperator.And, [predicate], append: true);

    /// <summary>Appends the supplied predicate group within WHERE.</summary>
    public static Query<T> AddConditions<T>(this Query<T> query, ConditionOperator kind, Condition predicate) =>
        Add(query, SelectFilterClause.Where, kind, [predicate], append: true);

    /// <summary>Appends the supplied predicate group within WHERE.</summary>
    public static Query<T> AddConditions<T>(this Query<T> query, params Condition[] predicates) =>
        Add(query, SelectFilterClause.Where, ConditionOperator.And, predicates, append: true);

    /// <summary>Appends the supplied predicate group within WHERE.</summary>
    public static Query<T> AddConditions<T>(this Query<T> query, ConditionOperator kind, params Condition[] predicates) =>
        Add(query, SelectFilterClause.Where, kind, predicates, append: true);

    /// <summary>Appends the supplied predicate group within WHERE.</summary>
    public static Query<T> AddConditions<T>(this Query<T> query, IEnumerable<Condition> predicates) =>
        Add(query, SelectFilterClause.Where, ConditionOperator.And, predicates, append: true);

    /// <summary>Appends the supplied predicate group within WHERE.</summary>
    public static Query<T> AddConditions<T>(this Query<T> query, ConditionOperator kind, IEnumerable<Condition> predicates) =>
        Add(query, SelectFilterClause.Where, kind, predicates, append: true);

    /// <summary>Gets the current HAVING condition with its own captured values.</summary>
    public static Condition? GetHaving<T>(this Query<T> query) =>
        Get(query, SelectFilterClause.Having);

    /// <summary>Replaces or clears the HAVING condition.</summary>
    public static Query<T> WithHaving<T>(this Query<T> query, Condition? predicate) =>
        Set(query, SelectFilterClause.Having, predicate);

    /// <summary>Sets the conjunction of conditions in HAVING.</summary>
    public static Query<T> Having<T>(this Query<T> query, IEnumerable<Condition> predicates) =>
        Add(query, SelectFilterClause.Having, ConditionOperator.And, predicates, append: false);

    /// <summary>Sets the conjunction of the supplied HAVING conditions.</summary>
    public static Query<T> Having<T>(this Query<T> query, params Condition[] predicates) =>
        query.Having((IEnumerable<Condition>)predicates);

    /// <summary>Uses a typed SQL Boolean in HAVING.</summary>
    public static Query<T> Having<T>(this Query<T> query, Field<bool> predicate) =>
        query.Having(Sql.Condition(predicate));

    /// <summary>Uses a typed SQL Boolean in HAVING.</summary>
    public static Query<T> Having<T>(this Query<T> query, Field<bool?> predicate) =>
        query.Having(Sql.Condition(predicate));

    /// <summary>Uses a declared predicate in HAVING.</summary>
    public static Query<T> Having<T>(this Query<T> query, SqlFragment predicate) =>
        query.Having(DeclaredSql.Predicate(predicate));

    /// <summary>Uses typed SQL parts in the HAVING predicate.</summary>
    public static Query<T> Having<T>(this Query<T> query, SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        query.Having(Sql.Fragment(profile, text, children));

    /// <summary>Uses typed field bindings in the HAVING predicate.</summary>
    public static Query<T> Having<T>(this Query<T> query, SqlProfile profile, string text, IField firstBinding, params IField[] remainingBindings) =>
        query.Having(Sql.Fragment(profile, text, DeclaredSql.FieldParts(firstBinding, remainingBindings)));

    /// <summary>Appends the condition in HAVING using SQL AND.</summary>
    public static Query<T> AndHaving<T>(this Query<T> query, Condition predicate) =>
        Add(query, SelectFilterClause.Having, ConditionOperator.And, [predicate], append: true);

    /// <summary>Uses a typed SQL Boolean in HAVING.</summary>
    public static Query<T> AndHaving<T>(this Query<T> query, Field<bool> predicate) =>
        query.AndHaving(Sql.Condition(predicate));

    /// <summary>Uses a typed SQL Boolean in HAVING.</summary>
    public static Query<T> AndHaving<T>(this Query<T> query, Field<bool?> predicate) =>
        query.AndHaving(Sql.Condition(predicate));

    /// <summary>Uses a declared predicate in HAVING.</summary>
    public static Query<T> AndHaving<T>(this Query<T> query, SqlFragment predicate) =>
        query.AndHaving(DeclaredSql.Predicate(predicate));

    /// <summary>Uses typed SQL parts in the HAVING predicate.</summary>
    public static Query<T> AndHaving<T>(this Query<T> query, SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        query.AndHaving(Sql.Fragment(profile, text, children));

    /// <summary>Uses typed field bindings in the HAVING predicate.</summary>
    public static Query<T> AndHaving<T>(this Query<T> query, SqlProfile profile, string text, IField firstBinding, params IField[] remainingBindings) =>
        query.AndHaving(Sql.Fragment(profile, text, DeclaredSql.FieldParts(firstBinding, remainingBindings)));

    /// <summary>Appends a three-valued negation in HAVING.</summary>
    public static Query<T> AndHavingNot<T>(this Query<T> query, Condition predicate) =>
        query.AndHaving(predicate.Not());

    /// <summary>Appends a three-valued negation in HAVING.</summary>
    public static Query<T> AndHavingNot<T>(this Query<T> query, Field<bool> predicate) =>
        query.AndHaving(Sql.Condition(predicate).Not());

    /// <summary>Appends a three-valued negation in HAVING.</summary>
    public static Query<T> AndHavingNot<T>(this Query<T> query, Field<bool?> predicate) =>
        query.AndHaving(Sql.Condition(predicate).Not());

    /// <summary>Uses SQL EXISTS in HAVING.</summary>
    public static Query<T> AndHavingExists<T>(this Query<T> query, TableLike relation) =>
        query.AndHaving(MutationPredicates.Exists(relation));

    /// <summary>Uses SQL NOT EXISTS in HAVING.</summary>
    public static Query<T> AndHavingNotExists<T>(this Query<T> query, TableLike relation) =>
        query.AndHaving(MutationPredicates.Exists(relation).Not());

    /// <summary>Appends the condition in HAVING using SQL OR.</summary>
    public static Query<T> OrHaving<T>(this Query<T> query, Condition predicate) =>
        Add(query, SelectFilterClause.Having, ConditionOperator.Or, [predicate], append: true);

    /// <summary>Uses a typed SQL Boolean in HAVING.</summary>
    public static Query<T> OrHaving<T>(this Query<T> query, Field<bool> predicate) =>
        query.OrHaving(Sql.Condition(predicate));

    /// <summary>Uses a typed SQL Boolean in HAVING.</summary>
    public static Query<T> OrHaving<T>(this Query<T> query, Field<bool?> predicate) =>
        query.OrHaving(Sql.Condition(predicate));

    /// <summary>Uses a declared predicate in HAVING.</summary>
    public static Query<T> OrHaving<T>(this Query<T> query, SqlFragment predicate) =>
        query.OrHaving(DeclaredSql.Predicate(predicate));

    /// <summary>Uses typed SQL parts in the HAVING predicate.</summary>
    public static Query<T> OrHaving<T>(this Query<T> query, SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        query.OrHaving(Sql.Fragment(profile, text, children));

    /// <summary>Uses typed field bindings in the HAVING predicate.</summary>
    public static Query<T> OrHaving<T>(this Query<T> query, SqlProfile profile, string text, IField firstBinding, params IField[] remainingBindings) =>
        query.OrHaving(Sql.Fragment(profile, text, DeclaredSql.FieldParts(firstBinding, remainingBindings)));

    /// <summary>Appends a three-valued negation in HAVING.</summary>
    public static Query<T> OrHavingNot<T>(this Query<T> query, Condition predicate) =>
        query.OrHaving(predicate.Not());

    /// <summary>Appends a three-valued negation in HAVING.</summary>
    public static Query<T> OrHavingNot<T>(this Query<T> query, Field<bool> predicate) =>
        query.OrHaving(Sql.Condition(predicate).Not());

    /// <summary>Appends a three-valued negation in HAVING.</summary>
    public static Query<T> OrHavingNot<T>(this Query<T> query, Field<bool?> predicate) =>
        query.OrHaving(Sql.Condition(predicate).Not());

    /// <summary>Uses SQL EXISTS in HAVING.</summary>
    public static Query<T> OrHavingExists<T>(this Query<T> query, TableLike relation) =>
        query.OrHaving(MutationPredicates.Exists(relation));

    /// <summary>Uses SQL NOT EXISTS in HAVING.</summary>
    public static Query<T> OrHavingNotExists<T>(this Query<T> query, TableLike relation) =>
        query.OrHaving(MutationPredicates.Exists(relation).Not());

    /// <summary>Appends the supplied predicate group within HAVING.</summary>
    public static Query<T> AddHaving<T>(this Query<T> query, Condition predicate) =>
        Add(query, SelectFilterClause.Having, ConditionOperator.And, [predicate], append: true);

    /// <summary>Appends the supplied predicate group within HAVING.</summary>
    public static Query<T> AddHaving<T>(this Query<T> query, ConditionOperator kind, Condition predicate) =>
        Add(query, SelectFilterClause.Having, kind, [predicate], append: true);

    /// <summary>Appends the supplied predicate group within HAVING.</summary>
    public static Query<T> AddHaving<T>(this Query<T> query, params Condition[] predicates) =>
        Add(query, SelectFilterClause.Having, ConditionOperator.And, predicates, append: true);

    /// <summary>Appends the supplied predicate group within HAVING.</summary>
    public static Query<T> AddHaving<T>(this Query<T> query, ConditionOperator kind, params Condition[] predicates) =>
        Add(query, SelectFilterClause.Having, kind, predicates, append: true);

    /// <summary>Appends the supplied predicate group within HAVING.</summary>
    public static Query<T> AddHaving<T>(this Query<T> query, IEnumerable<Condition> predicates) =>
        Add(query, SelectFilterClause.Having, ConditionOperator.And, predicates, append: true);

    /// <summary>Appends the supplied predicate group within HAVING.</summary>
    public static Query<T> AddHaving<T>(this Query<T> query, ConditionOperator kind, IEnumerable<Condition> predicates) =>
        Add(query, SelectFilterClause.Having, kind, predicates, append: true);

    /// <summary>Gets the current QUALIFY condition with its own captured values.</summary>
    public static Condition? GetQualify<T>(this Query<T> query) =>
        Get(query, SelectFilterClause.Qualify);

    /// <summary>Replaces or clears the QUALIFY condition.</summary>
    public static Query<T> WithQualify<T>(this Query<T> query, Condition? predicate) =>
        Set(query, SelectFilterClause.Qualify, predicate);

    /// <summary>Sets the conjunction of conditions in QUALIFY.</summary>
    public static Query<T> Qualify<T>(this Query<T> query, IEnumerable<Condition> predicates) =>
        Add(query, SelectFilterClause.Qualify, ConditionOperator.And, predicates, append: false);

    /// <summary>Sets the conjunction of the supplied QUALIFY conditions.</summary>
    public static Query<T> Qualify<T>(this Query<T> query, params Condition[] predicates) =>
        query.Qualify((IEnumerable<Condition>)predicates);

    /// <summary>Uses a typed SQL Boolean in QUALIFY.</summary>
    public static Query<T> Qualify<T>(this Query<T> query, Field<bool> predicate) =>
        query.Qualify(Sql.Condition(predicate));

    /// <summary>Uses a typed SQL Boolean in QUALIFY.</summary>
    public static Query<T> Qualify<T>(this Query<T> query, Field<bool?> predicate) =>
        query.Qualify(Sql.Condition(predicate));

    /// <summary>Uses a declared predicate in QUALIFY.</summary>
    public static Query<T> Qualify<T>(this Query<T> query, SqlFragment predicate) =>
        query.Qualify(DeclaredSql.Predicate(predicate));

    /// <summary>Uses typed SQL parts in the QUALIFY predicate.</summary>
    public static Query<T> Qualify<T>(this Query<T> query, SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        query.Qualify(Sql.Fragment(profile, text, children));

    /// <summary>Uses typed field bindings in the QUALIFY predicate.</summary>
    public static Query<T> Qualify<T>(this Query<T> query, SqlProfile profile, string text, IField firstBinding, params IField[] remainingBindings) =>
        query.Qualify(Sql.Fragment(profile, text, DeclaredSql.FieldParts(firstBinding, remainingBindings)));

    /// <summary>Appends the condition in QUALIFY using SQL AND.</summary>
    public static Query<T> AndQualify<T>(this Query<T> query, Condition predicate) =>
        Add(query, SelectFilterClause.Qualify, ConditionOperator.And, [predicate], append: true);

    /// <summary>Uses a typed SQL Boolean in QUALIFY.</summary>
    public static Query<T> AndQualify<T>(this Query<T> query, Field<bool> predicate) =>
        query.AndQualify(Sql.Condition(predicate));

    /// <summary>Uses a typed SQL Boolean in QUALIFY.</summary>
    public static Query<T> AndQualify<T>(this Query<T> query, Field<bool?> predicate) =>
        query.AndQualify(Sql.Condition(predicate));

    /// <summary>Uses a declared predicate in QUALIFY.</summary>
    public static Query<T> AndQualify<T>(this Query<T> query, SqlFragment predicate) =>
        query.AndQualify(DeclaredSql.Predicate(predicate));

    /// <summary>Uses typed SQL parts in the QUALIFY predicate.</summary>
    public static Query<T> AndQualify<T>(this Query<T> query, SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        query.AndQualify(Sql.Fragment(profile, text, children));

    /// <summary>Uses typed field bindings in the QUALIFY predicate.</summary>
    public static Query<T> AndQualify<T>(this Query<T> query, SqlProfile profile, string text, IField firstBinding, params IField[] remainingBindings) =>
        query.AndQualify(Sql.Fragment(profile, text, DeclaredSql.FieldParts(firstBinding, remainingBindings)));

    /// <summary>Appends a three-valued negation in QUALIFY.</summary>
    public static Query<T> AndQualifyNot<T>(this Query<T> query, Condition predicate) =>
        query.AndQualify(predicate.Not());

    /// <summary>Appends a three-valued negation in QUALIFY.</summary>
    public static Query<T> AndQualifyNot<T>(this Query<T> query, Field<bool> predicate) =>
        query.AndQualify(Sql.Condition(predicate).Not());

    /// <summary>Appends a three-valued negation in QUALIFY.</summary>
    public static Query<T> AndQualifyNot<T>(this Query<T> query, Field<bool?> predicate) =>
        query.AndQualify(Sql.Condition(predicate).Not());

    /// <summary>Uses SQL EXISTS in QUALIFY.</summary>
    public static Query<T> AndQualifyExists<T>(this Query<T> query, TableLike relation) =>
        query.AndQualify(MutationPredicates.Exists(relation));

    /// <summary>Uses SQL NOT EXISTS in QUALIFY.</summary>
    public static Query<T> AndQualifyNotExists<T>(this Query<T> query, TableLike relation) =>
        query.AndQualify(MutationPredicates.Exists(relation).Not());

    /// <summary>Appends the condition in QUALIFY using SQL OR.</summary>
    public static Query<T> OrQualify<T>(this Query<T> query, Condition predicate) =>
        Add(query, SelectFilterClause.Qualify, ConditionOperator.Or, [predicate], append: true);

    /// <summary>Uses a typed SQL Boolean in QUALIFY.</summary>
    public static Query<T> OrQualify<T>(this Query<T> query, Field<bool> predicate) =>
        query.OrQualify(Sql.Condition(predicate));

    /// <summary>Uses a typed SQL Boolean in QUALIFY.</summary>
    public static Query<T> OrQualify<T>(this Query<T> query, Field<bool?> predicate) =>
        query.OrQualify(Sql.Condition(predicate));

    /// <summary>Uses a declared predicate in QUALIFY.</summary>
    public static Query<T> OrQualify<T>(this Query<T> query, SqlFragment predicate) =>
        query.OrQualify(DeclaredSql.Predicate(predicate));

    /// <summary>Uses typed SQL parts in the QUALIFY predicate.</summary>
    public static Query<T> OrQualify<T>(this Query<T> query, SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        query.OrQualify(Sql.Fragment(profile, text, children));

    /// <summary>Uses typed field bindings in the QUALIFY predicate.</summary>
    public static Query<T> OrQualify<T>(this Query<T> query, SqlProfile profile, string text, IField firstBinding, params IField[] remainingBindings) =>
        query.OrQualify(Sql.Fragment(profile, text, DeclaredSql.FieldParts(firstBinding, remainingBindings)));

    /// <summary>Appends a three-valued negation in QUALIFY.</summary>
    public static Query<T> OrQualifyNot<T>(this Query<T> query, Condition predicate) =>
        query.OrQualify(predicate.Not());

    /// <summary>Appends a three-valued negation in QUALIFY.</summary>
    public static Query<T> OrQualifyNot<T>(this Query<T> query, Field<bool> predicate) =>
        query.OrQualify(Sql.Condition(predicate).Not());

    /// <summary>Appends a three-valued negation in QUALIFY.</summary>
    public static Query<T> OrQualifyNot<T>(this Query<T> query, Field<bool?> predicate) =>
        query.OrQualify(Sql.Condition(predicate).Not());

    /// <summary>Uses SQL EXISTS in QUALIFY.</summary>
    public static Query<T> OrQualifyExists<T>(this Query<T> query, TableLike relation) =>
        query.OrQualify(MutationPredicates.Exists(relation));

    /// <summary>Uses SQL NOT EXISTS in QUALIFY.</summary>
    public static Query<T> OrQualifyNotExists<T>(this Query<T> query, TableLike relation) =>
        query.OrQualify(MutationPredicates.Exists(relation).Not());

    /// <summary>Appends the supplied predicate group within QUALIFY.</summary>
    public static Query<T> AddQualify<T>(this Query<T> query, Condition predicate) =>
        Add(query, SelectFilterClause.Qualify, ConditionOperator.And, [predicate], append: true);

    /// <summary>Appends the supplied predicate group within QUALIFY.</summary>
    public static Query<T> AddQualify<T>(this Query<T> query, ConditionOperator kind, Condition predicate) =>
        Add(query, SelectFilterClause.Qualify, kind, [predicate], append: true);

    /// <summary>Appends the supplied predicate group within QUALIFY.</summary>
    public static Query<T> AddQualify<T>(this Query<T> query, params Condition[] predicates) =>
        Add(query, SelectFilterClause.Qualify, ConditionOperator.And, predicates, append: true);

    /// <summary>Appends the supplied predicate group within QUALIFY.</summary>
    public static Query<T> AddQualify<T>(this Query<T> query, ConditionOperator kind, params Condition[] predicates) =>
        Add(query, SelectFilterClause.Qualify, kind, predicates, append: true);

    /// <summary>Appends the supplied predicate group within QUALIFY.</summary>
    public static Query<T> AddQualify<T>(this Query<T> query, IEnumerable<Condition> predicates) =>
        Add(query, SelectFilterClause.Qualify, ConditionOperator.And, predicates, append: true);

    /// <summary>Appends the supplied predicate group within QUALIFY.</summary>
    public static Query<T> AddQualify<T>(this Query<T> query, ConditionOperator kind, IEnumerable<Condition> predicates) =>
        Add(query, SelectFilterClause.Qualify, kind, predicates, append: true);

}
