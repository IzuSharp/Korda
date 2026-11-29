namespace Korda.Orm;

/// <summary>A pending common table expression with 1 declared column.</summary>
public sealed class WithAsStep1
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList1 columns;

    internal WithAsStep1(WithClause prefix, DerivedColumnList1 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<T1> As<T1>(Query<T1> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<T1> AsMaterialized<T1>(Query<T1> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<T1> AsNotMaterialized<T1>(Query<T1> query) =>
        prefix.With(columns.AsNotMaterialized(query));

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1>> As<T1>(Query<Row<T1>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1>> AsMaterialized<T1>(Query<Row<T1>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1>> AsNotMaterialized<T1>(Query<Row<T1>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}

/// <summary>A pending common table expression with 2 declared columns.</summary>
public sealed class WithAsStep2
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList2 columns;

    internal WithAsStep2(WithClause prefix, DerivedColumnList2 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1, T2>> As<T1, T2>(Query<Row<T1, T2>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1, T2>> AsMaterialized<T1, T2>(Query<Row<T1, T2>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1, T2>> AsNotMaterialized<T1, T2>(Query<Row<T1, T2>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}

/// <summary>A pending common table expression with 3 declared columns.</summary>
public sealed class WithAsStep3
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList3 columns;

    internal WithAsStep3(WithClause prefix, DerivedColumnList3 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1, T2, T3>> As<T1, T2, T3>(Query<Row<T1, T2, T3>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1, T2, T3>> AsMaterialized<T1, T2, T3>(Query<Row<T1, T2, T3>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1, T2, T3>> AsNotMaterialized<T1, T2, T3>(Query<Row<T1, T2, T3>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}

/// <summary>A pending common table expression with 4 declared columns.</summary>
public sealed class WithAsStep4
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList4 columns;

    internal WithAsStep4(WithClause prefix, DerivedColumnList4 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1, T2, T3, T4>> As<T1, T2, T3, T4>(Query<Row<T1, T2, T3, T4>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4>> AsMaterialized<T1, T2, T3, T4>(Query<Row<T1, T2, T3, T4>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4>> AsNotMaterialized<T1, T2, T3, T4>(Query<Row<T1, T2, T3, T4>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}

/// <summary>A pending common table expression with 5 declared columns.</summary>
public sealed class WithAsStep5
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList5 columns;

    internal WithAsStep5(WithClause prefix, DerivedColumnList5 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5>> As<T1, T2, T3, T4, T5>(Query<Row<T1, T2, T3, T4, T5>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5>> AsMaterialized<T1, T2, T3, T4, T5>(Query<Row<T1, T2, T3, T4, T5>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5>> AsNotMaterialized<T1, T2, T3, T4, T5>(Query<Row<T1, T2, T3, T4, T5>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}

/// <summary>A pending common table expression with 6 declared columns.</summary>
public sealed class WithAsStep6
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList6 columns;

    internal WithAsStep6(WithClause prefix, DerivedColumnList6 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6>> As<T1, T2, T3, T4, T5, T6>(Query<Row<T1, T2, T3, T4, T5, T6>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6>> AsMaterialized<T1, T2, T3, T4, T5, T6>(Query<Row<T1, T2, T3, T4, T5, T6>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6>> AsNotMaterialized<T1, T2, T3, T4, T5, T6>(Query<Row<T1, T2, T3, T4, T5, T6>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}

/// <summary>A pending common table expression with 7 declared columns.</summary>
public sealed class WithAsStep7
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList7 columns;

    internal WithAsStep7(WithClause prefix, DerivedColumnList7 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7>> As<T1, T2, T3, T4, T5, T6, T7>(Query<Row<T1, T2, T3, T4, T5, T6, T7>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7>(Query<Row<T1, T2, T3, T4, T5, T6, T7>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7>(Query<Row<T1, T2, T3, T4, T5, T6, T7>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}

/// <summary>A pending common table expression with 8 declared columns.</summary>
public sealed class WithAsStep8
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList8 columns;

    internal WithAsStep8(WithClause prefix, DerivedColumnList8 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8>> As<T1, T2, T3, T4, T5, T6, T7, T8>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}

/// <summary>A pending common table expression with 9 declared columns.</summary>
public sealed class WithAsStep9
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList9 columns;

    internal WithAsStep9(WithClause prefix, DerivedColumnList9 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}

/// <summary>A pending common table expression with 10 declared columns.</summary>
public sealed class WithAsStep10
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList10 columns;

    internal WithAsStep10(WithClause prefix, DerivedColumnList10 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}

/// <summary>A pending common table expression with 11 declared columns.</summary>
public sealed class WithAsStep11
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList11 columns;

    internal WithAsStep11(WithClause prefix, DerivedColumnList11 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}

/// <summary>A pending common table expression with 12 declared columns.</summary>
public sealed class WithAsStep12
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList12 columns;

    internal WithAsStep12(WithClause prefix, DerivedColumnList12 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}

/// <summary>A pending common table expression with 13 declared columns.</summary>
public sealed class WithAsStep13
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList13 columns;

    internal WithAsStep13(WithClause prefix, DerivedColumnList13 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}

/// <summary>A pending common table expression with 14 declared columns.</summary>
public sealed class WithAsStep14
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList14 columns;

    internal WithAsStep14(WithClause prefix, DerivedColumnList14 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}

/// <summary>A pending common table expression with 15 declared columns.</summary>
public sealed class WithAsStep15
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList15 columns;

    internal WithAsStep15(WithClause prefix, DerivedColumnList15 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}

/// <summary>A pending common table expression with 16 declared columns.</summary>
public sealed class WithAsStep16
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList16 columns;

    internal WithAsStep16(WithClause prefix, DerivedColumnList16 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}

/// <summary>A pending common table expression with 17 declared columns.</summary>
public sealed class WithAsStep17
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList17 columns;

    internal WithAsStep17(WithClause prefix, DerivedColumnList17 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}

/// <summary>A pending common table expression with 18 declared columns.</summary>
public sealed class WithAsStep18
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList18 columns;

    internal WithAsStep18(WithClause prefix, DerivedColumnList18 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}

/// <summary>A pending common table expression with 19 declared columns.</summary>
public sealed class WithAsStep19
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList19 columns;

    internal WithAsStep19(WithClause prefix, DerivedColumnList19 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}

/// <summary>A pending common table expression with 20 declared columns.</summary>
public sealed class WithAsStep20
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList20 columns;

    internal WithAsStep20(WithClause prefix, DerivedColumnList20 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}

/// <summary>A pending common table expression with 21 declared columns.</summary>
public sealed class WithAsStep21
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList21 columns;

    internal WithAsStep21(WithClause prefix, DerivedColumnList21 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}

/// <summary>A pending common table expression with 22 declared columns.</summary>
public sealed class WithAsStep22
{
    private readonly WithClause prefix;
    private readonly DerivedColumnList22 columns;

    internal WithAsStep22(WithClause prefix, DerivedColumnList22 columns) =>
        (this.prefix, this.columns) = (prefix, columns);

    /// <summary>Appends the typed query with the default materialization policy.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> As<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> query) =>
        prefix.With(columns.As(query));

    /// <summary>Appends the typed query with explicit materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> AsMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> query) =>
        prefix.With(columns.AsMaterialized(query));

    /// <summary>Appends the typed query with explicit non-materialization.</summary>
    public WithClause<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> AsNotMaterialized<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> query) =>
        prefix.With(columns.AsNotMaterialized(query));
}
