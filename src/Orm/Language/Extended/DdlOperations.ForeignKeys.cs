using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A pending foreign key with a statically typed source row.</summary>
public sealed class SqlForeignKey<TRow>
{
    internal SqlConstraint Definition { get; }
    internal SqlForeignKey(SqlConstraint definition) => Definition = definition;
}

// The closed rows mirror jOOQ 3.21.10 ConstraintForeignKeyReferencesStep1..22. The native compiler
// sees closed CLR carriers while both frontends retain the portable descriptors and SQL relation identities.
public static partial class Sql
{
    /// <summary>Declares a variable-degree foreign key using an ordered collection of fields.</summary>
    public static SqlConstraint ForeignKey(IEnumerable<IField> fields) => Sql.Constraint().ForeignKey(fields);

    /// <summary>Declares a typed foreign key of degree 1.</summary>
    public static SqlForeignKey<Row<T1>> ForeignKey<T1>(
        Field<T1> column1) =>
        DdlOperations.TypedForeignKey<Row<T1>>(null, [column1]);

    /// <summary>Declares a typed foreign key of degree 2.</summary>
    public static SqlForeignKey<Row<T1, T2>> ForeignKey<T1, T2>(
        Field<T1> column1, Field<T2> column2) =>
        DdlOperations.TypedForeignKey<Row<T1, T2>>(null, [column1, column2]);

    /// <summary>Declares a typed foreign key of degree 3.</summary>
    public static SqlForeignKey<Row<T1, T2, T3>> ForeignKey<T1, T2, T3>(
        Field<T1> column1, Field<T2> column2, Field<T3> column3) =>
        DdlOperations.TypedForeignKey<Row<T1, T2, T3>>(null, [column1, column2, column3]);

    /// <summary>Declares a typed foreign key of degree 4.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4>> ForeignKey<T1, T2, T3, T4>(
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4) =>
        DdlOperations.TypedForeignKey<Row<T1, T2, T3, T4>>(null, [column1, column2, column3, column4]);

    /// <summary>Declares a typed foreign key of degree 5.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5>> ForeignKey<T1, T2, T3, T4, T5>(
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5) =>
        DdlOperations.TypedForeignKey<Row<T1, T2, T3, T4, T5>>(null, [column1, column2, column3, column4, column5]);

    /// <summary>Declares a typed foreign key of degree 6.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6>> ForeignKey<T1, T2, T3, T4, T5, T6>(
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6) =>
        DdlOperations.TypedForeignKey<Row<T1, T2, T3, T4, T5, T6>>(null, [column1, column2, column3, column4, column5, column6]);

    /// <summary>Declares a typed foreign key of degree 7.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7>> ForeignKey<T1, T2, T3, T4, T5, T6, T7>(
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7) =>
        DdlOperations.TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7>>(null, [column1, column2, column3, column4, column5, column6, column7]);

    /// <summary>Declares a typed foreign key of degree 8.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8>(
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8) =>
        DdlOperations.TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8>>(null, [column1, column2, column3, column4, column5, column6, column7, column8]);

    /// <summary>Declares a typed foreign key of degree 9.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9>(
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9) =>
        DdlOperations.TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>>(null, [column1, column2, column3, column4, column5, column6, column7, column8, column9]);

    /// <summary>Declares a typed foreign key of degree 10.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10) =>
        DdlOperations.TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>>(null, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10]);

    /// <summary>Declares a typed foreign key of degree 11.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11) =>
        DdlOperations.TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>>(null, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11]);

    /// <summary>Declares a typed foreign key of degree 12.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12) =>
        DdlOperations.TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>>(null, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12]);

    /// <summary>Declares a typed foreign key of degree 13.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13) =>
        DdlOperations.TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>>(null, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13]);

    /// <summary>Declares a typed foreign key of degree 14.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14) =>
        DdlOperations.TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>>(null, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14]);

    /// <summary>Declares a typed foreign key of degree 15.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15) =>
        DdlOperations.TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>>(null, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15]);

    /// <summary>Declares a typed foreign key of degree 16.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15, Field<T16> column16) =>
        DdlOperations.TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>>(null, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15, column16]);

    /// <summary>Declares a typed foreign key of degree 17.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15, Field<T16> column16, Field<T17> column17) =>
        DdlOperations.TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>>(null, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15, column16, column17]);

    /// <summary>Declares a typed foreign key of degree 18.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15, Field<T16> column16, Field<T17> column17, Field<T18> column18) =>
        DdlOperations.TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>>(null, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15, column16, column17, column18]);

    /// <summary>Declares a typed foreign key of degree 19.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15, Field<T16> column16, Field<T17> column17, Field<T18> column18,
        Field<T19> column19) =>
        DdlOperations.TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>>(null, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15, column16, column17, column18, column19]);

    /// <summary>Declares a typed foreign key of degree 20.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15, Field<T16> column16, Field<T17> column17, Field<T18> column18,
        Field<T19> column19, Field<T20> column20) =>
        DdlOperations.TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>>(null, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15, column16, column17, column18, column19, column20]);

    /// <summary>Declares a typed foreign key of degree 21.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15, Field<T16> column16, Field<T17> column17, Field<T18> column18,
        Field<T19> column19, Field<T20> column20, Field<T21> column21) =>
        DdlOperations.TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>>(null, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15, column16, column17, column18, column19, column20, column21]);

    /// <summary>Declares a typed foreign key of degree 22.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15, Field<T16> column16, Field<T17> column17, Field<T18> column18,
        Field<T19> column19, Field<T20> column20, Field<T21> column21, Field<T22> column22) =>
        DdlOperations.TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>>(null, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15, column16, column17, column18, column19, column20, column21, column22]);
}

