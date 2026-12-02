namespace Korda.Orm;

internal static class NamedFunctionWriter
{
    internal static void Write(NamedFunctionNode function, DialectCapabilitySet capabilities, ISqlWriter writer)
    {
        var operation = function.Distinct ? "function.aggregate-distinct" :
            function.Category == FunctionCategory.Aggregate ? "function.aggregate" : "function.scalar";
        var admission = DeclaredRoutineProfiles.Matches(writer.Profile, function)
            ? capabilities.Require(operation, DeclaredRoutineProfiles.Availability)
            : function.CapabilityId == DeclaredRoutineProfiles.Availability ? null : capabilities.Find(operation, function.CapabilityId);
        if (admission?.State != SqlCapabilityState.Native)
            throw new KordaOrmException("KORM-DIALECT-001", operation, "The SQL routine has no native declaration in this profile.")
                { Profile = writer.Profile };
        writer.Write(writer.Identifier(function.Name));
        writer.Write(function.Distinct ? "(DISTINCT " : "(");
        for (int i = 0; i < function.Arguments.Length; ++i)
        {
            if (i != 0) writer.Write(", ");
            writer.Visit(function.Arguments[i], 0);
        }
        writer.Write(")");
    }
}
