namespace Korda.Orm;

public static partial class DmlOperations
{
    /// <summary>Returns one typed field from the affected row.</summary>
    public static ReturningMutation<T1> ReturningResult<T1>(this Mutation command,
        Field<T1> f1) =>
        command.Returning(QueryProjection.Create<T1>([
        f1], ordinalAliases: false));

    /// <summary>Returns 2 ordered typed fields from the affected row.</summary>
    public static ReturningMutation<Row<T1, T2>> ReturningResult<T1, T2>(this Mutation command,
        Field<T1> f1, Field<T2> f2) =>
        command.Returning(QueryProjection.Create<Row<T1, T2>>([
        f1, f2], ordinalAliases: true));

    /// <summary>Returns 3 ordered typed fields from the affected row.</summary>
    public static ReturningMutation<Row<T1, T2, T3>> ReturningResult<T1, T2, T3>(this Mutation command,
        Field<T1> f1, Field<T2> f2, Field<T3> f3) =>
        command.Returning(QueryProjection.Create<Row<T1, T2, T3>>([
        f1, f2, f3], ordinalAliases: true));

    /// <summary>Returns 4 ordered typed fields from the affected row.</summary>
    public static ReturningMutation<Row<T1, T2, T3, T4>> ReturningResult<T1, T2, T3, T4>(this Mutation command,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4) =>
        command.Returning(QueryProjection.Create<Row<T1, T2, T3, T4>>([
        f1, f2, f3, f4], ordinalAliases: true));

    /// <summary>Returns 5 ordered typed fields from the affected row.</summary>
    public static ReturningMutation<Row<T1, T2, T3, T4, T5>> ReturningResult<T1, T2, T3, T4, T5>(this Mutation command,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5) =>
        command.Returning(QueryProjection.Create<Row<T1, T2, T3, T4, T5>>([
        f1, f2, f3, f4, f5], ordinalAliases: true));

    /// <summary>Returns 6 ordered typed fields from the affected row.</summary>
    public static ReturningMutation<Row<T1, T2, T3, T4, T5, T6>> ReturningResult<T1, T2, T3, T4, T5, T6>(this Mutation command,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6) =>
        command.Returning(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6>>([
        f1, f2, f3, f4, f5, f6], ordinalAliases: true));

    /// <summary>Returns 7 ordered typed fields from the affected row.</summary>
    public static ReturningMutation<Row<T1, T2, T3, T4, T5, T6, T7>> ReturningResult<T1, T2, T3, T4, T5, T6, T7>(this Mutation command,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7) =>
        command.Returning(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7>>([
        f1, f2, f3, f4, f5, f6, f7], ordinalAliases: true));

    /// <summary>Returns 8 ordered typed fields from the affected row.</summary>
    public static ReturningMutation<Row<T1, T2, T3, T4, T5, T6, T7, T8>> ReturningResult<T1, T2, T3, T4, T5, T6, T7, T8>(this Mutation command,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8) =>
        command.Returning(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8>>([
        f1, f2, f3, f4, f5, f6, f7, f8], ordinalAliases: true));

