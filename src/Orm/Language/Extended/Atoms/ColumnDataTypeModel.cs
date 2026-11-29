namespace Korda.Orm;

/// <summary>Whether a declared identity always supplies a value or supplies the default.</summary>
public enum SqlIdentityMode
{
    /// <summary>Always generate the identity value.</summary>
    Always,
    /// <summary>Generate unless an explicit value is supplied.</summary>
    ByDefault
}

/// <summary>The storage policy of a generated SQL column.</summary>
public enum SqlGenerationOption
{
    /// <summary>Compute when writing the row.</summary>
    Stored,
    /// <summary>Compute when reading the row.</summary>
    Virtual
}

/// <summary>Inspects or derives the immutable type and generation policy of a column declaration.</summary>
public static class ColumnDataTypeModel
{
    /// <summary>Gets the declared column default or null if absent.</summary>
    public static SqlFieldOperand? GetDefaultValue(this SqlColumnDefinition column) =>
        column.Column.Default is { } value ? new(value, column.Captured, column.DataType) : null;

    /// <summary>Gets whether this column has an explicit default, including a typed SQL NULL.</summary>
    public static bool Defaulted(this SqlColumnDefinition column) => column.Column.Default is not null;

    /// <summary>Replaces the column default with a typed expression, removing any previous computation.</summary>
    public static SqlColumnDefinition WithDefaultValue<T>(this SqlColumnDefinition column, Field<T>? value)
    {
        if (value is null)
            return column.Defaulted() ? new(column.Column with { Default = null }, ParameterValues.Empty) : column;
        RequireExpression(column, value);
        return new(column.Column with { Default = value.Node, GeneratedExpression = null }, value.Captured);
    }

    /// <summary>Captures the typed default as a scalar slot according to its declared SQL type.</summary>
    public static SqlColumnDefinition WithDefaultValue<T>(this SqlColumnDefinition column, T value, SqlType<T> type) =>
        column.WithDefaultValue(Sql.Value(value, type));

    /// <summary>Gets the server's generated expression, when one is present.</summary>
    public static SqlFieldOperand? GetGeneratedAlwaysAs(this SqlColumnDefinition column) =>
        column.Column.GeneratedExpression is { } value ? new(value, column.Captured, column.DataType) : null;

    /// <summary>Returns whether the column declares a generated expression.</summary>
    public static bool Computed(this SqlColumnDefinition column) => column.Column.GeneratedExpression is not null;

    /// <summary>Returns whether a generated SQL expression is evaluated by the database.</summary>
    public static bool ComputedOnServer(this SqlColumnDefinition column) => column.Computed() && !column.ComputedOnClient();

    /// <summary>Replaces the generated SQL expression and removes any previous column default.</summary>
    public static SqlColumnDefinition WithGeneratedAlwaysAs<T>(this SqlColumnDefinition column, Field<T>? expression)
    {
        if (expression is null)
            return column.Computed() ? new(column.Column with { GeneratedExpression = null }, ParameterValues.Empty) : column;
        RequireExpression(column, expression);
        return new(column.Column with { GeneratedExpression = expression.Node, Default = null, ReadOnly = true, GeneratorStatements = SqlGeneratorStatement.All }, expression.Captured);
    }

    /// <summary>Captures a typed input for a generated expression.</summary>
    public static SqlColumnDefinition WithGeneratedAlwaysAs<T>(this SqlColumnDefinition column, T value, SqlType<T> type) =>
        column.WithGeneratedAlwaysAs(Sql.Value(value, type));

    private static void RequireExpression<T>(SqlColumnDefinition column, Field<T> value)
    {
        if (column.Column.Identity != DdlIdentity.Default || column.DataType != value.TypeDescriptor)
            throw new KordaOrmException("KORM-TYPE-003", "Column.Expression", "A default or generated expression requires a compatible non-identity column.");
    }

    /// <summary>Gets the explicitly declared generated-column storage policy.</summary>
    public static SqlGenerationOption? GetGenerationOption(this SqlColumnDefinition column) => column.Column.Generation switch
    {
        DdlGeneration.Stored => SqlGenerationOption.Stored,
        DdlGeneration.Virtual => SqlGenerationOption.Virtual,
        _ => null
    };

