namespace Korda.Orm;

public static partial class JoinOperations
{
    /// <summary>Joins a relation using join.</summary>
    public static JoinOnStep<JoinedTable> Join(this TableLike left, TableLike right) =>
        Step(left, right, JoinKind.Inner);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<JoinedTable> Join(this TableLike left, SqlName right) =>
        left.Join(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<JoinedTable> Join(this TableLike left, SqlFragment right, string alias, ResultShape shape) =>
        left.Join(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<JoinedTable> Join(this TableLike left, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        left.Join(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static JoinedTable Join(this TableLike left, JoinPath path) =>
        Step(left, path.Endpoint, JoinKind.Inner, path.Keys).OnKey();

    /// <summary>Joins a relation using innerJoin.</summary>
    public static JoinOnStep<JoinedTable> InnerJoin(this TableLike left, TableLike right) =>
        Step(left, right, JoinKind.Inner);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<JoinedTable> InnerJoin(this TableLike left, SqlName right) =>
        left.InnerJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<JoinedTable> InnerJoin(this TableLike left, SqlFragment right, string alias, ResultShape shape) =>
        left.InnerJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<JoinedTable> InnerJoin(this TableLike left, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        left.InnerJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static JoinedTable InnerJoin(this TableLike left, JoinPath path) =>
        Step(left, path.Endpoint, JoinKind.Inner, path.Keys).OnKey();

    /// <summary>Joins a relation using fullJoin.</summary>
    public static JoinOnStep<JoinedTable> FullJoin(this TableLike left, TableLike right) =>
        Step(left, right, JoinKind.Full);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<JoinedTable> FullJoin(this TableLike left, SqlName right) =>
        left.FullJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<JoinedTable> FullJoin(this TableLike left, SqlFragment right, string alias, ResultShape shape) =>
        left.FullJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<JoinedTable> FullJoin(this TableLike left, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        left.FullJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static JoinedTable FullJoin(this TableLike left, JoinPath path) =>
        Step(left, path.Endpoint, JoinKind.Full, path.Keys).OnKey();

    /// <summary>Joins a relation using fullOuterJoin.</summary>
    public static JoinOnStep<JoinedTable> FullOuterJoin(this TableLike left, TableLike right) =>
        Step(left, right, JoinKind.Full);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<JoinedTable> FullOuterJoin(this TableLike left, SqlName right) =>
        left.FullOuterJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<JoinedTable> FullOuterJoin(this TableLike left, SqlFragment right, string alias, ResultShape shape) =>
        left.FullOuterJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<JoinedTable> FullOuterJoin(this TableLike left, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        left.FullOuterJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static JoinedTable FullOuterJoin(this TableLike left, JoinPath path) =>
        Step(left, path.Endpoint, JoinKind.Full, path.Keys).OnKey();

    /// <summary>Joins a relation using leftJoin.</summary>
    public static JoinOnStep<JoinedTable> LeftJoin(this TableLike left, TableLike right) =>
        Step(left, right, JoinKind.Left);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<JoinedTable> LeftJoin(this TableLike left, SqlName right) =>
        left.LeftJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<JoinedTable> LeftJoin(this TableLike left, SqlFragment right, string alias, ResultShape shape) =>
        left.LeftJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<JoinedTable> LeftJoin(this TableLike left, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        left.LeftJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static JoinedTable LeftJoin(this TableLike left, JoinPath path) =>
        Step(left, path.Endpoint, JoinKind.Left, path.Keys).OnKey();

    /// <summary>Joins a relation using leftOuterJoin.</summary>
    public static JoinOnStep<JoinedTable> LeftOuterJoin(this TableLike left, TableLike right) =>
        Step(left, right, JoinKind.Left);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<JoinedTable> LeftOuterJoin(this TableLike left, SqlName right) =>
        left.LeftOuterJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<JoinedTable> LeftOuterJoin(this TableLike left, SqlFragment right, string alias, ResultShape shape) =>
        left.LeftOuterJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<JoinedTable> LeftOuterJoin(this TableLike left, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        left.LeftOuterJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static JoinedTable LeftOuterJoin(this TableLike left, JoinPath path) =>
        Step(left, path.Endpoint, JoinKind.Left, path.Keys).OnKey();

    /// <summary>Joins a relation using rightJoin.</summary>
    public static JoinOnStep<JoinedTable> RightJoin(this TableLike left, TableLike right) =>
        Step(left, right, JoinKind.Right);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<JoinedTable> RightJoin(this TableLike left, SqlName right) =>
        left.RightJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<JoinedTable> RightJoin(this TableLike left, SqlFragment right, string alias, ResultShape shape) =>
        left.RightJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<JoinedTable> RightJoin(this TableLike left, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        left.RightJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static JoinedTable RightJoin(this TableLike left, JoinPath path) =>
        Step(left, path.Endpoint, JoinKind.Right, path.Keys).OnKey();

    /// <summary>Joins a relation using rightOuterJoin.</summary>
    public static JoinOnStep<JoinedTable> RightOuterJoin(this TableLike left, TableLike right) =>
        Step(left, right, JoinKind.Right);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<JoinedTable> RightOuterJoin(this TableLike left, SqlName right) =>
        left.RightOuterJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<JoinedTable> RightOuterJoin(this TableLike left, SqlFragment right, string alias, ResultShape shape) =>
        left.RightOuterJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<JoinedTable> RightOuterJoin(this TableLike left, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        left.RightOuterJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static JoinedTable RightOuterJoin(this TableLike left, JoinPath path) =>
        Step(left, path.Endpoint, JoinKind.Right, path.Keys).OnKey();

    /// <summary>Joins a relation using leftSemiJoin.</summary>
    public static JoinOnStep<JoinedTable> LeftSemiJoin(this TableLike left, TableLike right) =>
        Step(left, right, JoinKind.LeftSemi);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<JoinedTable> LeftSemiJoin(this TableLike left, SqlName right) =>
        left.LeftSemiJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<JoinedTable> LeftSemiJoin(this TableLike left, SqlFragment right, string alias, ResultShape shape) =>
        left.LeftSemiJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<JoinedTable> LeftSemiJoin(this TableLike left, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        left.LeftSemiJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static JoinedTable LeftSemiJoin(this TableLike left, JoinPath path) =>
        Step(left, path.Endpoint, JoinKind.LeftSemi, path.Keys).OnKey();

    /// <summary>Joins a relation using leftAntiJoin.</summary>
    public static JoinOnStep<JoinedTable> LeftAntiJoin(this TableLike left, TableLike right) =>
        Step(left, right, JoinKind.LeftAnti);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<JoinedTable> LeftAntiJoin(this TableLike left, SqlName right) =>
        left.LeftAntiJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<JoinedTable> LeftAntiJoin(this TableLike left, SqlFragment right, string alias, ResultShape shape) =>
        left.LeftAntiJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<JoinedTable> LeftAntiJoin(this TableLike left, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        left.LeftAntiJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static JoinedTable LeftAntiJoin(this TableLike left, JoinPath path) =>
        Step(left, path.Endpoint, JoinKind.LeftAnti, path.Keys).OnKey();

    /// <summary>Joins a relation using straightJoin.</summary>
    public static JoinOnStep<JoinedTable> StraightJoin(this TableLike left, TableLike right) =>
        Step(left, right, JoinKind.Straight);

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinOnStep<JoinedTable> StraightJoin(this TableLike left, SqlName right) =>
        left.StraightJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinOnStep<JoinedTable> StraightJoin(this TableLike left, SqlFragment right, string alias, ResultShape shape) =>
        left.StraightJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinOnStep<JoinedTable> StraightJoin(this TableLike left, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        left.StraightJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Resolves the declared relationship and joins its endpoint.</summary>
    public static JoinedTable StraightJoin(this TableLike left, JoinPath path) =>
        Step(left, path.Endpoint, JoinKind.Straight, path.Keys).OnKey();

    /// <summary>Joins a relation using naturalJoin.</summary>
    public static JoinedTable NaturalJoin(this TableLike left, TableLike right) =>
        Step(left, right, JoinKind.NaturalInner).Unqualified();

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinedTable NaturalJoin(this TableLike left, SqlName right) =>
        left.NaturalJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinedTable NaturalJoin(this TableLike left, SqlFragment right, string alias, ResultShape shape) =>
        left.NaturalJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinedTable NaturalJoin(this TableLike left, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        left.NaturalJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Joins a relation using naturalLeftOuterJoin.</summary>
    public static JoinedTable NaturalLeftOuterJoin(this TableLike left, TableLike right) =>
        Step(left, right, JoinKind.NaturalLeft).Unqualified();

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinedTable NaturalLeftOuterJoin(this TableLike left, SqlName right) =>
        left.NaturalLeftOuterJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinedTable NaturalLeftOuterJoin(this TableLike left, SqlFragment right, string alias, ResultShape shape) =>
        left.NaturalLeftOuterJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinedTable NaturalLeftOuterJoin(this TableLike left, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        left.NaturalLeftOuterJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Joins a relation using naturalRightOuterJoin.</summary>
    public static JoinedTable NaturalRightOuterJoin(this TableLike left, TableLike right) =>
        Step(left, right, JoinKind.NaturalRight).Unqualified();

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinedTable NaturalRightOuterJoin(this TableLike left, SqlName right) =>
        left.NaturalRightOuterJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinedTable NaturalRightOuterJoin(this TableLike left, SqlFragment right, string alias, ResultShape shape) =>
        left.NaturalRightOuterJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinedTable NaturalRightOuterJoin(this TableLike left, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        left.NaturalRightOuterJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Joins a relation using naturalFullOuterJoin.</summary>
    public static JoinedTable NaturalFullOuterJoin(this TableLike left, TableLike right) =>
        Step(left, right, JoinKind.NaturalFull).Unqualified();

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinedTable NaturalFullOuterJoin(this TableLike left, SqlName right) =>
        left.NaturalFullOuterJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinedTable NaturalFullOuterJoin(this TableLike left, SqlFragment right, string alias, ResultShape shape) =>
        left.NaturalFullOuterJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinedTable NaturalFullOuterJoin(this TableLike left, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        left.NaturalFullOuterJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Joins a relation using crossJoin.</summary>
    public static JoinedTable CrossJoin(this TableLike left, TableLike right) =>
        Step(left, right, JoinKind.Cross).Unqualified();

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinedTable CrossJoin(this TableLike left, SqlName right) =>
        left.CrossJoin(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinedTable CrossJoin(this TableLike left, SqlFragment right, string alias, ResultShape shape) =>
        left.CrossJoin(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinedTable CrossJoin(this TableLike left, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        left.CrossJoin(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Joins a relation using outerApply.</summary>
    public static JoinedTable OuterApply(this TableLike left, TableLike right) =>
        Step(left, right, JoinKind.LateralLeft).On(Sql.True());

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinedTable OuterApply(this TableLike left, SqlName right) =>
        left.OuterApply(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinedTable OuterApply(this TableLike left, SqlFragment right, string alias, ResultShape shape) =>
        left.OuterApply(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinedTable OuterApply(this TableLike left, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        left.OuterApply(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Joins a relation using crossApply.</summary>
    public static JoinedTable CrossApply(this TableLike left, TableLike right) =>
        Step(left, right, JoinKind.LateralInner).On(Sql.True());

    /// <summary>Resolves a structured physical table name.</summary>
    public static JoinedTable CrossApply(this TableLike left, SqlName right) =>
        left.CrossApply(Table.Define(right));

    /// <summary>Uses a declared relation fragment with a known alias and row shape.</summary>
    public static JoinedTable CrossApply(this TableLike left, SqlFragment right, string alias, ResultShape shape) =>
        left.CrossApply(right.AsTable(alias, shape));

    /// <summary>Uses a profile-specific relation template with typed child expressions.</summary>
    public static JoinedTable CrossApply(this TableLike left, SqlProfile profile, string text, string alias, ResultShape shape, params SqlTemplatePart[] children) =>
        left.CrossApply(Sql.Fragment(profile, text, children), alias, shape);

    /// <summary>Opens a staged join with the specified kind.</summary>
    public static JoinOnStep<JoinedTable> Join(this TableLike left, TableLike right, JoinKind kind) =>
        Step(left, right, kind);

    /// <summary>Extends the final qualified join predicate.</summary>
    public static JoinedTable And(this JoinedTable left, Condition predicate) =>
        Append(left, predicate, false);

    /// <summary>Uses the SQL truth value of a field.</summary>
    public static JoinedTable And(this JoinedTable left, Field<bool> predicate) =>
        left.And(Sql.Condition(predicate));

    /// <summary>Uses the SQL truth value of a field.</summary>
    public static JoinedTable And(this JoinedTable left, Field<bool?> predicate) =>
        left.And(Sql.Condition(predicate));

    /// <summary>Uses a declared SQL predicate fragment.</summary>
    public static JoinedTable And(this JoinedTable left, SqlFragment predicate) =>
        left.And(predicate.AsCondition());

    /// <summary>Uses a declared SQL predicate template.</summary>
    public static JoinedTable And(this JoinedTable left, SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        left.And(Sql.Fragment(profile, text, children));

    /// <summary>Tests existence of rows in the supplied relation.</summary>
    public static JoinedTable AndExists(this JoinedTable left, TableLike source) =>
        left.And(MutationPredicates.Exists(source));

    /// <summary>Tests existence of rows in the supplied query.</summary>
    public static JoinedTable AndExists<TRow>(this JoinedTable left, Query<TRow> source) =>
        left.And(Sql.Exists(source));

    /// <summary>Extends the final qualified join predicate.</summary>
    public static JoinedTable AndNot(this JoinedTable left, Condition predicate) =>
        Append(left, predicate.Not(), false);

    /// <summary>Uses the SQL truth value of a field.</summary>
    public static JoinedTable AndNot(this JoinedTable left, Field<bool> predicate) =>
        left.AndNot(Sql.Condition(predicate));

    /// <summary>Uses the SQL truth value of a field.</summary>
    public static JoinedTable AndNot(this JoinedTable left, Field<bool?> predicate) =>
        left.AndNot(Sql.Condition(predicate));

    /// <summary>Tests existence of rows in the supplied relation.</summary>
    public static JoinedTable AndNotExists(this JoinedTable left, TableLike source) =>
        left.And(MutationPredicates.Exists(source).Not());

    /// <summary>Tests existence of rows in the supplied query.</summary>
    public static JoinedTable AndNotExists<TRow>(this JoinedTable left, Query<TRow> source) =>
        left.And(Sql.NotExists(source));

    /// <summary>Extends the final qualified join predicate.</summary>
    public static JoinedTable Or(this JoinedTable left, Condition predicate) =>
        Append(left, predicate, true);

    /// <summary>Uses the SQL truth value of a field.</summary>
    public static JoinedTable Or(this JoinedTable left, Field<bool> predicate) =>
        left.Or(Sql.Condition(predicate));

    /// <summary>Uses the SQL truth value of a field.</summary>
    public static JoinedTable Or(this JoinedTable left, Field<bool?> predicate) =>
        left.Or(Sql.Condition(predicate));

    /// <summary>Uses a declared SQL predicate fragment.</summary>
    public static JoinedTable Or(this JoinedTable left, SqlFragment predicate) =>
        left.Or(predicate.AsCondition());

    /// <summary>Uses a declared SQL predicate template.</summary>
    public static JoinedTable Or(this JoinedTable left, SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        left.Or(Sql.Fragment(profile, text, children));

    /// <summary>Tests existence of rows in the supplied relation.</summary>
    public static JoinedTable OrExists(this JoinedTable left, TableLike source) =>
        left.Or(MutationPredicates.Exists(source));

    /// <summary>Tests existence of rows in the supplied query.</summary>
    public static JoinedTable OrExists<TRow>(this JoinedTable left, Query<TRow> source) =>
        left.Or(Sql.Exists(source));

    /// <summary>Extends the final qualified join predicate.</summary>
    public static JoinedTable OrNot(this JoinedTable left, Condition predicate) =>
        Append(left, predicate.Not(), true);

    /// <summary>Uses the SQL truth value of a field.</summary>
    public static JoinedTable OrNot(this JoinedTable left, Field<bool> predicate) =>
        left.OrNot(Sql.Condition(predicate));

    /// <summary>Uses the SQL truth value of a field.</summary>
    public static JoinedTable OrNot(this JoinedTable left, Field<bool?> predicate) =>
        left.OrNot(Sql.Condition(predicate));

    /// <summary>Tests existence of rows in the supplied relation.</summary>
    public static JoinedTable OrNotExists(this JoinedTable left, TableLike source) =>
        left.Or(MutationPredicates.Exists(source).Not());

    /// <summary>Tests existence of rows in the supplied query.</summary>
    public static JoinedTable OrNotExists<TRow>(this JoinedTable left, Query<TRow> source) =>
        left.Or(Sql.NotExists(source));
}
