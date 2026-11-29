namespace Korda.Orm;

/// <summary>Typed inputs available when building a generated SQL expression.</summary>
public sealed class SqlGeneratorContext<T>
{
    /// <summary>The time supplied by the statement builder.</summary>
    public DateTimeOffset RenderTime { get; }
    /// <summary>The SQL statement requesting this expression.</summary>
    public SqlGeneratorStatement Statement { get; }
    /// <summary>The current table if known by the builder.</summary>
    public TableLike? Table { get; }
    /// <summary>The current typed field if known by the builder.</summary>
    public Field<T>? Field { get; }
    /// <summary>The selected dialect profile when available.</summary>
    public SqlProfile? Profile { get; }

    /// <summary>Freezes the structural inputs supplied by the calling builder.</summary>
    public SqlGeneratorContext(DateTimeOffset renderTime, SqlGeneratorStatement statement, TableLike? table = null,
        Field<T>? field = null, SqlProfile? profile = null) =>
        (RenderTime, Statement, Table, Field, Profile) = (renderTime, statement, table, field, profile);
}

/// <summary>A typed builder for a column expression with explicitly declared statement support.</summary>
public sealed class SqlColumnGenerator<T>
{
    private readonly Func<SqlGeneratorContext<T>, Field<T>> build;
    internal SqlGeneratorStatement Statements { get; }

    /// <summary>Declares the supported statements and the function evaluated when building the expression.</summary>
    public SqlColumnGenerator(Func<SqlGeneratorContext<T>, Field<T>> generator, SqlGeneratorStatement statements = SqlGeneratorStatement.All)
    {
        ArgumentNullException.ThrowIfNull(generator);
        if ((statements & ~SqlGeneratorStatement.All) != 0) throw new ArgumentOutOfRangeException(nameof(statements));
        build = generator;
        Statements = statements;
    }

    /// <summary>Whether the generator supports the specified single statement kind.</summary>
    public bool Supports(SqlGeneratorStatement statement) =>
        statement is SqlGeneratorStatement.Select or SqlGeneratorStatement.Insert or SqlGeneratorStatement.Update && (Statements & statement) != 0;

    /// <summary>Builds the typed expression once for this invocation.</summary>
    public Field<T> Generate(SqlGeneratorContext<T> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Statement != SqlGeneratorStatement.None && !Supports(context.Statement))
            throw new KordaOrmException("KORM-QUERY-002", "Column.Generator", "The generator does not support this statement.");
        return build(context) ?? throw new KordaOrmException("KORM-TYPE-003", "Column.Generator", "The generator must return a typed field.");
    }
}

/// <summary>Reads or replaces generated-column settings and schema visibility metadata.</summary>
public static class ColumnGeneration
{
    /// <summary>Sets a builder-only generator and freezes its expression before constructing the SQL statement.</summary>
    public static SqlColumnDefinition WithGeneratedAlwaysAs<T>(this SqlColumnDefinition column, SqlColumnGenerator<T> generator, SqlGeneratorContext<T> context)
    {
        ArgumentNullException.ThrowIfNull(generator);
        var frozen = column.WithGeneratedAlwaysAs(generator.Generate(context));
        return new(frozen.Column with { GeneratorStatements = generator.Statements }, frozen.Captured, generator);
    }

    /// <summary>Returns the original typed generator, or a generator for the structural field supplied to the declaration.</summary>
    public static SqlColumnGenerator<T>? GetGeneratedAlwaysAsGenerator<T>(this SqlColumnDefinition column, SqlType<T> type)
    {
        if (type.Descriptor != column.DataType) throw SqlSemanticBuilder.TypeMismatch("Column.Generator");
        if (column.GetGeneratedAlwaysAs() is not { } expression) return null;
        return column.Generator as SqlColumnGenerator<T> ?? new(_ => expression.AsField(type), column.Column.GeneratorStatements);
    }

    /// <summary>Sets or clears the explicit generation location.</summary>
    public static SqlColumnDefinition WithGenerationLocation(this SqlColumnDefinition column, SqlGenerationLocation? location)
    {
        if (location.HasValue && !Enum.IsDefined(location.Value)) throw new ArgumentOutOfRangeException(nameof(location));
        return column.Derive(column.Column with { GenerationLocation = location });
    }

    /// <summary>Gets the explicitly selected generation location.</summary>
    public static SqlGenerationLocation? GetGenerationLocation(this SqlColumnDefinition column) => column.Column.GenerationLocation;

    /// <summary>Whether this declared column is generated on the client.</summary>
    public static bool ComputedOnClient(this SqlColumnDefinition column) => Client(column.Column, null);

    /// <summary>Whether the resolved profile computes this column on the client.</summary>
    public static bool ComputedOnClient(this SqlColumnDefinition column, SqlProfile profile) => Client(column.Column, profile);

