namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Selects 2 ordered, statically typed fields.</summary>
    public static Query<Row<T1, T2>> Select<T1, T2>(
        Field<T1> first, Field<T2> second) =>
        Select(QueryProjection.Create<Row<T1, T2>>([
        first, second], ordinalAliases: true));

    /// <summary>Selects 3 ordered, statically typed fields.</summary>
    public static Query<Row<T1, T2, T3>> Select<T1, T2, T3>(
        Field<T1> first, Field<T2> second, Field<T3> third) =>
        Select(QueryProjection.Create<Row<T1, T2, T3>>([
        first, second, third], ordinalAliases: true));

    /// <summary>Selects 4 ordered, statically typed fields.</summary>
    public static Query<Row<T1, T2, T3, T4>> Select<T1, T2, T3, T4>(
        Field<T1> first, Field<T2> second, Field<T3> third,
        Field<T4> fourth) =>
        Select(QueryProjection.Create<Row<T1, T2, T3, T4>>([
        first, second, third, fourth], ordinalAliases: true));

    /// <summary>Selects 5 ordered, statically typed fields.</summary>
    public static Query<Row<T1, T2, T3, T4, T5>> Select<T1, T2, T3, T4, T5>(
        Field<T1> first, Field<T2> second, Field<T3> third,
        Field<T4> fourth, Field<T5> fifth) =>
        Select(QueryProjection.Create<Row<T1, T2, T3, T4, T5>>([
        first, second, third, fourth, fifth], ordinalAliases: true));

    /// <summary>Selects 6 ordered, statically typed fields.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6>> Select<T1, T2, T3, T4, T5, T6>(
        Field<T1> first, Field<T2> second, Field<T3> third,
        Field<T4> fourth, Field<T5> fifth, Field<T6> sixth) =>
        Select(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6>>([
        first, second, third, fourth, fifth, sixth], ordinalAliases: true));

    /// <summary>Selects 7 ordered, statically typed fields.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7>> Select<T1, T2, T3, T4, T5, T6, T7>(
        Field<T1> first, Field<T2> second, Field<T3> third,
        Field<T4> fourth, Field<T5> fifth, Field<T6> sixth,
        Field<T7> seventh) =>
        Select(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7>>([
        first, second, third, fourth, fifth, sixth,
        seventh], ordinalAliases: true));

    /// <summary>Selects 8 ordered, statically typed fields.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8>> Select<T1, T2, T3, T4, T5, T6, T7, T8>(
        Field<T1> first, Field<T2> second, Field<T3> third,
        Field<T4> fourth, Field<T5> fifth, Field<T6> sixth,
        Field<T7> seventh, Field<T8> eighth) =>
        Select(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8>>([
        first, second, third, fourth, fifth, sixth,
        seventh, eighth], ordinalAliases: true));

    /// <summary>Selects 9 ordered, statically typed fields.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9>(
        Field<T1> first, Field<T2> second, Field<T3> third,
        Field<T4> fourth, Field<T5> fifth, Field<T6> sixth,
        Field<T7> seventh, Field<T8> eighth, Field<T9> ninth) =>
        Select(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>>([
        first, second, third, fourth, fifth, sixth,
        seventh, eighth, ninth], ordinalAliases: true));

    /// <summary>Selects 10 ordered, statically typed fields.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(
        Field<T1> first, Field<T2> second, Field<T3> third,
        Field<T4> fourth, Field<T5> fifth, Field<T6> sixth,
        Field<T7> seventh, Field<T8> eighth, Field<T9> ninth,
        Field<T10> tenth) =>
        Select(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>>([
        first, second, third, fourth, fifth, sixth,
        seventh, eighth, ninth, tenth], ordinalAliases: true));

    /// <summary>Selects 11 ordered, statically typed fields.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(
        Field<T1> first, Field<T2> second, Field<T3> third,
        Field<T4> fourth, Field<T5> fifth, Field<T6> sixth,
        Field<T7> seventh, Field<T8> eighth, Field<T9> ninth,
        Field<T10> tenth, Field<T11> eleventh) =>
        Select(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>>([
        first, second, third, fourth, fifth, sixth,
        seventh, eighth, ninth, tenth, eleventh], ordinalAliases: true));

    /// <summary>Selects 12 ordered, statically typed fields.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(
        Field<T1> first, Field<T2> second, Field<T3> third,
        Field<T4> fourth, Field<T5> fifth, Field<T6> sixth,
        Field<T7> seventh, Field<T8> eighth, Field<T9> ninth,
        Field<T10> tenth, Field<T11> eleventh, Field<T12> twelfth) =>
        Select(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>>([
        first, second, third, fourth, fifth, sixth,
        seventh, eighth, ninth, tenth, eleventh, twelfth], ordinalAliases: true));

    /// <summary>Selects 13 ordered, statically typed fields.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(
        Field<T1> first, Field<T2> second, Field<T3> third,
        Field<T4> fourth, Field<T5> fifth, Field<T6> sixth,
        Field<T7> seventh, Field<T8> eighth, Field<T9> ninth,
        Field<T10> tenth, Field<T11> eleventh, Field<T12> twelfth,
        Field<T13> thirteenth) =>
        Select(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>>([
        first, second, third, fourth, fifth, sixth,
        seventh, eighth, ninth, tenth, eleventh, twelfth,
        thirteenth], ordinalAliases: true));

    /// <summary>Selects 14 ordered, statically typed fields.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(
        Field<T1> first, Field<T2> second, Field<T3> third,
        Field<T4> fourth, Field<T5> fifth, Field<T6> sixth,
        Field<T7> seventh, Field<T8> eighth, Field<T9> ninth,
        Field<T10> tenth, Field<T11> eleventh, Field<T12> twelfth,
        Field<T13> thirteenth, Field<T14> fourteenth) =>
        Select(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>>([
        first, second, third, fourth, fifth, sixth,
        seventh, eighth, ninth, tenth, eleventh, twelfth,
        thirteenth, fourteenth], ordinalAliases: true));

    /// <summary>Selects 15 ordered, statically typed fields.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(
        Field<T1> first, Field<T2> second, Field<T3> third,
        Field<T4> fourth, Field<T5> fifth, Field<T6> sixth,
        Field<T7> seventh, Field<T8> eighth, Field<T9> ninth,
        Field<T10> tenth, Field<T11> eleventh, Field<T12> twelfth,
        Field<T13> thirteenth, Field<T14> fourteenth, Field<T15> fifteenth) =>
        Select(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>>([
        first, second, third, fourth, fifth, sixth,
        seventh, eighth, ninth, tenth, eleventh, twelfth,
        thirteenth, fourteenth, fifteenth], ordinalAliases: true));

    /// <summary>Selects 16 ordered, statically typed fields.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(
        Field<T1> first, Field<T2> second, Field<T3> third,
        Field<T4> fourth, Field<T5> fifth, Field<T6> sixth,
        Field<T7> seventh, Field<T8> eighth, Field<T9> ninth,
        Field<T10> tenth, Field<T11> eleventh, Field<T12> twelfth,
        Field<T13> thirteenth, Field<T14> fourteenth, Field<T15> fifteenth,
        Field<T16> sixteenth) =>
        Select(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>>([
        first, second, third, fourth, fifth, sixth,
        seventh, eighth, ninth, tenth, eleventh, twelfth,
        thirteenth, fourteenth, fifteenth, sixteenth], ordinalAliases: true));

    /// <summary>Selects 17 ordered, statically typed fields.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(
        Field<T1> first, Field<T2> second, Field<T3> third,
        Field<T4> fourth, Field<T5> fifth, Field<T6> sixth,
        Field<T7> seventh, Field<T8> eighth, Field<T9> ninth,
        Field<T10> tenth, Field<T11> eleventh, Field<T12> twelfth,
        Field<T13> thirteenth, Field<T14> fourteenth, Field<T15> fifteenth,
        Field<T16> sixteenth, Field<T17> seventeenth) =>
        Select(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>>([
        first, second, third, fourth, fifth, sixth,
        seventh, eighth, ninth, tenth, eleventh, twelfth,
        thirteenth, fourteenth, fifteenth, sixteenth, seventeenth], ordinalAliases: true));

    /// <summary>Selects 18 ordered, statically typed fields.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(
        Field<T1> first, Field<T2> second, Field<T3> third,
        Field<T4> fourth, Field<T5> fifth, Field<T6> sixth,
        Field<T7> seventh, Field<T8> eighth, Field<T9> ninth,
        Field<T10> tenth, Field<T11> eleventh, Field<T12> twelfth,
        Field<T13> thirteenth, Field<T14> fourteenth, Field<T15> fifteenth,
        Field<T16> sixteenth, Field<T17> seventeenth, Field<T18> eighteenth) =>
        Select(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>>([
        first, second, third, fourth, fifth, sixth,
        seventh, eighth, ninth, tenth, eleventh, twelfth,
        thirteenth, fourteenth, fifteenth, sixteenth, seventeenth, eighteenth], ordinalAliases: true));

    /// <summary>Selects 19 ordered, statically typed fields.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(
        Field<T1> first, Field<T2> second, Field<T3> third,
        Field<T4> fourth, Field<T5> fifth, Field<T6> sixth,
        Field<T7> seventh, Field<T8> eighth, Field<T9> ninth,
        Field<T10> tenth, Field<T11> eleventh, Field<T12> twelfth,
        Field<T13> thirteenth, Field<T14> fourteenth, Field<T15> fifteenth,
        Field<T16> sixteenth, Field<T17> seventeenth, Field<T18> eighteenth,
        Field<T19> nineteenth) =>
        Select(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>>([
        first, second, third, fourth, fifth, sixth,
        seventh, eighth, ninth, tenth, eleventh, twelfth,
        thirteenth, fourteenth, fifteenth, sixteenth, seventeenth, eighteenth,
        nineteenth], ordinalAliases: true));

    /// <summary>Selects 20 ordered, statically typed fields.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(
        Field<T1> first, Field<T2> second, Field<T3> third,
        Field<T4> fourth, Field<T5> fifth, Field<T6> sixth,
        Field<T7> seventh, Field<T8> eighth, Field<T9> ninth,
        Field<T10> tenth, Field<T11> eleventh, Field<T12> twelfth,
        Field<T13> thirteenth, Field<T14> fourteenth, Field<T15> fifteenth,
        Field<T16> sixteenth, Field<T17> seventeenth, Field<T18> eighteenth,
        Field<T19> nineteenth, Field<T20> twentieth) =>
        Select(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>>([
        first, second, third, fourth, fifth, sixth,
        seventh, eighth, ninth, tenth, eleventh, twelfth,
        thirteenth, fourteenth, fifteenth, sixteenth, seventeenth, eighteenth,
        nineteenth, twentieth], ordinalAliases: true));

    /// <summary>Selects 21 ordered, statically typed fields.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(
        Field<T1> first, Field<T2> second, Field<T3> third,
        Field<T4> fourth, Field<T5> fifth, Field<T6> sixth,
        Field<T7> seventh, Field<T8> eighth, Field<T9> ninth,
        Field<T10> tenth, Field<T11> eleventh, Field<T12> twelfth,
        Field<T13> thirteenth, Field<T14> fourteenth, Field<T15> fifteenth,
        Field<T16> sixteenth, Field<T17> seventeenth, Field<T18> eighteenth,
        Field<T19> nineteenth, Field<T20> twentieth, Field<T21> twentyFirst) =>
        Select(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>>([
        first, second, third, fourth, fifth, sixth,
        seventh, eighth, ninth, tenth, eleventh, twelfth,
        thirteenth, fourteenth, fifteenth, sixteenth, seventeenth, eighteenth,
        nineteenth, twentieth, twentyFirst], ordinalAliases: true));

    /// <summary>Selects 22 ordered, statically typed fields.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(
        Field<T1> first, Field<T2> second, Field<T3> third,
        Field<T4> fourth, Field<T5> fifth, Field<T6> sixth,
        Field<T7> seventh, Field<T8> eighth, Field<T9> ninth,
        Field<T10> tenth, Field<T11> eleventh, Field<T12> twelfth,
        Field<T13> thirteenth, Field<T14> fourteenth, Field<T15> fifteenth,
        Field<T16> sixteenth, Field<T17> seventeenth, Field<T18> eighteenth,
        Field<T19> nineteenth, Field<T20> twentieth, Field<T21> twentyFirst,
        Field<T22> twentySecond) =>
        Select(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>>([
        first, second, third, fourth, fifth, sixth,
        seventh, eighth, ninth, tenth, eleventh, twelfth,
        thirteenth, fourteenth, fifteenth, sixteenth, seventeenth, eighteenth,
        nineteenth, twentieth, twentyFirst, twentySecond], ordinalAliases: true));
}
