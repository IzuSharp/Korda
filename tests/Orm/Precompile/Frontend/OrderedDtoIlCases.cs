using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class OrderedDtoIlCases
{
    private static readonly Dictionary<ushort, OpCode> codes = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.FieldType == typeof(OpCode))
        .Select(f => (OpCode)f.GetValue(null)!).ToDictionary(c => unchecked((ushort)c.Value));

    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System;
            using Korda.Orm;
            using Korda.Orm.Execution;
            public sealed record PersonView(int Age);
            public static class IlRows
            {
                public static PersonView Read(OrmSession session, Func<int> age)
                {
                    var people = Table.Define(Sql.Name("people"));
                    var field = people.Column("age", SqlTypes.Int32);
                    return Sql.Select(Sql.Project<PersonView>(field.As("Age"))).From(people)
                        .Where(field.Ge(Sql.Value(age())).And(field.Eq(Sql.Literal(17))))
                        .OrderBy(field.Asc()).First(session);
                }
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("SelectedPath.cs"));
        var original = basis.AddSyntaxTrees(tree).WithOptions(basis.Options.WithOptimizationLevel(OptimizationLevel.Release));
        var catalog = MethodBindingCatalog.Core;
        var checksum = Convert.ToHexStringLower(text.GetChecksum().AsSpan());
        CompiledSitePlan Prove(ImmutableArray<ProfileCandidate> selected)
        {
            var site = FluentFrontend.Analyze(original, tree, tree.FilePath, checksum, SqlPrecompilePolicy.Require,
                selected, catalog.Bindings, catalog.Matches, default).Single();
            return site.Plan ?? throw new InvalidDataException(site.Diagnostic?.ToString());
        }
        var table = Table.Define(Sql.Name("people"));
        var field = table.Column("age", SqlTypes.Int32);
        var ordinary = Sql.Select(Sql.Project<PersonView>(field.As("Age"))).From(table)
            .Where(field.Ge(Sql.Value(31)).And(field.Eq(Sql.Literal(17)))).OrderBy(field.Asc());
        var all = Prove(profiles).Variants.Single().Templates;
        foreach (var profile in profiles)
        {
            var expected = SqlRenderer.Render(ordinary, profile.Profile);
            var actual = all[profile.Name];
            if (actual.Sql != expected.Sql || actual.Parameters is not [{ Ordinal: 0 } parameter] ||
                parameter.Type != SqlTypes.Int32.Descriptor || actual.Result?.Columns is not [{ Alias: "Age" }])
                throw new InvalidDataException("The fused predicate lost a term, a typed input, or its row shape.");
        }
        var plan = Prove([profiles[0]]);
        if (!CompiledSiteEmitter.TryEmit(original, plan, out var replacement, out var miss))
            throw new InvalidDataException("Could not emit the ordered DTO: " + miss);
        var control = Inspect(original);
        var product = Inspect(RewriteVerifier.Apply(original, [replacement]));
        var controls = Instructions(control.GetType("IlRows")!.GetMethod("Read")!)
            .Where(i => i.Target?.DeclaringType?.Assembly.GetName().Name == "Korda.Orm.Language" &&
                i.Target.Name is "Ge" or "Eq" or "And" or "Asc").Select(i => i.Target!).ToHashSet();
        if (controls.Select(m => m.Name).Distinct().Count() != 4)
            throw new InvalidDataException("The original release IL must call all four nested Fluent operations.");

        var pending = new Stack<MethodBase>();
        pending.Push(product.GetType("IlRows")!.GetMethod("Read")!);
        var visited = new HashSet<MethodBase>();
        int guarded = 0;
        while (pending.TryPop(out var method))
        {
            if (!visited.Add(method)) continue;
            var instructions = Instructions(method).ToArray();
            if (method.DeclaringType?.Namespace == "Korda.Orm.Generated" && method.Name == "Run")
            {
                guarded++;
                int guard = Array.FindIndex(instructions, i => i.Target?.DeclaringType == typeof(Korda.Orm.Execution.OrmSession) &&
                    i.Target.Name == "MatchesCompiledProfile");
                // Release IL branches directly to replay for a false profile comparison. Inspect the
                // entire prefix and successful side, including helpers called by the source method.
                if (guard < 0 || guard + 1 >= instructions.Length ||
                    !(instructions[guard + 1].Code == OpCodes.Brfalse || instructions[guard + 1].Code == OpCodes.Brfalse_S))
                    throw new InvalidDataException("Missing the profile dispatch in the emitted IL.");
                int replay = Array.FindIndex(instructions, i => i.Offset == instructions[guard + 1].Branch);
                if (replay <= guard + 2 || instructions[replay - 1].Code != OpCodes.Ret ||
                    !instructions[(guard + 2)..replay].Any(i => i.Target?.Name == "First" &&
                        i.Target.DeclaringType is { IsGenericType: true } t && t.GetGenericTypeDefinition() == typeof(Korda.Orm.Execution.CompiledQuery<,>)) ||
                    !instructions[replay..].Any(i => i.Target?.DeclaringType == typeof(Korda.Orm.Execution.QueryExecutionExtensions) && i.Target.Name == "First"))
                    throw new InvalidDataException("The selected IL did not dispatch and return before ordinary replay.");
                instructions = instructions[..replay];
            }
            foreach (var instruction in instructions)
            {
                if (instruction.Target is not { } callee) continue;
                if (controls.Any(c => c.Module == callee.Module && c.MetadataToken == callee.MetadataToken))
                    throw new InvalidDataException("A nested Fluent operation still executes on the matched path: " + callee.Name);
                if (callee.Module.Assembly == product) pending.Push(callee);
            }
        }
        if (guarded != 1) throw new InvalidDataException("The original caller did not reach the generated dispatch.");
    }

    private sealed record PersonView(int Age);

    private static Assembly Inspect(CSharpCompilation compilation)
    {
        using var stream = new MemoryStream();
        var emitted = compilation.Emit(stream);
        if (!emitted.Success) throw new InvalidDataException(string.Join("\n", emitted.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
        return Assembly.Load(stream.ToArray());
    }

    private sealed record Instruction(int Offset, OpCode Code, int? Branch, MethodBase? Target);

    private static IEnumerable<Instruction> Instructions(MethodBase method)
    {
        var il = method.GetMethodBody()?.GetILAsByteArray() ?? [];
        for (int index = 0; index < il.Length;)
        {
            int offset = index;
            ushort code = il[index++];
            if (code == 0xfe) code = (ushort)(0xfe00 | il[index++]);
            var op = codes[code];
            int bytes = op.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(il, index),
                _ => 4
            };
            int? branch = op.OperandType switch
            {
                OperandType.ShortInlineBrTarget => index + bytes + unchecked((sbyte)il[index]),
                OperandType.InlineBrTarget => index + bytes + BitConverter.ToInt32(il, index),
                _ => null
            };
            // Loading a replay delegate's address does not execute its body on a profile hit.
            var target = op == OpCodes.Call || op == OpCodes.Callvirt || op == OpCodes.Newobj
                ? method.Module.ResolveMethod(BitConverter.ToInt32(il, index), method.DeclaringType?.GetGenericArguments(),
                    method.IsGenericMethod ? method.GetGenericArguments() : null) : null;
            yield return new(offset, op, branch, target);
            index += bytes;
        }
    }
}
