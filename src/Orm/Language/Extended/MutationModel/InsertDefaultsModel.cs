namespace Korda.Orm;

/// <summary>The physical input rows and the independent DEFAULT VALUES selection of an INSERT.</summary>
public sealed class InsertSourceOptions
{
    private readonly InsertBuilder source;
    private readonly bool useDefault;
    internal InsertSourceOptions(InsertBuilder source, bool useDefault) => (this.source, this.useDefault) = (source, useDefault);

    /// <summary>Gets whether DEFAULT VALUES currently supplies the inserted record.</summary>
    public bool GetDefaultValues() => useDefault;

    /// <summary>Chooses DEFAULT VALUES. Existing explicit values remain available when the flag is disabled again.</summary>
    public InsertSourceOptions WithDefaultValues(bool value) =>
        value == useDefault ? this : new(value ? source.WithSelect(null) : source, value);

    /// <summary>Materializes just the active input source and its frozen captures.</summary>
    public InsertBuilder AsInsert() => useDefault ? source.WithDefaultValues(true) : source;
}

public static partial class MutationModel
{
    /// <summary>Opens the input model with an independently editable default-source selection.</summary>
    public static InsertSourceOptions SourceOptions(this InsertBuilder command) =>
        new(command.GetDefaultValues() ? command.WithDefaultValues(false) : command, command.GetDefaultValues());
}
