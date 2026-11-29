namespace Korda.Orm;

public static partial class JoinOperations
{
    /// <summary>Joins a relation using join.</summary>
    public static JoinOnStep<Query<T>> Join<T>(this Query<T> query, TableLike right) =>
        Step(query, right, JoinKind.Inner);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<Query<T>> Join<T>(this Query<T> query, SqlName right) =>
        query.Join(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<Query<T>> Join<T>(this Query<T> query, SqlFragment right, string alias, ResultShape shape) =>
        query.Join(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<Query<T>> Join<T>(this Query<T> query, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        query.Join(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static Query<T> Join<T>(this Query<T> query, JoinPath path) =>
        Step(query, path.Endpoint, JoinKind.Inner, path.Keys).OnKey();

    /// <summary>Joins a relation using innerJoin.</summary>
    public static JoinOnStep<Query<T>> InnerJoin<T>(this Query<T> query, TableLike right) =>
        Step(query, right, JoinKind.Inner);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<Query<T>> InnerJoin<T>(this Query<T> query, SqlName right) =>
        query.InnerJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<Query<T>> InnerJoin<T>(this Query<T> query, SqlFragment right, string alias, ResultShape shape) =>
        query.InnerJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<Query<T>> InnerJoin<T>(this Query<T> query, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        query.InnerJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static Query<T> InnerJoin<T>(this Query<T> query, JoinPath path) =>
        Step(query, path.Endpoint, JoinKind.Inner, path.Keys).OnKey();

    /// <summary>Joins a relation using fullJoin.</summary>
    public static JoinOnStep<Query<T>> FullJoin<T>(this Query<T> query, TableLike right) =>
        Step(query, right, JoinKind.Full);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<Query<T>> FullJoin<T>(this Query<T> query, SqlName right) =>
        query.FullJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<Query<T>> FullJoin<T>(this Query<T> query, SqlFragment right, string alias, ResultShape shape) =>
        query.FullJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<Query<T>> FullJoin<T>(this Query<T> query, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        query.FullJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static Query<T> FullJoin<T>(this Query<T> query, JoinPath path) =>
        Step(query, path.Endpoint, JoinKind.Full, path.Keys).OnKey();

    /// <summary>Joins a relation using fullOuterJoin.</summary>
    public static JoinOnStep<Query<T>> FullOuterJoin<T>(this Query<T> query, TableLike right) =>
        Step(query, right, JoinKind.Full);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<Query<T>> FullOuterJoin<T>(this Query<T> query, SqlName right) =>
        query.FullOuterJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<Query<T>> FullOuterJoin<T>(this Query<T> query, SqlFragment right, string alias, ResultShape shape) =>
        query.FullOuterJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<Query<T>> FullOuterJoin<T>(this Query<T> query, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        query.FullOuterJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static Query<T> FullOuterJoin<T>(this Query<T> query, JoinPath path) =>
        Step(query, path.Endpoint, JoinKind.Full, path.Keys).OnKey();

    /// <summary>Joins a relation using leftJoin.</summary>
    public static JoinOnStep<Query<T>> LeftJoin<T>(this Query<T> query, TableLike right) =>
        Step(query, right, JoinKind.Left);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<Query<T>> LeftJoin<T>(this Query<T> query, SqlName right) =>
        query.LeftJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<Query<T>> LeftJoin<T>(this Query<T> query, SqlFragment right, string alias, ResultShape shape) =>
        query.LeftJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<Query<T>> LeftJoin<T>(this Query<T> query, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        query.LeftJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static Query<T> LeftJoin<T>(this Query<T> query, JoinPath path) =>
        Step(query, path.Endpoint, JoinKind.Left, path.Keys).OnKey();

    /// <summary>Joins a relation using leftOuterJoin.</summary>
    public static JoinOnStep<Query<T>> LeftOuterJoin<T>(this Query<T> query, TableLike right) =>
        Step(query, right, JoinKind.Left);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<Query<T>> LeftOuterJoin<T>(this Query<T> query, SqlName right) =>
        query.LeftOuterJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<Query<T>> LeftOuterJoin<T>(this Query<T> query, SqlFragment right, string alias, ResultShape shape) =>
        query.LeftOuterJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<Query<T>> LeftOuterJoin<T>(this Query<T> query, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        query.LeftOuterJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static Query<T> LeftOuterJoin<T>(this Query<T> query, JoinPath path) =>
        Step(query, path.Endpoint, JoinKind.Left, path.Keys).OnKey();

    /// <summary>Joins a relation using rightJoin.</summary>
    public static JoinOnStep<Query<T>> RightJoin<T>(this Query<T> query, TableLike right) =>
        Step(query, right, JoinKind.Right);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<Query<T>> RightJoin<T>(this Query<T> query, SqlName right) =>
        query.RightJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<Query<T>> RightJoin<T>(this Query<T> query, SqlFragment right, string alias, ResultShape shape) =>
        query.RightJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<Query<T>> RightJoin<T>(this Query<T> query, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        query.RightJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static Query<T> RightJoin<T>(this Query<T> query, JoinPath path) =>
        Step(query, path.Endpoint, JoinKind.Right, path.Keys).OnKey();

    /// <summary>Joins a relation using rightOuterJoin.</summary>
    public static JoinOnStep<Query<T>> RightOuterJoin<T>(this Query<T> query, TableLike right) =>
        Step(query, right, JoinKind.Right);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<Query<T>> RightOuterJoin<T>(this Query<T> query, SqlName right) =>
        query.RightOuterJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<Query<T>> RightOuterJoin<T>(this Query<T> query, SqlFragment right, string alias, ResultShape shape) =>
        query.RightOuterJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<Query<T>> RightOuterJoin<T>(this Query<T> query, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        query.RightOuterJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static Query<T> RightOuterJoin<T>(this Query<T> query, JoinPath path) =>
        Step(query, path.Endpoint, JoinKind.Right, path.Keys).OnKey();

    /// <summary>Joins a relation using leftSemiJoin.</summary>
    public static JoinOnStep<Query<T>> LeftSemiJoin<T>(this Query<T> query, TableLike right) =>
        Step(query, right, JoinKind.LeftSemi);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<Query<T>> LeftSemiJoin<T>(this Query<T> query, SqlName right) =>
        query.LeftSemiJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<Query<T>> LeftSemiJoin<T>(this Query<T> query, SqlFragment right, string alias, ResultShape shape) =>
        query.LeftSemiJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<Query<T>> LeftSemiJoin<T>(this Query<T> query, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        query.LeftSemiJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static Query<T> LeftSemiJoin<T>(this Query<T> query, JoinPath path) =>
        Step(query, path.Endpoint, JoinKind.LeftSemi, path.Keys).OnKey();

    /// <summary>Joins a relation using leftAntiJoin.</summary>
    public static JoinOnStep<Query<T>> LeftAntiJoin<T>(this Query<T> query, TableLike right) =>
        Step(query, right, JoinKind.LeftAnti);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<Query<T>> LeftAntiJoin<T>(this Query<T> query, SqlName right) =>
        query.LeftAntiJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<Query<T>> LeftAntiJoin<T>(this Query<T> query, SqlFragment right, string alias, ResultShape shape) =>
        query.LeftAntiJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<Query<T>> LeftAntiJoin<T>(this Query<T> query, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        query.LeftAntiJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static Query<T> LeftAntiJoin<T>(this Query<T> query, JoinPath path) =>
        Step(query, path.Endpoint, JoinKind.LeftAnti, path.Keys).OnKey();

    /// <summary>Joins a relation using straightJoin.</summary>
    public static JoinOnStep<Query<T>> StraightJoin<T>(this Query<T> query, TableLike right) =>
        Step(query, right, JoinKind.Straight);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<Query<T>> StraightJoin<T>(this Query<T> query, SqlName right) =>
        query.StraightJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<Query<T>> StraightJoin<T>(this Query<T> query, SqlFragment right, string alias, ResultShape shape) =>
        query.StraightJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<Query<T>> StraightJoin<T>(this Query<T> query, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        query.StraightJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static Query<T> StraightJoin<T>(this Query<T> query, JoinPath path) =>
        Step(query, path.Endpoint, JoinKind.Straight, path.Keys).OnKey();

    /// <summary>Resolves a structured physical table name.</summary>
    public static Query<T> NaturalJoin<T>(this Query<T> query, SqlName right) =>
        query.NaturalJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static Query<T> NaturalJoin<T>(this Query<T> query, SqlFragment right, string alias, ResultShape shape) =>
        query.NaturalJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static Query<T> NaturalJoin<T>(this Query<T> query, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        query.NaturalJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Joins a relation using naturalLeftOuterJoin.</summary>
    public static Query<T> NaturalLeftOuterJoin<T>(this Query<T> query, TableLike right) =>
        Step(query, right, JoinKind.NaturalLeft).Unqualified();

    /// <summary>Resolves a structured physical table name.</summary>
    public static Query<T> NaturalLeftOuterJoin<T>(this Query<T> query, SqlName right) =>
        query.NaturalLeftOuterJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static Query<T> NaturalLeftOuterJoin<T>(this Query<T> query, SqlFragment right, string alias, ResultShape shape) =>
        query.NaturalLeftOuterJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static Query<T> NaturalLeftOuterJoin<T>(this Query<T> query, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        query.NaturalLeftOuterJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Joins a relation using naturalRightOuterJoin.</summary>
    public static Query<T> NaturalRightOuterJoin<T>(this Query<T> query, TableLike right) =>
        Step(query, right, JoinKind.NaturalRight).Unqualified();

    /// <summary>Resolves a structured physical table name.</summary>
    public static Query<T> NaturalRightOuterJoin<T>(this Query<T> query, SqlName right) =>
        query.NaturalRightOuterJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static Query<T> NaturalRightOuterJoin<T>(this Query<T> query, SqlFragment right, string alias, ResultShape shape) =>
        query.NaturalRightOuterJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static Query<T> NaturalRightOuterJoin<T>(this Query<T> query, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        query.NaturalRightOuterJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Joins a relation using naturalFullOuterJoin.</summary>
    public static Query<T> NaturalFullOuterJoin<T>(this Query<T> query, TableLike right) =>
        Step(query, right, JoinKind.NaturalFull).Unqualified();

    /// <summary>Resolves a structured physical table name.</summary>
    public static Query<T> NaturalFullOuterJoin<T>(this Query<T> query, SqlName right) =>
        query.NaturalFullOuterJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static Query<T> NaturalFullOuterJoin<T>(this Query<T> query, SqlFragment right, string alias, ResultShape shape) =>
        query.NaturalFullOuterJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static Query<T> NaturalFullOuterJoin<T>(this Query<T> query, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        query.NaturalFullOuterJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves a structured physical table name.</summary>
    public static Query<T> CrossJoin<T>(this Query<T> query, SqlName right) =>
        query.CrossJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static Query<T> CrossJoin<T>(this Query<T> query, SqlFragment right, string alias, ResultShape shape) =>
        query.CrossJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static Query<T> CrossJoin<T>(this Query<T> query, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        query.CrossJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Joins a relation using outerApply.</summary>
    public static Query<T> OuterApply<T>(this Query<T> query, TableLike right) =>
        Step(query, right, JoinKind.LateralLeft).On(Sql.True());

    /// <summary>Resolves a structured physical table name.</summary>
    public static Query<T> OuterApply<T>(this Query<T> query, SqlName right) =>
        query.OuterApply(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static Query<T> OuterApply<T>(this Query<T> query, SqlFragment right, string alias, ResultShape shape) =>
        query.OuterApply(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static Query<T> OuterApply<T>(this Query<T> query, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        query.OuterApply(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Joins a relation using crossApply.</summary>
    public static Query<T> CrossApply<T>(this Query<T> query, TableLike right) =>
        Step(query, right, JoinKind.LateralInner).On(Sql.True());

    /// <summary>Resolves a structured physical table name.</summary>
    public static Query<T> CrossApply<T>(this Query<T> query, SqlName right) =>
        query.CrossApply(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static Query<T> CrossApply<T>(this Query<T> query, SqlFragment right, string alias, ResultShape shape) =>
        query.CrossApply(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static Query<T> CrossApply<T>(this Query<T> query, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        query.CrossApply(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Opens a staged join with the specified kind.</summary>
    public static JoinOnStep<Query<T>> Join<T>(this Query<T> query, TableLike right, JoinKind kind) =>
        Step(query, right, kind);

    /// <summary>Extends the final qualified join predicate.</summary>
    public static Query<T> And<T>(this Query<T> query, Condition predicate) =>
        Append(query, predicate, false);

    /// <summary>Uses the SQL truth value of a field.</summary>
    public static Query<T> And<T>(this Query<T> query, Field<bool> predicate) =>
        query.And(Sql.Condition(predicate));

    /// <summary>Uses the SQL truth value of a field.</summary>
    public static Query<T> And<T>(this Query<T> query, Field<bool?> predicate) =>
        query.And(Sql.Condition(predicate));

    /// <summary>Uses a declared SQL predicate fragment.</summary>
    public static Query<T> And<T>(this Query<T> query, SqlFragment predicate) =>
        query.And(predicate.AsCondition());

    /// <summary>Uses a declared SQL predicate template.</summary>
    public static Query<T> And<T>(this Query<T> query, SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        query.And(Sql.Fragment(profile, text, children));

    /// <summary>Tests existence of rows in the supplied relation.</summary>
    public static Query<T> AndExists<T>(this Query<T> query, TableLike source) =>
        query.And(MutationPredicates.Exists(source));

    /// <summary>Tests existence of rows in the supplied query.</summary>
    public static Query<T> AndExists<T, TRow>(this Query<T> query, Query<TRow> source) =>
        query.And(Sql.Exists(source));

    /// <summary>Extends the final qualified join predicate.</summary>
    public static Query<T> AndNot<T>(this Query<T> query, Condition predicate) =>
        Append(query, predicate.Not(), false);

    /// <summary>Uses the SQL truth value of a field.</summary>
    public static Query<T> AndNot<T>(this Query<T> query, Field<bool> predicate) =>
        query.AndNot(Sql.Condition(predicate));

    /// <summary>Uses the SQL truth value of a field.</summary>
    public static Query<T> AndNot<T>(this Query<T> query, Field<bool?> predicate) =>
        query.AndNot(Sql.Condition(predicate));

    /// <summary>Tests existence of rows in the supplied relation.</summary>
    public static Query<T> AndNotExists<T>(this Query<T> query, TableLike source) =>
        query.And(MutationPredicates.Exists(source).Not());

    /// <summary>Tests existence of rows in the supplied query.</summary>
    public static Query<T> AndNotExists<T, TRow>(this Query<T> query, Query<TRow> source) =>
        query.And(Sql.NotExists(source));

    /// <summary>Extends the final qualified join predicate.</summary>
    public static Query<T> Or<T>(this Query<T> query, Condition predicate) =>
        Append(query, predicate, true);

    /// <summary>Uses the SQL truth value of a field.</summary>
    public static Query<T> Or<T>(this Query<T> query, Field<bool> predicate) =>
        query.Or(Sql.Condition(predicate));

    /// <summary>Uses the SQL truth value of a field.</summary>
    public static Query<T> Or<T>(this Query<T> query, Field<bool?> predicate) =>
        query.Or(Sql.Condition(predicate));

    /// <summary>Uses a declared SQL predicate fragment.</summary>
    public static Query<T> Or<T>(this Query<T> query, SqlFragment predicate) =>
        query.Or(predicate.AsCondition());

    /// <summary>Uses a declared SQL predicate template.</summary>
    public static Query<T> Or<T>(this Query<T> query, SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        query.Or(Sql.Fragment(profile, text, children));

    /// <summary>Tests existence of rows in the supplied relation.</summary>
    public static Query<T> OrExists<T>(this Query<T> query, TableLike source) =>
        query.Or(MutationPredicates.Exists(source));

    /// <summary>Tests existence of rows in the supplied query.</summary>
    public static Query<T> OrExists<T, TRow>(this Query<T> query, Query<TRow> source) =>
        query.Or(Sql.Exists(source));

    /// <summary>Extends the final qualified join predicate.</summary>
    public static Query<T> OrNot<T>(this Query<T> query, Condition predicate) =>
        Append(query, predicate.Not(), true);

    /// <summary>Uses the SQL truth value of a field.</summary>
    public static Query<T> OrNot<T>(this Query<T> query, Field<bool> predicate) =>
        query.OrNot(Sql.Condition(predicate));

    /// <summary>Uses the SQL truth value of a field.</summary>
    public static Query<T> OrNot<T>(this Query<T> query, Field<bool?> predicate) =>
        query.OrNot(Sql.Condition(predicate));

    /// <summary>Tests existence of rows in the supplied relation.</summary>
    public static Query<T> OrNotExists<T>(this Query<T> query, TableLike source) =>
        query.Or(MutationPredicates.Exists(source).Not());

    /// <summary>Tests existence of rows in the supplied query.</summary>
    public static Query<T> OrNotExists<T, TRow>(this Query<T> query, Query<TRow> source) =>
        query.Or(Sql.NotExists(source));
}