public static partial class DdlOperations
{
    internal static SqlForeignKey<TRow> TypedForeignKey<TRow>(SqlName? name, IField[] fields)
    {
        var columns = fields.Select(ColumnNodeOf).ToImmutableArray();
        return new(new(SqlSemanticBuilder.ForeignKeyColumns(name, columns), ParameterValues.Empty));
    }

    private static SqlConstraint TypedReferences(SqlConstraint key, Table table, IField[] fields)
    {
        if (fields.Length == 0) return key.References(table);
        var referenced = fields.Select(ColumnNodeOf).ToImmutableArray();
        return new(SqlSemanticBuilder.ForeignKeyTarget(key.Node, table.Node, referenced), key.Captured);
    }

    /// <summary>References the target table's primary key without asserting its column names.</summary>
    public static SqlConstraint References(this SqlConstraint key, SqlName table)
    {
        ArgumentNullException.ThrowIfNull(table);
        Require(key.Node.Kind == DdlConstraintKind.ForeignKey && key.Node.ReferencedTable is null,
            "Only an unfinished foreign key may supply its target.");
        return new(key.Node with { ReferencedTable = table }, key.Captured);
    }

    /// <summary>References the target table's primary key with an existing table declaration.</summary>
    public static SqlConstraint References(this SqlConstraint key, Table table)
    {
        var primary = table.Node.Keys.SingleOrDefault(k => k.IsPrimary);
        Require(primary is null || primary.Columns.Length == key.Node.Columns.Length, "The target primary key has a different degree.");
        var reference = key.References(TableName(table));
        return new(reference.Node with { DeclaredPrimaryKey = DeclaredPrimaryColumns(table) }, reference.Captured);
    }

    internal static ImmutableArray<SqlName> DeclaredPrimaryColumns(Table? table) =>
        table?.Node.Keys.SingleOrDefault(k => k.IsPrimary && !k.IsPartial) is { } primary
            ? [.. primary.Columns.Select(column => new SqlName([column]))] : [];

    /// <summary>References the target table's declared primary key.</summary>
    public static SqlConstraint References<TRow>(this SqlForeignKey<TRow> key, Table table) => key.Definition.References(table);

