using Korda.Orm.Compiler.Catalog;
using Microsoft.CodeAnalysis.CSharp;

internal static class ForeignKeyDegreeCases
{
    internal static void Verify(string directory, CSharpCompilation basis, MethodBindingCatalog catalog) =>
        DegreeSourceCases.Verify(directory, "foreign-key-degrees.json", basis, catalog);
}
