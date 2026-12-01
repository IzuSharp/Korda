using System.Text.Json;
using Korda.Orm;
using Korda.Orm.Compiler.Catalog;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static class IntegerCaptureCases
{
    internal static void VerifySource(JsonElement corpus, CSharpCompilation compilation, MethodBindingCatalog catalog)
    {
        var cases = corpus.GetProperty("Cases").EnumerateArray().ToArray();
        var methods = cases.Select((sample, i) => $"long Case{i}(int left, int right, OrmSession session) => {sample.GetProperty("Source").GetString()};");
        var tree = CSharpSyntaxTree.ParseText("using Korda.Orm; using Korda.Orm.Execution; class Examples {\n" + string.Join("\n", methods) + "\n}");
        var model = compilation.AddSyntaxTrees(tree).GetSemanticModel(tree);
        var declarations = tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>();
        foreach (var (sample, method) in cases.Zip(declarations))
        {
            var operations = method.DescendantNodes().OfType<InvocationExpressionSyntax>().Select(call =>
            {
                var symbol = model.GetSymbolInfo(call).Symbol as IMethodSymbol ?? throw new Exception($"Unresolved corpus call {call}");
                return catalog.Bindings.Single(binding => catalog.Matches(symbol, binding)).OperationId;
            });
            string[] expected = ["execution.first", "select.projection", sample.GetProperty("Operation").GetString()!, "atom.a02.value", "atom.a02.value"];
            if (!operations.Order(StringComparer.Ordinal).SequenceEqual(expected.Order(StringComparer.Ordinal)))
                throw new Exception($"Unexpected public operations in {method.ExpressionBody}");
        }
    }

    internal static void Verify(JsonElement corpus, string profileName, SqlProfile profile)
    {
        var left = Sql.Value(corpus.GetProperty("Left").GetInt32());
        var right = Sql.Value<int>(corpus.GetProperty("Right").GetInt32());
        SlotId[] slots = [SqlRenderer.Render(Sql.Select(left), profile).Parameters.Single().Slot,
                          SqlRenderer.Render(Sql.Select(right), profile).Parameters.Single().Slot];
        if (slots[0] == slots[1]) throw new Exception("Independent captures shared a logical slot");
        foreach (var sample in corpus.GetProperty("Cases").EnumerateArray())
        {
            switch (sample.GetProperty("Operation").GetString())
            {
                case "scalar.bitXor": Check(Sql.Select(Sql.BitXor(left, right)), sample); break;
                case "arithmetic.subtract": Check(Sql.Select(left.Subtract(right)), sample); break;
                default: throw new Exception("Unrecognized scalar corpus operation");
            }
        }

        void Check<T>(Query<T> query, JsonElement sample)
        {
            var template = SqlRenderer.RenderAndBind(query, profile).Template;
            var expected = sample.GetProperty("Profiles").GetProperty(profileName);
            var operands = expected.GetProperty("Operands").EnumerateArray().Select(i => slots[i.GetInt32()]);
            var column = template.Result.Columns.Single();
            string? conversion = (profile.Family, sample.GetProperty("Operation").GetString()) switch
            {
                (DatabaseFamily.MySql or DatabaseFamily.MariaDb, "scalar.bitXor") => "cast.int32.checked",
                (DatabaseFamily.MariaDb, "arithmetic.subtract") => "mariadb.arithmetic.int64",
                _ => null
            };
            if (template.Sql != expected.GetProperty("Sql").GetString() ||
                !template.Parameters.Select(p => p.Slot).SequenceEqual(operands) ||
                template.Parameters.Any(p => p.Type != SqlTypes.Int32.Descriptor || p.ElementIndex != -1) ||
                !template.ListParameters.IsEmpty || column.Alias != "Value1" ||
                column.ConversionId != conversion ||
                column.Type.Nullability != SqlNullability.NonNull || column.Type.Id.Value != sample.GetProperty("ResultType").GetString())
                throw new Exception($"{profileName}: wrong scalar SQL, slot order or result shape for {template.Sql}");
        }
    }
}