    /// <summary>References a target identified by name and explicit ordered columns.</summary>
    public static SqlConstraint References<TRow>(this SqlForeignKey<TRow> key, SqlName table, params SqlName[] columns) =>
        columns.Length == 0 ? key.Definition.References(table) : key.Definition.References(table, columns);

    /// <summary>Declares a variable-degree foreign key using exact column descriptors.</summary>
    public static SqlConstraint ForeignKey(this SqlConstraintName name, IEnumerable<IField> fields)
    {
        var columns = fields.Select(ColumnNodeOf).ToImmutableArray();
        return new(SqlSemanticBuilder.ForeignKeyColumns(name.Name, columns), ParameterValues.Empty);
    }

    /// <summary>References variable-degree target columns with exact SQL identity and order.</summary>
    public static SqlConstraint References(this SqlConstraint key, Table table, IEnumerable<IField> columns) =>
        TypedReferences(key, table, columns.ToArray());

    /// <summary>Supplies the ordered 1-column typed reference target.</summary>
    public static SqlConstraint References<T1>(
        this SqlForeignKey<Row<T1>> key, Table table,
        Field<T1> column1) =>
        TypedReferences(key.Definition, table, [column1]);

    /// <summary>Supplies the ordered 2-column typed reference target.</summary>
    public static SqlConstraint References<T1, T2>(
        this SqlForeignKey<Row<T1, T2>> key, Table table,
        Field<T1> column1, Field<T2> column2) =>
        TypedReferences(key.Definition, table, [column1, column2]);

    /// <summary>Supplies the ordered 3-column typed reference target.</summary>
    public static SqlConstraint References<T1, T2, T3>(
        this SqlForeignKey<Row<T1, T2, T3>> key, Table table,
        Field<T1> column1, Field<T2> column2, Field<T3> column3) =>
        TypedReferences(key.Definition, table, [column1, column2, column3]);

    /// <summary>Supplies the ordered 4-column typed reference target.</summary>
    public static SqlConstraint References<T1, T2, T3, T4>(
        this SqlForeignKey<Row<T1, T2, T3, T4>> key, Table table,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4) =>
        TypedReferences(key.Definition, table, [column1, column2, column3, column4]);

    /// <summary>Supplies the ordered 5-column typed reference target.</summary>
    public static SqlConstraint References<T1, T2, T3, T4, T5>(
        this SqlForeignKey<Row<T1, T2, T3, T4, T5>> key, Table table,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5) =>
        TypedReferences(key.Definition, table, [column1, column2, column3, column4, column5]);

    /// <summary>Supplies the ordered 6-column typed reference target.</summary>
    public static SqlConstraint References<T1, T2, T3, T4, T5, T6>(
        this SqlForeignKey<Row<T1, T2, T3, T4, T5, T6>> key, Table table,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6) =>
        TypedReferences(key.Definition, table, [column1, column2, column3, column4, column5, column6]);

    /// <summary>Supplies the ordered 7-column typed reference target.</summary>
    public static SqlConstraint References<T1, T2, T3, T4, T5, T6, T7>(
        this SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7>> key, Table table,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7) =>
        TypedReferences(key.Definition, table, [column1, column2, column3, column4, column5, column6, column7]);

    /// <summary>Supplies the ordered 8-column typed reference target.</summary>
    public static SqlConstraint References<T1, T2, T3, T4, T5, T6, T7, T8>(
        this SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8>> key, Table table,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8) =>
        TypedReferences(key.Definition, table, [column1, column2, column3, column4, column5, column6, column7, column8]);

    /// <summary>Supplies the ordered 9-column typed reference target.</summary>
    public static SqlConstraint References<T1, T2, T3, T4, T5, T6, T7, T8, T9>(
        this SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> key, Table table,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9) =>
        TypedReferences(key.Definition, table, [column1, column2, column3, column4, column5, column6, column7, column8, column9]);

