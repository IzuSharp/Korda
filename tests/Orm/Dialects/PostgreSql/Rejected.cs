#if REJECT_PACKET_DECLARATION
using Korda.Orm;

internal static class Rejected
{
    // A typed predicate cannot consume a differently typed parameter.
    internal static Condition WrongSlot(Field<long> id, Param<string> text) => id.Ge(text);
}
#endif