    /// <summary>Replaces the declared storage policy of the generated expression.</summary>
    public static SqlColumnDefinition WithGenerationOption(this SqlColumnDefinition column, SqlGenerationOption? option)
    {
        var generation = option switch
        {
            SqlGenerationOption.Stored => DdlGeneration.Stored, SqlGenerationOption.Virtual => DdlGeneration.Virtual,
            null => DdlGeneration.Default, _ => throw new ArgumentOutOfRangeException(nameof(option))
        };
        return column.Derive(column.Column with { Generation = generation });
    }

    /// <summary>Stores the generated column.</summary>
    public static SqlColumnDefinition Stored(this SqlColumnDefinition column) => column.WithGenerationOption(SqlGenerationOption.Stored);

    /// <summary>Computes the generated column when read.</summary>
    public static SqlColumnDefinition Virtual(this SqlColumnDefinition column) => column.WithGenerationOption(SqlGenerationOption.Virtual);

    /// <summary>Gets the identity generation mode, or null for a column without identity.</summary>
    public static SqlIdentityMode? GetIdentityMode(this SqlColumnDefinition column) => column.Column.Identity switch
    {
        DdlIdentity.Always => SqlIdentityMode.Always, DdlIdentity.ByDefault => SqlIdentityMode.ByDefault, _ => null
    };

    /// <summary>Gets whether this column declares an identity.</summary>
    public static bool Identity(this SqlColumnDefinition column) => column.GetIdentityMode().HasValue;

    /// <summary>Sets or clears an identity generated by default.</summary>
    public static SqlColumnDefinition Identity(this SqlColumnDefinition column, bool enabled) =>
        column.WithIdentityMode(enabled ? SqlIdentityMode.ByDefault : null);

    /// <summary>Replaces the declared identity and checks the non-null CLR and SQL type.</summary>
    public static SqlColumnDefinition WithIdentityMode(this SqlColumnDefinition column, SqlIdentityMode? mode)
    {
        if (mode.HasValue && (column.Defaulted() || column.Computed() || column.DataType.Nullability != SqlNullability.NonNull))
            throw new KordaOrmException("KORM-TYPE-003", "Column.Identity", "An identity needs a non-null column without a default or generated expression.");
        var identity = mode switch
        {
            SqlIdentityMode.Always => DdlIdentity.Always, SqlIdentityMode.ByDefault => DdlIdentity.ByDefault,
            null => DdlIdentity.Default, _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };
        return column.Derive(column.Column with { Identity = identity });
    }

    /// <summary>Declares an identity whose value may be supplied explicitly.</summary>
    public static SqlColumnDefinition AutoIncrement(this SqlColumnDefinition column) => column.WithIdentityMode(SqlIdentityMode.ByDefault);

    /// <summary>Reads the declared character set.</summary>
    public static SqlCharacterSet? GetCharacterSet(this SqlColumnDefinition column) =>
        column.Column.CharacterSet is { } name ? Sql.CharacterSet(name) : null;

    /// <summary>Sets or removes the explicit character set of a text column.</summary>
    public static SqlColumnDefinition WithCharacterSet(this SqlColumnDefinition column, SqlCharacterSet? characterSet)
    {
        RequireText(column);
        if (characterSet is not null) DdlOperations.One(characterSet.Name);
        return column.Derive(column.Column with { CharacterSet = characterSet?.Name });
    }

    /// <summary>Reads this column's explicit database collation.</summary>
    public static Collation? GetCollation(this SqlColumnDefinition column) =>
        column.Column.Collation is { } name ? Sql.Collation(name) : null;

    /// <summary>Sets or removes the explicit collation of a text column.</summary>
    public static SqlColumnDefinition WithCollation(this SqlColumnDefinition column, Collation? collation)
    {
        RequireText(column);
        return column.Derive(column.Column with { Collation = collation?.Name });
    }

    private static void RequireText(SqlColumnDefinition column)
    {
        if (column.DataType.Id.Value != "text") throw SqlSemanticBuilder.UnsupportedType("Column.CharacterType");
    }
}
