namespace Korda.Orm;

// sqlite3_compileoption_used('ENABLE_MATH_FUNCTIONS') must be verified for the
// active connection. The minimum SQLite version alone never enables this lane.
internal static class SqliteMathWriter
{
    internal const string Setting = SqlProfile.SqliteMathFunctions;

    internal static bool TryWrite(FunctionNode node, ISqlWriter writer)
    {
        if (writer.Profile.Family != DatabaseFamily.Sqlite) return false;
        string? sql = node.Function switch
        {
            FunctionId.Acos => "ACOS(a)", FunctionId.Acosh => "ACOSH(a)", FunctionId.Asin => "ASIN(a)",
            FunctionId.Asinh => "ASINH(a)", FunctionId.Atan => "ATAN(a)", FunctionId.Atanh => "ATANH(a)",
            FunctionId.Atan2 => "ATAN2(a,b)", FunctionId.Cos => "COS(a)", FunctionId.Cosh => "COSH(a)",
            FunctionId.Sin => "SIN(a)", FunctionId.Sinh => "SINH(a)", FunctionId.Tan => "TAN(a)",
            FunctionId.Tanh => "TANH(a)", FunctionId.Exp => "EXP(a)", FunctionId.Ln => "LN(a)",
            FunctionId.Log10 => "LOG10(a)", FunctionId.Log => "LN(a)/LN(b)", FunctionId.Power => "POWER(a,b)",
            FunctionId.Sqrt => "SQRT(a)", FunctionId.Root => "POWER(a,1.0/b)", FunctionId.Cbrt => "POWER(a,1.0/3.0)",
            FunctionId.Cot => "1.0/TAN(a)", FunctionId.Coth => "1.0/TANH(a)", FunctionId.Acoth => "ATANH(1.0/a)",
            FunctionId.Acot => "(PI()/2.0)-ATAN(a)",
            _ => null
        };
        if (sql is null) return false;
        const string feature = "sqlite.compile-option.enable-math-functions";
        if (writer.Profile.Settings.GetValueOrDefault(Setting) != "1")
            throw ExpansionSelect.Unsupported(writer.Profile, feature, "Profile.Settings." + Setting);
        if (writer.Profile.MinimumVersion < new Version(3, 45))
            throw ExpansionSelect.Unsupported(writer.Profile, feature, "Profile.MinimumVersion");
        if (writer.Profile.MaximumExclusive > new Version(4, 0, 0, 0))
            throw ExpansionSelect.Unsupported(writer.Profile, feature, "Profile.MaximumExclusive");
        PortableScalarWriter.WithArgs(node, writer, sql, "AS MATERIALIZED");
        return true;
    }
}
