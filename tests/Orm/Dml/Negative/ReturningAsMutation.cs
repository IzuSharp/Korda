using Korda.Orm;

internal static class ReturningAsMutation
{
    internal static Mutation DiscardRows(ReturningMutation<long> result) => result; // CS0029
}
