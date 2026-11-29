using System.Collections.Immutable;
using Korda.Orm;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

internal static class FactorySurface
{
    internal static void Check()
    {
        // Compile from the implementation assembly's perspective against the built
        // metadata. None of these internal nodes or factories may bind for an app.
        const string source = """
            using Korda.Orm;
            internal static class FactoryConsumer
            {
                internal static void Build(SqlNode expression, SqlTypeDescriptor descriptor, SqlName tableName)
                {
                    var row = SqlSemanticBuilder.RowValue([expression], [descriptor], [null]);
                    var lambda = SqlSemanticBuilder.SqlLambda([], row, [], descriptor);
                    var aggregate = SqlSemanticBuilder.AggregateCall(default, [lambda], false, null, [], descriptor, null);
                    var select = SqlSemanticBuilder.Select([new ProjectionItem(aggregate, "n", descriptor)],
                        null, [], null, [], null, [], null, [], null, null,
                        new DistinctSpecNode(SelectDistinctKind.All, []), [], null);
                    QueryNode combined = SqlSemanticBuilder.Set(SetOperationKind.UnionAll, select, select, [], null, null, []);
                    DdlCommandNode ddl = SqlSemanticBuilder.DdlCommand(DdlVerb.Drop, DdlObject.Table, tableName,
                        DdlExistence.IfExists, [], default);
                    var operation = new SemanticOperation("test.select", "test.factory", ["projection"],
                        "test.shape", select.Kind);
                }
            }
            """;
        var tree = CSharpSyntaxTree.ParseText(source);
        var runtimeDirectory = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        string[] paths =
        [
            typeof(object).Assembly.Location,
            Path.Combine(runtimeDirectory, "System.Runtime.dll"),
            Path.Combine(runtimeDirectory, "System.Collections.dll"),
            typeof(ImmutableArray<>).Assembly.Location,
            typeof(SqlTypeDescriptor).Assembly.Location,
            Path.Combine(AppContext.BaseDirectory, "Korda.Orm.Language.dll")
        ];
        var references = paths.Select(p => MetadataReference.CreateFromFile(p)).ToArray();
        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary);
        var consumer = CSharpCompilation.Create("Korda.Orm.Compiler", [tree], references, options);
        using var output = new MemoryStream();
        var emit = consumer.Emit(output);
        if (!emit.Success)
            throw new InvalidOperationException(string.Join(Environment.NewLine, emit.Diagnostics));
        var unrelated = consumer.WithAssemblyName("Application");
        if (!unrelated.GetDiagnostics().Any(d => d.Id == "CS0122"))
            throw new InvalidOperationException("Application gained access to an unchecked SQL construction seam.");
    }
}
