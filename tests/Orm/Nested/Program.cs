using System.Runtime.CompilerServices;
using Korda.Orm;

internal static class Program
{
    private static void Main()
    {
        Check(!RuntimeFeature.IsDynamicCodeSupported, "Nested consumer must execute natively.");
        CollectionDecoderTests.Run();
        DynamicRecordTests.Run();
        OrdinalLayoutTests.Run();
        EncodingTests.Run();
        BudgetTests.Run();
        NestedCompilerMetadataTests.Run();
    }

    internal static void Check(bool condition, string detail)
    {
        if (!condition) throw new InvalidOperationException(detail);
    }

    internal static void Reject(string code, Action action)
    {
        try { action(); }
        catch (KordaOrmException ex) when (ex.Code == code) { return; }
        throw new InvalidOperationException("Expected " + code);
    }
}
