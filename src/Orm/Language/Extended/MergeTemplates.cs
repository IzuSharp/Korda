namespace Korda.Orm;

public static partial class MergeOperations
{
    /// <summary>Uses a declared SQL fragment as the On predicate.</summary>
    public static MergeBuilder On(this MergeSource command, SqlFragment predicate) =>
        command.On(DeclaredPredicate(predicate));

    /// <summary>Parses a declared predicate and its typed expression holes using the supplied profile.</summary>
    public static MergeBuilder On(this MergeSource command, SqlProfile profile, string text,
        params SqlTemplatePart[] children) =>
        command.On(Sql.Fragment(profile, text, children));

    /// <summary>Uses typed SQL fields, including captured values, for the declared predicate bindings.</summary>
    public static MergeBuilder On(this MergeSource command, SqlProfile profile, string text,
        IField firstBinding, params IField[] remainingBindings) =>
        command.On(Sql.Fragment(profile, text, FieldParts(firstBinding, remainingBindings)));

    /// <summary>Uses a declared SQL fragment as the And predicate.</summary>
    public static MergeBuilder And(this MergeBuilder command, SqlFragment predicate) =>
        command.And(DeclaredPredicate(predicate));

    /// <summary>Parses a declared predicate and its typed expression holes using the supplied profile.</summary>
    public static MergeBuilder And(this MergeBuilder command, SqlProfile profile, string text,
        params SqlTemplatePart[] children) =>
        command.And(Sql.Fragment(profile, text, children));

    /// <summary>Uses typed SQL fields, including captured values, for the declared predicate bindings.</summary>
    public static MergeBuilder And(this MergeBuilder command, SqlProfile profile, string text,
        IField firstBinding, params IField[] remainingBindings) =>
        command.And(Sql.Fragment(profile, text, FieldParts(firstBinding, remainingBindings)));

    /// <summary>Uses a declared SQL fragment as the Or predicate.</summary>
    public static MergeBuilder Or(this MergeBuilder command, SqlFragment predicate) =>
        command.Or(DeclaredPredicate(predicate));

    /// <summary>Parses a declared predicate and its typed expression holes using the supplied profile.</summary>
    public static MergeBuilder Or(this MergeBuilder command, SqlProfile profile, string text,
        params SqlTemplatePart[] children) =>
        command.Or(Sql.Fragment(profile, text, children));

    /// <summary>Uses typed SQL fields, including captured values, for the declared predicate bindings.</summary>
    public static MergeBuilder Or(this MergeBuilder command, SqlProfile profile, string text,
        IField firstBinding, params IField[] remainingBindings) =>
        command.Or(Sql.Fragment(profile, text, FieldParts(firstBinding, remainingBindings)));

    /// <summary>Uses a declared SQL fragment as the WhenMatched predicate.</summary>
    public static MergeExistingRow WhenMatched(this MergeBuilder command, SqlFragment predicate) =>
        command.WhenMatched(DeclaredPredicate(predicate));

    /// <summary>Parses a declared predicate and its typed expression holes using the supplied profile.</summary>
    public static MergeExistingRow WhenMatched(this MergeBuilder command, SqlProfile profile, string text,
        params SqlTemplatePart[] children) =>
        command.WhenMatched(Sql.Fragment(profile, text, children));

    /// <summary>Uses typed SQL fields, including captured values, for the declared predicate bindings.</summary>
    public static MergeExistingRow WhenMatched(this MergeBuilder command, SqlProfile profile, string text,
        IField firstBinding, params IField[] remainingBindings) =>
        command.WhenMatched(Sql.Fragment(profile, text, FieldParts(firstBinding, remainingBindings)));

    /// <summary>Uses a declared SQL fragment as the WhenNotMatchedByTarget predicate.</summary>
    public static MergeNewRow WhenNotMatchedByTarget(this MergeBuilder command, SqlFragment predicate) =>
        command.WhenNotMatchedByTarget(DeclaredPredicate(predicate));

    /// <summary>Parses a declared predicate and its typed expression holes using the supplied profile.</summary>
    public static MergeNewRow WhenNotMatchedByTarget(this MergeBuilder command, SqlProfile profile, string text,
        params SqlTemplatePart[] children) =>
        command.WhenNotMatchedByTarget(Sql.Fragment(profile, text, children));

    /// <summary>Uses typed SQL fields, including captured values, for the declared predicate bindings.</summary>
    public static MergeNewRow WhenNotMatchedByTarget(this MergeBuilder command, SqlProfile profile, string text,
        IField firstBinding, params IField[] remainingBindings) =>
        command.WhenNotMatchedByTarget(Sql.Fragment(profile, text, FieldParts(firstBinding, remainingBindings)));

    /// <summary>Uses a declared SQL fragment as the WhenNotMatchedBySource predicate.</summary>
    public static MergeExistingRow WhenNotMatchedBySource(this MergeBuilder command, SqlFragment predicate) =>
        command.WhenNotMatchedBySource(DeclaredPredicate(predicate));

    /// <summary>Parses a declared predicate and its typed expression holes using the supplied profile.</summary>
    public static MergeExistingRow WhenNotMatchedBySource(this MergeBuilder command, SqlProfile profile, string text,
        params SqlTemplatePart[] children) =>
        command.WhenNotMatchedBySource(Sql.Fragment(profile, text, children));

    /// <summary>Uses typed SQL fields, including captured values, for the declared predicate bindings.</summary>
    public static MergeExistingRow WhenNotMatchedBySource(this MergeBuilder command, SqlProfile profile, string text,
        IField firstBinding, params IField[] remainingBindings) =>
        command.WhenNotMatchedBySource(Sql.Fragment(profile, text, FieldParts(firstBinding, remainingBindings)));

    private static Condition DeclaredPredicate(SqlFragment predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return predicate.AsCondition();
    }

    private static SqlTemplatePart[] FieldParts(IField first, IField[] remaining)
    {
        ArgumentNullException.ThrowIfNull(remaining);
        var parts = new SqlTemplatePart[remaining.Length + 1];
        parts[0] = SqlTemplatePart.From(first);
        for (int i = 0; i < remaining.Length; i++)
            parts[i + 1] = SqlTemplatePart.From(remaining[i]);
        return parts;
    }
}
