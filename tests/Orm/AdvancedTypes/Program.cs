using System.Runtime.CompilerServices;

namespace Korda.Orm.AdvancedTypes.Tests;

internal static class Program
{
    private static void Main()
    {
        Check(!RuntimeFeature.IsDynamicCodeSupported);
        Case(nameof(ValueCases.Json), ValueCases.Json);
        Case(nameof(ValueCases.Array), ValueCases.Array);
        Case(nameof(ValueCases.EnumAndDomain), ValueCases.EnumAndDomain);
        Case(nameof(ValueCases.Ranges), ValueCases.Ranges);
        Case(nameof(ValueCases.Precision), ValueCases.Precision);
        Case(nameof(ValueCases.Conversions), ValueCases.Conversions);
        Case(nameof(AdvancedCompilerMetadataTests.JsonPaths), AdvancedCompilerMetadataTests.JsonPaths);
        Case(nameof(AdvancedCompilerMetadataTests.Descriptors), AdvancedCompilerMetadataTests.Descriptors);
        Case(nameof(AdvancedCompilerMetadataTests.LambdaAndDocuments), AdvancedCompilerMetadataTests.LambdaAndDocuments);
        Case(nameof(AdvancedCompilerMetadataTests.ArrayAndRange), AdvancedCompilerMetadataTests.ArrayAndRange);
        Case(nameof(AdvancedCompilerMetadataTests.ArrayCaptureOwnership), AdvancedCompilerMetadataTests.ArrayCaptureOwnership);
        Case(nameof(AdvancedCompilerMetadataTests.FrozenDeclaredParameter), AdvancedCompilerMetadataTests.FrozenDeclaredParameter);
    }

    private static void Case(string name, Action run)
    {
        try { run(); Console.WriteLine($"PASS {name}"); }
        catch (Exception error) { throw new InvalidOperationException($"FAIL {name}", error); }
    }

    internal static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        if (!condition) throw new InvalidOperationException(expression);
    }

    internal static KordaOrmException Reject(string code, Action action)
    {
        try { action(); }
        catch (KordaOrmException error) when (error.Code == code) { return error; }
        throw new InvalidOperationException($"Expected {code}");
    }
}
