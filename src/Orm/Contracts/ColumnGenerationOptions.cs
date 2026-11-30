namespace Korda.Orm;

/// <summary>Where the declared computation supplies a column value.</summary>
public enum SqlGenerationLocation
{
    /// <summary>The SQL database evaluates its generated-column expression.</summary>
    Server,
    /// <summary>The builder supplies the expression as part of the applicable statement.</summary>
    Client
}

/// <summary>Statements for which a closed column generator can supply a value.</summary>
[Flags]
public enum SqlGeneratorStatement
{
    /// <summary>No supported statement.</summary>
    None = 0,
    /// <summary>SELECT.</summary>
    Select = 1,
    /// <summary>INSERT.</summary>
    Insert = 2,
    /// <summary>UPDATE.</summary>
    Update = 4,
    /// <summary>All supported SQL statement kinds.</summary>
    All = Select | Insert | Update
}