    /// <summary>Supplies the ordered 10-column typed reference target.</summary>
    public static SqlConstraint References<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(
        this SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> key, Table table,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10) =>
        TypedReferences(key.Definition, table, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10]);

    /// <summary>Supplies the ordered 11-column typed reference target.</summary>
    public static SqlConstraint References<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(
        this SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> key, Table table,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11) =>
        TypedReferences(key.Definition, table, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11]);

    /// <summary>Supplies the ordered 12-column typed reference target.</summary>
    public static SqlConstraint References<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(
        this SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> key, Table table,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12) =>
        TypedReferences(key.Definition, table, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12]);

    /// <summary>Supplies the ordered 13-column typed reference target.</summary>
    public static SqlConstraint References<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(
        this SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> key, Table table,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13) =>
        TypedReferences(key.Definition, table, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13]);

    /// <summary>Supplies the ordered 14-column typed reference target.</summary>
    public static SqlConstraint References<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(
        this SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> key, Table table,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14) =>
        TypedReferences(key.Definition, table, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14]);

    /// <summary>Supplies the ordered 15-column typed reference target.</summary>
    public static SqlConstraint References<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(
        this SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> key, Table table,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15) =>
        TypedReferences(key.Definition, table, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15]);

    /// <summary>Supplies the ordered 16-column typed reference target.</summary>
    public static SqlConstraint References<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(
        this SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> key, Table table,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15, Field<T16> column16) =>
        TypedReferences(key.Definition, table, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15, column16]);

    /// <summary>Supplies the ordered 17-column typed reference target.</summary>
    public static SqlConstraint References<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(
        this SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> key, Table table,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15, Field<T16> column16, Field<T17> column17) =>
        TypedReferences(key.Definition, table, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15, column16, column17]);

    /// <summary>Supplies the ordered 18-column typed reference target.</summary>
    public static SqlConstraint References<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(
        this SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> key, Table table,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15, Field<T16> column16, Field<T17> column17, Field<T18> column18) =>
        TypedReferences(key.Definition, table, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15, column16, column17, column18]);

    /// <summary>Supplies the ordered 19-column typed reference target.</summary>
    public static SqlConstraint References<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(
        this SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> key, Table table,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15, Field<T16> column16, Field<T17> column17, Field<T18> column18,
        Field<T19> column19) =>
        TypedReferences(key.Definition, table, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15, column16, column17, column18, column19]);

    /// <summary>Supplies the ordered 20-column typed reference target.</summary>
    public static SqlConstraint References<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(
        this SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> key, Table table,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15, Field<T16> column16, Field<T17> column17, Field<T18> column18,
        Field<T19> column19, Field<T20> column20) =>
        TypedReferences(key.Definition, table, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15, column16, column17, column18, column19, column20]);

    /// <summary>Supplies the ordered 21-column typed reference target.</summary>
    public static SqlConstraint References<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(
        this SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> key, Table table,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15, Field<T16> column16, Field<T17> column17, Field<T18> column18,
        Field<T19> column19, Field<T20> column20, Field<T21> column21) =>
        TypedReferences(key.Definition, table, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15, column16, column17, column18, column19, column20, column21]);

    /// <summary>Supplies the ordered 22-column typed reference target.</summary>
    public static SqlConstraint References<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(
        this SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> key, Table table,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15, Field<T16> column16, Field<T17> column17, Field<T18> column18,
        Field<T19> column19, Field<T20> column20, Field<T21> column21, Field<T22> column22) =>
        TypedReferences(key.Definition, table, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15, column16, column17, column18, column19, column20, column21, column22]);

    /// <summary>Declares a named typed foreign key of degree 1.</summary>
    public static SqlForeignKey<Row<T1>> ForeignKey<T1>(
        this SqlConstraintName name,
        Field<T1> column1) =>
        TypedForeignKey<Row<T1>>(name.Name, [column1]);

    /// <summary>Declares a named typed foreign key of degree 2.</summary>
    public static SqlForeignKey<Row<T1, T2>> ForeignKey<T1, T2>(
        this SqlConstraintName name,
        Field<T1> column1, Field<T2> column2) =>
        TypedForeignKey<Row<T1, T2>>(name.Name, [column1, column2]);

    /// <summary>Declares a named typed foreign key of degree 3.</summary>
    public static SqlForeignKey<Row<T1, T2, T3>> ForeignKey<T1, T2, T3>(
        this SqlConstraintName name,
        Field<T1> column1, Field<T2> column2, Field<T3> column3) =>
        TypedForeignKey<Row<T1, T2, T3>>(name.Name, [column1, column2, column3]);

    /// <summary>Declares a named typed foreign key of degree 4.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4>> ForeignKey<T1, T2, T3, T4>(
        this SqlConstraintName name,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4) =>
        TypedForeignKey<Row<T1, T2, T3, T4>>(name.Name, [column1, column2, column3, column4]);

    /// <summary>Declares a named typed foreign key of degree 5.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5>> ForeignKey<T1, T2, T3, T4, T5>(
        this SqlConstraintName name,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5) =>
        TypedForeignKey<Row<T1, T2, T3, T4, T5>>(name.Name, [column1, column2, column3, column4, column5]);

    /// <summary>Declares a named typed foreign key of degree 6.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6>> ForeignKey<T1, T2, T3, T4, T5, T6>(
        this SqlConstraintName name,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6) =>
        TypedForeignKey<Row<T1, T2, T3, T4, T5, T6>>(name.Name, [column1, column2, column3, column4, column5, column6]);

    /// <summary>Declares a named typed foreign key of degree 7.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7>> ForeignKey<T1, T2, T3, T4, T5, T6, T7>(
        this SqlConstraintName name,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7) =>
        TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7>>(name.Name, [column1, column2, column3, column4, column5, column6, column7]);

    /// <summary>Declares a named typed foreign key of degree 8.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8>(
        this SqlConstraintName name,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8) =>
        TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8>>(name.Name, [column1, column2, column3, column4, column5, column6, column7, column8]);

    /// <summary>Declares a named typed foreign key of degree 9.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9>(
        this SqlConstraintName name,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9) =>
        TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>>(name.Name, [column1, column2, column3, column4, column5, column6, column7, column8, column9]);

    /// <summary>Declares a named typed foreign key of degree 10.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(
        this SqlConstraintName name,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10) =>
        TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>>(name.Name, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10]);

    /// <summary>Declares a named typed foreign key of degree 11.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(
        this SqlConstraintName name,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11) =>
        TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>>(name.Name, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11]);

    /// <summary>Declares a named typed foreign key of degree 12.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(
        this SqlConstraintName name,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12) =>
        TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>>(name.Name, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12]);

    /// <summary>Declares a named typed foreign key of degree 13.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(
        this SqlConstraintName name,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13) =>
        TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>>(name.Name, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13]);

    /// <summary>Declares a named typed foreign key of degree 14.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(
        this SqlConstraintName name,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14) =>
        TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>>(name.Name, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14]);

    /// <summary>Declares a named typed foreign key of degree 15.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(
        this SqlConstraintName name,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15) =>
        TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>>(name.Name, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15]);

    /// <summary>Declares a named typed foreign key of degree 16.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(
        this SqlConstraintName name,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15, Field<T16> column16) =>
        TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>>(name.Name, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15, column16]);

    /// <summary>Declares a named typed foreign key of degree 17.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(
        this SqlConstraintName name,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15, Field<T16> column16, Field<T17> column17) =>
        TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>>(name.Name, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15, column16, column17]);

    /// <summary>Declares a named typed foreign key of degree 18.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(
        this SqlConstraintName name,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15, Field<T16> column16, Field<T17> column17, Field<T18> column18) =>
        TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>>(name.Name, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15, column16, column17, column18]);

    /// <summary>Declares a named typed foreign key of degree 19.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(
        this SqlConstraintName name,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15, Field<T16> column16, Field<T17> column17, Field<T18> column18,
        Field<T19> column19) =>
        TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>>(name.Name, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15, column16, column17, column18, column19]);

    /// <summary>Declares a named typed foreign key of degree 20.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(
        this SqlConstraintName name,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15, Field<T16> column16, Field<T17> column17, Field<T18> column18,
        Field<T19> column19, Field<T20> column20) =>
        TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>>(name.Name, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15, column16, column17, column18, column19, column20]);

    /// <summary>Declares a named typed foreign key of degree 21.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(
        this SqlConstraintName name,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15, Field<T16> column16, Field<T17> column17, Field<T18> column18,
        Field<T19> column19, Field<T20> column20, Field<T21> column21) =>
        TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>>(name.Name, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15, column16, column17, column18, column19, column20, column21]);

    /// <summary>Declares a named typed foreign key of degree 22.</summary>
    public static SqlForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> ForeignKey<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(
        this SqlConstraintName name,
        Field<T1> column1, Field<T2> column2, Field<T3> column3, Field<T4> column4, Field<T5> column5,
        Field<T6> column6, Field<T7> column7, Field<T8> column8, Field<T9> column9, Field<T10> column10,
        Field<T11> column11, Field<T12> column12, Field<T13> column13, Field<T14> column14,
        Field<T15> column15, Field<T16> column16, Field<T17> column17, Field<T18> column18,
        Field<T19> column19, Field<T20> column20, Field<T21> column21, Field<T22> column22) =>
        TypedForeignKey<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>>(name.Name, [column1, column2, column3, column4, column5, column6, column7, column8, column9, column10, column11, column12, column13, column14, column15, column16, column17, column18, column19, column20, column21, column22]);
}