    /// <summary>Whether the resolved profile evaluates this generated column in the database.</summary>
    public static bool ComputedOnServer(this SqlColumnDefinition column, SqlProfile profile) => column.Computed() && !Client(column.Column, profile);

    /// <summary>Whether the client supplies this stored value on INSERT or UPDATE.</summary>
    public static bool ComputedOnClientStored(this SqlColumnDefinition column) => Stored(column.Column, null, SqlGeneratorStatement.Insert | SqlGeneratorStatement.Update);

    /// <summary>Whether the profile enables client-stored input for this generator.</summary>
    public static bool ComputedOnClientStored(this SqlColumnDefinition column, SqlProfile profile) => Stored(column.Column, profile, SqlGeneratorStatement.Insert | SqlGeneratorStatement.Update);

    /// <summary>Whether this generator supplies a stored expression for the selected statement.</summary>
    public static bool ComputedOnClientStoredOn(this SqlColumnDefinition column, SqlGeneratorStatement statement) =>
        Single(statement) && Stored(column.Column, null, statement);

    /// <summary>Whether the profile enables the stored generator for the selected statement.</summary>
    public static bool ComputedOnClientStoredOn(this SqlColumnDefinition column, SqlGeneratorStatement statement, SqlProfile profile) =>
        Single(statement) && Stored(column.Column, profile, statement);

    /// <summary>Whether SELECT constructs this virtual column on the client.</summary>
    public static bool ComputedOnClientVirtual(this SqlColumnDefinition column) => Virtual(column.Column, null);

    /// <summary>Whether the profile permits a client-computed virtual field.</summary>
    public static bool ComputedOnClientVirtual(this SqlColumnDefinition column, SqlProfile profile) => Virtual(column.Column, profile);

    /// <summary>Sets the field's declared hidden metadata.</summary>
    public static SqlColumnDefinition Hidden(this SqlColumnDefinition column, bool value) => column.Derive(column.Column with { Hidden = value });

    /// <summary>Reads the declared visibility flag.</summary>
    public static bool Hidden(this SqlColumnDefinition column) => column.Column.Hidden;

    /// <summary>Sets the field's declared redaction flag.</summary>
    public static SqlColumnDefinition Redacted(this SqlColumnDefinition column, bool value) => column.Derive(column.Column with { Redacted = value });

    /// <summary>Reads the field's redaction flag.</summary>
    public static bool Redacted(this SqlColumnDefinition column) => column.Column.Redacted;

    /// <summary>Sets the declared read-only flag.</summary>
    public static SqlColumnDefinition ReadOnly(this SqlColumnDefinition column, bool value) => column.Derive(column.Column with { ReadOnly = value });

    /// <summary>Reads the field's declared read-only flag.</summary>
    public static bool ReadOnly(this SqlColumnDefinition column) => column.Column.ReadOnly;

    /// <summary>Gets the effective read-only state after accounting for client-stored generated inputs.</summary>
    public static bool ReadOnlyInternal(this SqlColumnDefinition column) => column.ReadOnly() && !column.ComputedOnClientStored();

    /// <summary>Gets the effective read-only state for the selected profile.</summary>
    public static bool ReadOnlyInternal(this SqlColumnDefinition column, SqlProfile profile) => column.ReadOnly() && !column.ComputedOnClientStored(profile);

    private static bool Single(SqlGeneratorStatement statement) =>
        statement is SqlGeneratorStatement.Select or SqlGeneratorStatement.Insert or SqlGeneratorStatement.Update;

    internal static bool Client(DdlColumn column, SqlProfile? profile) =>
        column.GeneratedExpression != null && (Setting(profile, "emulateComputedColumns") == true || column.GenerationLocation == SqlGenerationLocation.Client);

    internal static bool Virtual(DdlColumn column, SqlProfile? profile) => Client(column, profile) &&
        Setting(profile, "emulateComputedColumns") != true && column.Generation == DdlGeneration.Virtual &&
        (column.GeneratorStatements & SqlGeneratorStatement.Select) != 0 && Setting(profile, "computedOnClientVirtual") != false;

    private static bool Stored(DdlColumn column, SqlProfile? profile, SqlGeneratorStatement statement) => Client(column, profile) &&
        (Setting(profile, "emulateComputedColumns") == true || column.Generation != DdlGeneration.Virtual) &&
        (column.GeneratorStatements & statement) != 0 && Setting(profile, "computedOnClientStored") != false;

    private static bool? Setting(SqlProfile? profile, string name)
    {
        if (profile is null || !profile.Settings.TryGetValue(name, out var value)) return null;
        if (bool.TryParse(value, out var flag)) return flag;
        throw new KordaOrmException("KORM-DIALECT-004", name, "A column-generation setting requires a Boolean value.") { Profile = profile };
    }
}
