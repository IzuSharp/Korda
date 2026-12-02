using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

internal static class ScalarBindingCases
{
    private sealed record Case(string Call, string? Operation, string? Replay, params ArgumentRole[] Roles)
    {
        internal string? LiteralDomain { get; init; }
    }

    internal static void Verify(CSharpCompilation compilation, MethodBindingCatalog catalog)
    {
        const string captured = "Korda.Orm.Compilation.CompiledSqlValues.FromCaptured";
        const string literal = "Korda.Orm.Sql.Literal";
        const ArgumentRole constant = ArgumentRole.StructuralConstant, value = ArgumentRole.RuntimeValue;
        const ArgumentRole child = ArgumentRole.SqlChild;
        Case[] cases = [
            new("Sql.Value(p)", "atom.a02.value", "Korda.Orm.Sql.Value", child),
            new("Sql.Zero()", "atom.a02.zero", "Korda.Orm.Sql.Zero"),
            new("Sql.Two()", "atom.a02.two", "Korda.Orm.Sql.Two"),
            new("Sql.Literal(sbyte.MaxValue)", "atom.a02.literal", literal, constant),
            new("Sql.Value(sbyte.MaxValue)", "atom.a02.value", captured, value),
            new("Sql.Literal(byte.MaxValue)", "atom.a02.literal", literal, constant),
            new("Sql.Value(byte.MaxValue)", "atom.a02.value", captured, value),
            new("Sql.Literal(short.MaxValue)", "atom.a02.literal", literal, constant),
            new("Sql.Value(short.MaxValue)", "atom.a02.value", captured, value),
            new("Sql.Literal(ushort.MaxValue)", "atom.a02.literal", literal, constant),
            new("Sql.Value(ushort.MaxValue)", "atom.a02.value", captured, value),
            new("Sql.Literal(uint.MaxValue)", "atom.a02.literal", literal, constant),
            new("Sql.Value(uint.MaxValue)", "atom.a02.value", captured, value),
            new("Sql.Literal((sbyte?)null)", "atom.a02.literal", literal, constant),
            new("Sql.Value((sbyte?)null)", "atom.a02.value", captured, value),
            new("Sql.Literal((byte?)null)", "atom.a02.literal", literal, constant),
            new("Sql.Value((byte?)null)", "atom.a02.value", captured, value),
            new("Sql.Literal((short?)null)", "atom.a02.literal", literal, constant),
            new("Sql.Value((short?)null)", "atom.a02.value", captured, value),
            new("Sql.Literal((ushort?)null)", "atom.a02.literal", literal, constant),
            new("Sql.Value((ushort?)null)", "atom.a02.value", captured, value),
            new("Sql.Literal((uint?)null)", "atom.a02.literal", literal, constant),
            new("Sql.Value((uint?)null)", "atom.a02.value", captured, value),
            new("Sql.Literal((System.Numerics.BigInteger?)null)", "atom.a02.literal", literal, constant),
            new("Sql.Value((System.Numerics.BigInteger?)null)", "atom.a02.value", captured, value),
            new("Sql.Literal(new System.Numerics.BigInteger(1))", "atom.a02.literal", literal, constant),
            new("Sql.Value(new System.Numerics.BigInteger(1))", "atom.a02.value", captured, value),
            new("Sql.Literal(-3)", "atom.a02.literal", literal, constant),
            new("Sql.Literal(5L)", "atom.a02.literal", literal, constant),
            new("Sql.Literal(true)", "atom.a02.literal", literal, constant),
            new("Sql.Literal(\"text\")", "atom.a02.literal", literal, constant),
            new("Sql.Literal(1.5d)", "atom.a02.literal", literal, constant),
            new("Sql.Literal(3.50m)", "atom.a02.literal", literal, constant),
            new("Sql.Literal<int>(-3)", "atom.a02.literal", literal, constant),
            new("Sql.Literal(type: SqlTypes.Int32, value: -3)", "atom.a02.literal", literal, ArgumentRole.SqlTypeReference, constant),
            new("Sql.Value(i)", "atom.a02.value", captured, value),
            new("Sql.Value<int>(i)", "atom.a02.value", captured, value),
            new("Sql.BitAnd(f, f)", "scalar.bitAnd", "Korda.Orm.Sql.BitAnd", child, child),
            new("Sql.BitOr(right: f, left: f)", "scalar.bitOr", "Korda.Orm.Sql.BitOr", child, child),
            new("Sql.BitXor(f, f)", "scalar.bitXor", "Korda.Orm.Sql.BitXor", child, child),
            new("Sql.Value((long)i)", "atom.a02.value", "Korda.Orm.Compilation.CompiledSqlValues.FromCaptured", value),
            new("Sql.Value(true)", "atom.a02.value", "Korda.Orm.Compilation.CompiledSqlValues.FromCaptured", value),
            new("Sql.Value(i.ToString())", "atom.a02.value", "Korda.Orm.Compilation.CompiledSqlValues.FromCaptured", value),
            new("Sql.Value((double)i)", "atom.a02.value", "Korda.Orm.Compilation.CompiledSqlValues.FromCaptured", value),
            new("Sql.Value((decimal)i)", "atom.a02.value", "Korda.Orm.Compilation.CompiledSqlValues.FromCaptured", value),
            new("Sql.Concat(textField, textField)", "scalar.concat", "Korda.Orm.Sql.Concat", child, child),
            new("Sql.Replace(replacement: \"x\", search: textField, text: \"A\")", "scalar.replace", "Korda.Orm.Sql.Replace", value, child, value),
            new("Sql.Lower(\"v\")", "scalar.lower", "Korda.Orm.Sql.Lower", value),
            new("Sql.LowerNullable((string?)null)", "scalar.lower", "Korda.Orm.Sql.LowerNullable", value),
            new("Sql.Length(textField)", "scalar.charLength", "Korda.Orm.Sql.Length", child),
            new("Sql.CharLength(\"x\")", "scalar.charLength", "Korda.Orm.Sql.CharLength", value),
            new("Sql.Position(search: \"b\", source: textField)", "scalar.position", "Korda.Orm.Sql.Position", value, child),
            new("Sql.Position(\"ab\", \"b\", 1)", "scalar.position", "Korda.Orm.Sql.Position", value, value, value),
            new("textField.Length()", "text.charLength64", "Korda.Orm.TextFields.Length", child),
            new("TextFields.Length(value: textField)", "text.charLength64", "Korda.Orm.TextFields.Length", child),
            new("textField.ToString()", null, null),
            new("Sql.CharLengthNullable((string?)null)", "scalar.charLength", "Korda.Orm.Sql.CharLengthNullable", value),
            new("Sql.Lower(textField)", "scalar.lower", "Korda.Orm.Sql.Lower", child),
            new("Sql.Ltrim(textField)", "scalar.ltrim", "Korda.Orm.Sql.Ltrim", child),
            new("Sql.Ltrim(textField, textField)", "scalar.ltrim", "Korda.Orm.Sql.Ltrim", child, child),
            new("Sql.Replace(textField, textField)", "scalar.replace", "Korda.Orm.Sql.Replace", child, child),
            new("Sql.Replace(textField, textField, textField)", "scalar.replace", "Korda.Orm.Sql.Replace", child, child, child),
            new("Sql.Reverse(textField)", "scalar.reverse", "Korda.Orm.Sql.Reverse", child),
            new("Sql.Rtrim(textField)", "scalar.rtrim", "Korda.Orm.Sql.Rtrim", child),
            new("Sql.Rtrim(textField, textField)", "scalar.rtrim", "Korda.Orm.Sql.Rtrim", child, child),
            new("Sql.Trim(textField)", "scalar.trim", "Korda.Orm.Sql.Trim", child),
            new("Sql.Trim(textField, textField)", "scalar.trim", "Korda.Orm.Sql.Trim", child, child),
            new("Sql.Upper(textField)", "scalar.upper", "Korda.Orm.Sql.Upper", child),
            new("Sql.BitCount(f)", "scalar.bitCount", "Korda.Orm.Sql.BitCount", child),
            new("Sql.BitGet(f, f)", "scalar.bitGet", "Korda.Orm.Sql.BitGet", child, child),
            new("Sql.BitNand(f, f)", "scalar.bitNand", "Korda.Orm.Sql.BitNand", child, child),
            new("Sql.BitNor(f, f)", "scalar.bitNor", "Korda.Orm.Sql.BitNor", child, child),
            new("Sql.BitXNor(f, f)", "scalar.bitXNor", "Korda.Orm.Sql.BitXNor", child, child),
            new("Sql.Shl(f, f)", "scalar.shl", "Korda.Orm.Sql.Shl", child, child),
            new("Sql.Shr(f, f)", "scalar.shr", "Korda.Orm.Sql.Shr", child, child),
            new("Sql.BitNot(f)", "scalar.bitNot", "Korda.Orm.Sql.BitNot", child),
            new("Sql.CubridIncr(f)", "scalar.cubridIncr", "Korda.Orm.Sql.CubridIncr", child),
            new("Sql.CubridDecr(f)", "scalar.cubridDecr", "Korda.Orm.Sql.CubridDecr", child),
            new("Sql.Shl(f, i)", "scalar.shl", "Korda.Orm.Sql.Shl", child, value),
            new("Sql.Shr(i, f)", "scalar.shr", "Korda.Orm.Sql.Shr", value, child),
            new("i.CompareTo(1)", null, null),
            new("Sql.BitAnd(i, f)", "scalar.bitAnd", "Korda.Orm.Sql.BitAnd", value, child),
            new("Sql.BitXor(f, i)", "scalar.bitXor", "Korda.Orm.Sql.BitXor", child, value),
            new("Sql.BitNotNullable((int?)i)", "scalar.bitNot", "Korda.Orm.Sql.BitNotNullable", value),
            new("f.Add(f)", "arithmetic.add", "Korda.Orm.NumericFields.Add", child, child),
            new("NumericFields.Add(right: i, left: f)", "arithmetic.add", "Korda.Orm.NumericFields.Add", value, child),
            new("f.Subtract(i)", "arithmetic.subtract", "Korda.Orm.NumericFields.Subtract", child, value),
            new("NumericFields.Subtract(f, f)", "arithmetic.subtract", "Korda.Orm.NumericFields.Subtract", child, child),
            new("f.Multiply(f)", "arithmetic.multiply", "Korda.Orm.NumericFields.Multiply", child, child),
            new("NumericFields.Multiply(f, i)", "arithmetic.multiply", "Korda.Orm.NumericFields.Multiply", child, value),
            new("f.Add(p)", "arithmetic.add", "Korda.Orm.NumericFields.Add", child, child),
            new("NumericFields.Add(right: p, left: f)", "arithmetic.add", "Korda.Orm.NumericFields.Add", child, child),
            new("f.Subtract((int?)i)", "arithmetic.subtract", "Korda.Orm.NumericFields.Subtract", child, value),
            new("Sql.Literal((short)i)", "atom.a02.literal", literal, constant),
            new("Sql.Literal(i, f)", "atom.a02.literal", literal, constant, child) { LiteralDomain = "literal.descriptor" },
            new("Sql.Value(SqlTypes.Int32)", "atom.a02.domainValue", "Korda.Orm.Sql.Value", ArgumentRole.SqlTypeReference),
        ];
        var methods = cases.Select((c, index) => $"object Case{index}(int i, Field<int> f, Param<int> p, Field<string> textField) => {c.Call};");
        var tree = CSharpSyntaxTree.ParseText("using Korda.Orm; class Scalars {\n" + string.Join("\n", methods) + "\n}");
        var input = compilation.AddSyntaxTrees(tree);
        var errors = input.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length > 0) throw new Exception(string.Join("\n", errors.AsEnumerable()));
        var model = input.GetSemanticModel(tree);
        var declarations = tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>();
        foreach (var (sample, method) in cases.Zip(declarations))
        {
            var call = (IInvocationOperation)model.GetOperation(method.ExpressionBody!.Expression)!;
            var row = catalog.Bindings.SingleOrDefault(b => catalog.Matches(call.TargetMethod, b));
            if (row?.OperationId != sample.Operation || row?.ReplayRecipeId != sample.Replay)
                throw new Exception($"Wrong binding for {sample.Call}: {row?.OperationId} / {row?.ReplayRecipeId}");
            if (row is null) continue;
            var roles = call.Arguments.Select(a => row.ParameterRoles[a.Parameter!.Ordinal]);
            if (!roles.Select(r => r.Role).SequenceEqual(sample.Roles) ||
                roles.Any(r => r.Role == constant && r.StaticDomain?.Value != (sample.LiteralDomain ?? row.ResultRuleId)))
                throw new Exception($"Wrong operand roles in C# evaluation order for {sample.Call}");
        }
    }
}