internal static partial class SqlSemanticBuilder
{
    internal static DdlConstraint ForeignKeyColumns(SqlName? name, ImmutableArray<ColumnNode> columns)
    {
        if (columns.IsDefaultOrEmpty || columns.Any(c => c.Relation != columns[0].Relation))
            throw DdlOperations.Invalid("A foreign key requires ordered columns from one relation.");
        var key = DdlOperations.Key(DdlConstraintKind.ForeignKey, columns.Select(c => c.Name).ToArray());
        return key.Node with { Name = name, SourceRelation = columns[0].Relation, SourceFields = [.. columns], ColumnTypes = columns.Select(c => c.Type).ToImmutableArray() };
    }

    internal static DdlConstraint ForeignKeyTarget(DdlConstraint key, TableNode table, ImmutableArray<ColumnNode> referenced)
    {
        if (table.Alias is not null || key.Kind != DdlConstraintKind.ForeignKey || key.ReferencedTable is not null ||
            referenced.IsDefaultOrEmpty || key.Columns.Length != referenced.Length)
            throw DdlOperations.Invalid("Incorrect foreign key target or reference degree.");
        for (int i = 0; i < referenced.Length; i++)
        {
            var column = referenced[i];
            if (column.Relation != table.Relation)
                throw new KordaOrmException("KORM-SCOPE-001", "References", "A reference column belongs to a different target.");
            if (!key.ColumnTypes.IsEmpty && (key.ColumnTypes[i].Id != column.Type.Id || key.ColumnTypes[i].Facets != column.Type.Facets))
                throw DdlOperations.Invalid("Referenced SQL identities and facets must match the foreign key.");
        }
        var names = referenced.Select(c => c.Name).ToImmutableArray();
        if (names.Select(n => n.Segments[0]).Distinct(StringComparer.Ordinal).Count() != names.Length)
            throw DdlOperations.Invalid("Referenced columns must be distinct.");
        return key with { ReferencedTable = table.Name, ReferencedColumns = names, ReferencedRelation = table.Relation,
            TargetFields = [.. referenced], ReferencedTypes = referenced.Select(c => c.Type).ToImmutableArray() };
    }
}
