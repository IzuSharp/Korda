namespace Korda.Orm;

public static partial class NameOperations
{
    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList1 Fields(this SqlName relation, string name1) =>
        new(new DerivedColumnList(relation, [name1]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList1 Fields(this SqlName relation, SqlName name1) =>
        new(new DerivedColumnList(relation, [Segment(name1)]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList2 Fields(this SqlName relation, string name1, string name2) =>
        new(new DerivedColumnList(relation, [name1, name2]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList2 Fields(this SqlName relation, SqlName name1, SqlName name2) =>
        new(new DerivedColumnList(relation, [Segment(name1), Segment(name2)]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList3 Fields(this SqlName relation, string name1, string name2, string name3) =>
        new(new DerivedColumnList(relation, [name1, name2, name3]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList3 Fields(this SqlName relation, SqlName name1, SqlName name2, SqlName name3) =>
        new(new DerivedColumnList(relation, [Segment(name1), Segment(name2), Segment(name3)]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList4 Fields(this SqlName relation, string name1, string name2, string name3, string name4) =>
        new(new DerivedColumnList(relation, [name1, name2, name3, name4]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList4 Fields(this SqlName relation, SqlName name1, SqlName name2, SqlName name3, SqlName name4) =>
        new(new DerivedColumnList(relation, [Segment(name1), Segment(name2), Segment(name3), Segment(name4)]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList5 Fields(this SqlName relation, string name1, string name2, string name3, string name4, string name5) =>
        new(new DerivedColumnList(relation, [name1, name2, name3, name4, name5]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList5 Fields(this SqlName relation, SqlName name1, SqlName name2, SqlName name3, SqlName name4, SqlName name5) =>
        new(new DerivedColumnList(relation, [Segment(name1), Segment(name2), Segment(name3), Segment(name4), Segment(name5)]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList6 Fields(this SqlName relation, string name1, string name2, string name3, string name4, string name5, string name6) =>
        new(new DerivedColumnList(relation, [name1, name2, name3, name4, name5, name6]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList6 Fields(this SqlName relation, SqlName name1, SqlName name2, SqlName name3, SqlName name4, SqlName name5, SqlName name6) =>
        new(new DerivedColumnList(relation, [Segment(name1), Segment(name2), Segment(name3), Segment(name4), Segment(name5), Segment(name6)]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList7 Fields(this SqlName relation, string name1, string name2, string name3, string name4, string name5, string name6, string name7) =>
        new(new DerivedColumnList(relation, [name1, name2, name3, name4, name5, name6, name7]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList7 Fields(this SqlName relation, SqlName name1, SqlName name2, SqlName name3, SqlName name4, SqlName name5, SqlName name6, SqlName name7) =>
        new(new DerivedColumnList(relation, [Segment(name1), Segment(name2), Segment(name3), Segment(name4), Segment(name5), Segment(name6), Segment(name7)]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList8 Fields(this SqlName relation, string name1, string name2, string name3, string name4, string name5, string name6, string name7, string name8) =>
        new(new DerivedColumnList(relation, [name1, name2, name3, name4, name5, name6, name7, name8]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList8 Fields(this SqlName relation, SqlName name1, SqlName name2, SqlName name3, SqlName name4, SqlName name5, SqlName name6, SqlName name7, SqlName name8) =>
        new(new DerivedColumnList(relation, [Segment(name1), Segment(name2), Segment(name3), Segment(name4), Segment(name5), Segment(name6), Segment(name7), Segment(name8)]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList9 Fields(this SqlName relation, string name1, string name2, string name3, string name4, string name5, string name6, string name7, string name8, string name9) =>
        new(new DerivedColumnList(relation, [name1, name2, name3, name4, name5, name6, name7, name8, name9]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList9 Fields(this SqlName relation, SqlName name1, SqlName name2, SqlName name3, SqlName name4, SqlName name5, SqlName name6, SqlName name7, SqlName name8, SqlName name9) =>
        new(new DerivedColumnList(relation, [Segment(name1), Segment(name2), Segment(name3), Segment(name4), Segment(name5), Segment(name6), Segment(name7), Segment(name8), Segment(name9)]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList10 Fields(this SqlName relation, string name1, string name2, string name3, string name4, string name5, string name6, string name7, string name8, string name9, string name10) =>
        new(new DerivedColumnList(relation, [name1, name2, name3, name4, name5, name6, name7, name8, name9, name10]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList10 Fields(this SqlName relation, SqlName name1, SqlName name2, SqlName name3, SqlName name4, SqlName name5, SqlName name6, SqlName name7, SqlName name8, SqlName name9, SqlName name10) =>
        new(new DerivedColumnList(relation, [Segment(name1), Segment(name2), Segment(name3), Segment(name4), Segment(name5), Segment(name6), Segment(name7), Segment(name8), Segment(name9), Segment(name10)]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList11 Fields(this SqlName relation, string name1, string name2, string name3, string name4, string name5, string name6, string name7, string name8, string name9, string name10, string name11) =>
        new(new DerivedColumnList(relation, [name1, name2, name3, name4, name5, name6, name7, name8, name9, name10, name11]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList11 Fields(this SqlName relation, SqlName name1, SqlName name2, SqlName name3, SqlName name4, SqlName name5, SqlName name6, SqlName name7, SqlName name8, SqlName name9, SqlName name10, SqlName name11) =>
        new(new DerivedColumnList(relation, [Segment(name1), Segment(name2), Segment(name3), Segment(name4), Segment(name5), Segment(name6), Segment(name7), Segment(name8), Segment(name9), Segment(name10), Segment(name11)]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList12 Fields(this SqlName relation, string name1, string name2, string name3, string name4, string name5, string name6, string name7, string name8, string name9, string name10, string name11, string name12) =>
        new(new DerivedColumnList(relation, [name1, name2, name3, name4, name5, name6, name7, name8, name9, name10, name11, name12]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList12 Fields(this SqlName relation, SqlName name1, SqlName name2, SqlName name3, SqlName name4, SqlName name5, SqlName name6, SqlName name7, SqlName name8, SqlName name9, SqlName name10, SqlName name11, SqlName name12) =>
        new(new DerivedColumnList(relation, [Segment(name1), Segment(name2), Segment(name3), Segment(name4), Segment(name5), Segment(name6), Segment(name7), Segment(name8), Segment(name9), Segment(name10), Segment(name11), Segment(name12)]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList13 Fields(this SqlName relation, string name1, string name2, string name3, string name4, string name5, string name6, string name7, string name8, string name9, string name10, string name11, string name12, string name13) =>
        new(new DerivedColumnList(relation, [name1, name2, name3, name4, name5, name6, name7, name8, name9, name10, name11, name12, name13]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList13 Fields(this SqlName relation, SqlName name1, SqlName name2, SqlName name3, SqlName name4, SqlName name5, SqlName name6, SqlName name7, SqlName name8, SqlName name9, SqlName name10, SqlName name11, SqlName name12, SqlName name13) =>
        new(new DerivedColumnList(relation, [Segment(name1), Segment(name2), Segment(name3), Segment(name4), Segment(name5), Segment(name6), Segment(name7), Segment(name8), Segment(name9), Segment(name10), Segment(name11), Segment(name12), Segment(name13)]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList14 Fields(this SqlName relation, string name1, string name2, string name3, string name4, string name5, string name6, string name7, string name8, string name9, string name10, string name11, string name12, string name13, string name14) =>
        new(new DerivedColumnList(relation, [name1, name2, name3, name4, name5, name6, name7, name8, name9, name10, name11, name12, name13, name14]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList14 Fields(this SqlName relation, SqlName name1, SqlName name2, SqlName name3, SqlName name4, SqlName name5, SqlName name6, SqlName name7, SqlName name8, SqlName name9, SqlName name10, SqlName name11, SqlName name12, SqlName name13, SqlName name14) =>
        new(new DerivedColumnList(relation, [Segment(name1), Segment(name2), Segment(name3), Segment(name4), Segment(name5), Segment(name6), Segment(name7), Segment(name8), Segment(name9), Segment(name10), Segment(name11), Segment(name12), Segment(name13), Segment(name14)]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList15 Fields(this SqlName relation, string name1, string name2, string name3, string name4, string name5, string name6, string name7, string name8, string name9, string name10, string name11, string name12, string name13, string name14, string name15) =>
        new(new DerivedColumnList(relation, [name1, name2, name3, name4, name5, name6, name7, name8, name9, name10, name11, name12, name13, name14, name15]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList15 Fields(this SqlName relation, SqlName name1, SqlName name2, SqlName name3, SqlName name4, SqlName name5, SqlName name6, SqlName name7, SqlName name8, SqlName name9, SqlName name10, SqlName name11, SqlName name12, SqlName name13, SqlName name14, SqlName name15) =>
        new(new DerivedColumnList(relation, [Segment(name1), Segment(name2), Segment(name3), Segment(name4), Segment(name5), Segment(name6), Segment(name7), Segment(name8), Segment(name9), Segment(name10), Segment(name11), Segment(name12), Segment(name13), Segment(name14), Segment(name15)]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList16 Fields(this SqlName relation, string name1, string name2, string name3, string name4, string name5, string name6, string name7, string name8, string name9, string name10, string name11, string name12, string name13, string name14, string name15, string name16) =>
        new(new DerivedColumnList(relation, [name1, name2, name3, name4, name5, name6, name7, name8, name9, name10, name11, name12, name13, name14, name15, name16]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList16 Fields(this SqlName relation, SqlName name1, SqlName name2, SqlName name3, SqlName name4, SqlName name5, SqlName name6, SqlName name7, SqlName name8, SqlName name9, SqlName name10, SqlName name11, SqlName name12, SqlName name13, SqlName name14, SqlName name15, SqlName name16) =>
        new(new DerivedColumnList(relation, [Segment(name1), Segment(name2), Segment(name3), Segment(name4), Segment(name5), Segment(name6), Segment(name7), Segment(name8), Segment(name9), Segment(name10), Segment(name11), Segment(name12), Segment(name13), Segment(name14), Segment(name15), Segment(name16)]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList17 Fields(this SqlName relation, string name1, string name2, string name3, string name4, string name5, string name6, string name7, string name8, string name9, string name10, string name11, string name12, string name13, string name14, string name15, string name16, string name17) =>
        new(new DerivedColumnList(relation, [name1, name2, name3, name4, name5, name6, name7, name8, name9, name10, name11, name12, name13, name14, name15, name16, name17]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList17 Fields(this SqlName relation, SqlName name1, SqlName name2, SqlName name3, SqlName name4, SqlName name5, SqlName name6, SqlName name7, SqlName name8, SqlName name9, SqlName name10, SqlName name11, SqlName name12, SqlName name13, SqlName name14, SqlName name15, SqlName name16, SqlName name17) =>
        new(new DerivedColumnList(relation, [Segment(name1), Segment(name2), Segment(name3), Segment(name4), Segment(name5), Segment(name6), Segment(name7), Segment(name8), Segment(name9), Segment(name10), Segment(name11), Segment(name12), Segment(name13), Segment(name14), Segment(name15), Segment(name16), Segment(name17)]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList18 Fields(this SqlName relation, string name1, string name2, string name3, string name4, string name5, string name6, string name7, string name8, string name9, string name10, string name11, string name12, string name13, string name14, string name15, string name16, string name17, string name18) =>
        new(new DerivedColumnList(relation, [name1, name2, name3, name4, name5, name6, name7, name8, name9, name10, name11, name12, name13, name14, name15, name16, name17, name18]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList18 Fields(this SqlName relation, SqlName name1, SqlName name2, SqlName name3, SqlName name4, SqlName name5, SqlName name6, SqlName name7, SqlName name8, SqlName name9, SqlName name10, SqlName name11, SqlName name12, SqlName name13, SqlName name14, SqlName name15, SqlName name16, SqlName name17, SqlName name18) =>
        new(new DerivedColumnList(relation, [Segment(name1), Segment(name2), Segment(name3), Segment(name4), Segment(name5), Segment(name6), Segment(name7), Segment(name8), Segment(name9), Segment(name10), Segment(name11), Segment(name12), Segment(name13), Segment(name14), Segment(name15), Segment(name16), Segment(name17), Segment(name18)]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList19 Fields(this SqlName relation, string name1, string name2, string name3, string name4, string name5, string name6, string name7, string name8, string name9, string name10, string name11, string name12, string name13, string name14, string name15, string name16, string name17, string name18, string name19) =>
        new(new DerivedColumnList(relation, [name1, name2, name3, name4, name5, name6, name7, name8, name9, name10, name11, name12, name13, name14, name15, name16, name17, name18, name19]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList19 Fields(this SqlName relation, SqlName name1, SqlName name2, SqlName name3, SqlName name4, SqlName name5, SqlName name6, SqlName name7, SqlName name8, SqlName name9, SqlName name10, SqlName name11, SqlName name12, SqlName name13, SqlName name14, SqlName name15, SqlName name16, SqlName name17, SqlName name18, SqlName name19) =>
        new(new DerivedColumnList(relation, [Segment(name1), Segment(name2), Segment(name3), Segment(name4), Segment(name5), Segment(name6), Segment(name7), Segment(name8), Segment(name9), Segment(name10), Segment(name11), Segment(name12), Segment(name13), Segment(name14), Segment(name15), Segment(name16), Segment(name17), Segment(name18), Segment(name19)]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList20 Fields(this SqlName relation, string name1, string name2, string name3, string name4, string name5, string name6, string name7, string name8, string name9, string name10, string name11, string name12, string name13, string name14, string name15, string name16, string name17, string name18, string name19, string name20) =>
        new(new DerivedColumnList(relation, [name1, name2, name3, name4, name5, name6, name7, name8, name9, name10, name11, name12, name13, name14, name15, name16, name17, name18, name19, name20]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList20 Fields(this SqlName relation, SqlName name1, SqlName name2, SqlName name3, SqlName name4, SqlName name5, SqlName name6, SqlName name7, SqlName name8, SqlName name9, SqlName name10, SqlName name11, SqlName name12, SqlName name13, SqlName name14, SqlName name15, SqlName name16, SqlName name17, SqlName name18, SqlName name19, SqlName name20) =>
        new(new DerivedColumnList(relation, [Segment(name1), Segment(name2), Segment(name3), Segment(name4), Segment(name5), Segment(name6), Segment(name7), Segment(name8), Segment(name9), Segment(name10), Segment(name11), Segment(name12), Segment(name13), Segment(name14), Segment(name15), Segment(name16), Segment(name17), Segment(name18), Segment(name19), Segment(name20)]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList21 Fields(this SqlName relation, string name1, string name2, string name3, string name4, string name5, string name6, string name7, string name8, string name9, string name10, string name11, string name12, string name13, string name14, string name15, string name16, string name17, string name18, string name19, string name20, string name21) =>
        new(new DerivedColumnList(relation, [name1, name2, name3, name4, name5, name6, name7, name8, name9, name10, name11, name12, name13, name14, name15, name16, name17, name18, name19, name20, name21]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList21 Fields(this SqlName relation, SqlName name1, SqlName name2, SqlName name3, SqlName name4, SqlName name5, SqlName name6, SqlName name7, SqlName name8, SqlName name9, SqlName name10, SqlName name11, SqlName name12, SqlName name13, SqlName name14, SqlName name15, SqlName name16, SqlName name17, SqlName name18, SqlName name19, SqlName name20, SqlName name21) =>
        new(new DerivedColumnList(relation, [Segment(name1), Segment(name2), Segment(name3), Segment(name4), Segment(name5), Segment(name6), Segment(name7), Segment(name8), Segment(name9), Segment(name10), Segment(name11), Segment(name12), Segment(name13), Segment(name14), Segment(name15), Segment(name16), Segment(name17), Segment(name18), Segment(name19), Segment(name20), Segment(name21)]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList22 Fields(this SqlName relation, string name1, string name2, string name3, string name4, string name5, string name6, string name7, string name8, string name9, string name10, string name11, string name12, string name13, string name14, string name15, string name16, string name17, string name18, string name19, string name20, string name21, string name22) =>
        new(new DerivedColumnList(relation, [name1, name2, name3, name4, name5, name6, name7, name8, name9, name10, name11, name12, name13, name14, name15, name16, name17, name18, name19, name20, name21, name22]));

    /// <summary>Declares a fixed list of SQL column names in output order.</summary>
    public static DerivedColumnList22 Fields(this SqlName relation, SqlName name1, SqlName name2, SqlName name3, SqlName name4, SqlName name5, SqlName name6, SqlName name7, SqlName name8, SqlName name9, SqlName name10, SqlName name11, SqlName name12, SqlName name13, SqlName name14, SqlName name15, SqlName name16, SqlName name17, SqlName name18, SqlName name19, SqlName name20, SqlName name21, SqlName name22) =>
        new(new DerivedColumnList(relation, [Segment(name1), Segment(name2), Segment(name3), Segment(name4), Segment(name5), Segment(name6), Segment(name7), Segment(name8), Segment(name9), Segment(name10), Segment(name11), Segment(name12), Segment(name13), Segment(name14), Segment(name15), Segment(name16), Segment(name17), Segment(name18), Segment(name19), Segment(name20), Segment(name21), Segment(name22)]));
}

/// <summary>A fixed 1-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList1
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList1(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1>> As<T1>(Query<Row<T1>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1>> AsMaterialized<T1>(Query<Row<T1>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1>> AsNotMaterialized<T1>(Query<Row<T1>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);

    /// <summary>Defines a CTE over a scalar projection with the declared column.</summary>
    public Cte<T> As<T>(Query<T> query) => declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE over a scalar projection with the declared column.</summary>
    public Cte<T> AsMaterialized<T>(Query<T> query) => declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE over a scalar projection with the declared column.</summary>
    public Cte<T> AsNotMaterialized<T>(Query<T> query) => declaration.Bind(query, CteMaterialization.NotMaterialized);
}

/// <summary>A fixed 2-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList2
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList2(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1, T2>> As<T1, T2>(Query<Row<T1, T2>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1, T2>> AsMaterialized<T1, T2>(Query<Row<T1, T2>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1, T2>> AsNotMaterialized<T1, T2>(Query<Row<T1, T2>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);
}

/// <summary>A fixed 3-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList3
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList3(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1, T2, T3>> As<T1, T2, T3>(Query<Row<T1, T2, T3>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3>> AsMaterialized<T1, T2, T3>(Query<Row<T1, T2, T3>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3>> AsNotMaterialized<T1, T2, T3>(Query<Row<T1, T2, T3>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);
}

/// <summary>A fixed 4-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList4
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList4(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4>> As<T1, T2, T3, T4>(Query<Row<T1, T2, T3, T4>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4>> AsMaterialized<T1, T2, T3, T4>(Query<Row<T1, T2, T3, T4>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4>> AsNotMaterialized<T1, T2, T3, T4>(Query<Row<T1, T2, T3, T4>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);
}

/// <summary>A fixed 5-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList5
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList5(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5>> As<T1, T2, T3, T4, T5>(Query<Row<T1, T2, T3, T4, T5>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5>> AsMaterialized<T1, T2, T3, T4, T5>(Query<Row<T1, T2, T3, T4, T5>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5>> AsNotMaterialized<T1, T2, T3, T4, T5>(Query<Row<T1, T2, T3, T4, T5>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);
}

/// <summary>A fixed 6-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList6
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList6(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6>> As<T1, T2, T3, T4, T5, T6>(Query<Row<T1, T2, T3, T4, T5, T6>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6>> AsMaterialized<T1, T2, T3, T4, T5, T6>(Query<Row<T1, T2, T3, T4, T5, T6>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6>> AsNotMaterialized<T1, T2, T3, T4, T5, T6>(Query<Row<T1, T2, T3, T4, T5, T6>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);
}

/// <summary>A fixed 7-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList7
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList7(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7>> As<T1, T2, T3, T4, T5, T6, T7>(Query<Row<T1, T2, T3, T4, T5, T6, T7>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7>(Query<Row<T1, T2, T3, T4, T5, T6, T7>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7>(Query<Row<T1, T2, T3, T4, T5, T6, T7>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);
}

/// <summary>A fixed 8-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList8
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList8(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8>> As<T1, T2, T3, T4, T5, T6, T7, T8>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);
}

/// <summary>A fixed 9-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList9
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList9(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);
}

/// <summary>A fixed 10-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList10
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList10(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);
}

/// <summary>A fixed 11-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList11
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList11(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);
}

/// <summary>A fixed 12-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList12
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList12(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);
}

/// <summary>A fixed 13-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList13
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList13(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);
}

/// <summary>A fixed 14-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList14
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList14(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);
}

/// <summary>A fixed 15-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList15
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList15(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);
}

/// <summary>A fixed 16-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList16
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList16(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);
}

/// <summary>A fixed 17-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList17
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList17(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);
}

/// <summary>A fixed 18-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList18
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList18(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);
}

/// <summary>A fixed 19-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList19
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList19(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);
}

/// <summary>A fixed 20-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList20
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList20(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);
}

/// <summary>A fixed 21-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList21
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList21(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);
}

/// <summary>A fixed 22-column declaration for a common table expression.</summary>
public sealed class DerivedColumnList22
{
    private readonly DerivedColumnList declaration;
    internal DerivedColumnList22(DerivedColumnList declaration) => this.declaration = declaration;

    /// <summary>Defines a CTE with the declared columns and Default materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> query) =>
        declaration.Bind(query, CteMaterialization.Default);

    /// <summary>Defines a CTE with the declared columns and Materialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> query) =>
        declaration.Bind(query, CteMaterialization.Materialized);

    /// <summary>Defines a CTE with the declared columns and NotMaterialized materialization policy.</summary>
    public Cte<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> query) =>
        declaration.Bind(query, CteMaterialization.NotMaterialized);
}