    /// <summary>Returns 9 ordered typed fields from the affected row.</summary>
    public static ReturningMutation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> ReturningResult<T1, T2, T3, T4, T5, T6, T7, T8, T9>(this Mutation command,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9) =>
        command.Returning(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9], ordinalAliases: true));

    /// <summary>Returns 10 ordered typed fields from the affected row.</summary>
    public static ReturningMutation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> ReturningResult<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(this Mutation command,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10) =>
        command.Returning(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10], ordinalAliases: true));

    /// <summary>Returns 11 ordered typed fields from the affected row.</summary>
    public static ReturningMutation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> ReturningResult<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(this Mutation command,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11) =>
        command.Returning(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11], ordinalAliases: true));

    /// <summary>Returns 12 ordered typed fields from the affected row.</summary>
    public static ReturningMutation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> ReturningResult<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(this Mutation command,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12) =>
        command.Returning(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11,
        f12], ordinalAliases: true));

    /// <summary>Returns 13 ordered typed fields from the affected row.</summary>
    public static ReturningMutation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> ReturningResult<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(this Mutation command,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12,
        Field<T13> f13) =>
        command.Returning(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11,
        f12, f13], ordinalAliases: true));

    /// <summary>Returns 14 ordered typed fields from the affected row.</summary>
    public static ReturningMutation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> ReturningResult<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(this Mutation command,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12,
        Field<T13> f13, Field<T14> f14) =>
        command.Returning(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11,
        f12, f13, f14], ordinalAliases: true));

    /// <summary>Returns 15 ordered typed fields from the affected row.</summary>
    public static ReturningMutation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> ReturningResult<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(this Mutation command,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12,
        Field<T13> f13, Field<T14> f14, Field<T15> f15) =>
        command.Returning(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11,
        f12, f13, f14, f15], ordinalAliases: true));

    /// <summary>Returns 16 ordered typed fields from the affected row.</summary>
    public static ReturningMutation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> ReturningResult<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(this Mutation command,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12,
        Field<T13> f13, Field<T14> f14, Field<T15> f15, Field<T16> f16) =>
        command.Returning(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11,
        f12, f13, f14, f15, f16], ordinalAliases: true));

    /// <summary>Returns 17 ordered typed fields from the affected row.</summary>
    public static ReturningMutation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> ReturningResult<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(this Mutation command,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12,
        Field<T13> f13, Field<T14> f14, Field<T15> f15, Field<T16> f16,
        Field<T17> f17) =>
        command.Returning(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11,
        f12, f13, f14, f15, f16, f17], ordinalAliases: true));

    /// <summary>Returns 18 ordered typed fields from the affected row.</summary>
    public static ReturningMutation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> ReturningResult<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(this Mutation command,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12,
        Field<T13> f13, Field<T14> f14, Field<T15> f15, Field<T16> f16,
        Field<T17> f17, Field<T18> f18) =>
        command.Returning(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11,
        f12, f13, f14, f15, f16, f17, f18], ordinalAliases: true));

    /// <summary>Returns 19 ordered typed fields from the affected row.</summary>
    public static ReturningMutation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> ReturningResult<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(this Mutation command,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12,
        Field<T13> f13, Field<T14> f14, Field<T15> f15, Field<T16> f16,
        Field<T17> f17, Field<T18> f18, Field<T19> f19) =>
        command.Returning(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11,
        f12, f13, f14, f15, f16, f17, f18, f19], ordinalAliases: true));

    /// <summary>Returns 20 ordered typed fields from the affected row.</summary>
    public static ReturningMutation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> ReturningResult<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(this Mutation command,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12,
        Field<T13> f13, Field<T14> f14, Field<T15> f15, Field<T16> f16,
        Field<T17> f17, Field<T18> f18, Field<T19> f19, Field<T20> f20) =>
        command.Returning(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11,
        f12, f13, f14, f15, f16, f17, f18, f19, f20], ordinalAliases: true));

    /// <summary>Returns 21 ordered typed fields from the affected row.</summary>
    public static ReturningMutation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> ReturningResult<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(this Mutation command,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12,
        Field<T13> f13, Field<T14> f14, Field<T15> f15, Field<T16> f16,
        Field<T17> f17, Field<T18> f18, Field<T19> f19, Field<T20> f20,
        Field<T21> f21) =>
        command.Returning(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11,
        f12, f13, f14, f15, f16, f17, f18, f19, f20, f21], ordinalAliases: true));

    /// <summary>Returns 22 ordered typed fields from the affected row.</summary>
    public static ReturningMutation<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> ReturningResult<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(this Mutation command,
        Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4,
        Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8,
        Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12,
        Field<T13> f13, Field<T14> f14, Field<T15> f15, Field<T16> f16,
        Field<T17> f17, Field<T18> f18, Field<T19> f19, Field<T20> f20,
        Field<T21> f21, Field<T22> f22) =>
        command.Returning(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>>([
        f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11,
        f12, f13, f14, f15, f16, f17, f18, f19, f20, f21, f22], ordinalAliases: true));
}
