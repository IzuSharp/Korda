namespace Korda.Orm;

/// <summary>The original SELECT or returning mutation that supplies a CTE's rows.</summary>
public sealed class CteQueryBody<T>
{
    /// <summary>The query before the CTE's output columns were renamed.</summary>
    public Query<T>? Select { get; }
    /// <summary>The returning command when the CTE is defined by a mutation.</summary>
    public ReturningMutation<T>? Returning { get; }

    internal CteQueryBody(Cte<T> definition)
    {
        switch (definition.Node.Body)
        {
            case QueryNode query:
                Select = new(definition.BodyProjection, query, definition.Captured);
                break;
            case DmlNode command:
                Returning = new(command, definition.Captured, definition.BodyProjection);
                break;
            default:
                throw new KordaOrmException("KORM-MODEL-001", "Cte.Body", "Unknown common table expression body.");
        }
    }
}

/// <summary>Reads the structural declaration of a common table expression.</summary>
public static class CteModel
{
    /// <summary>Gets the table name and the column aliases explicitly supplied at declaration.</summary>
    public static DerivedColumnList GetDerivedColumnList(this Cte cte) =>
        new(Sql.Name(cte.Node.Name), cte.Node.HasDeclaredColumnNames ? cte.Node.Columns.Columns.Select(c => c.Alias) : []);

    /// <summary>Gets the planner materialization directive.</summary>
    public static CteMaterialization GetMaterialized(this Cte cte) => cte.Node.Materialization;

    /// <summary>Gets the original result-producing statement with its original field names and frozen inputs.</summary>
    public static CteQueryBody<T> GetQuery<T>(this Cte<T> cte) => new(cte);
}
