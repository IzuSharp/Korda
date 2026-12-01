using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class BooleanPredicateCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string left = "Sql.Condition((bool?)true)";
        var constant = Sql.Condition((bool?)true);
        var nullable = Sql.Value((bool?)null);
        var required = Sql.Value(false);
        var unknown = Sql.Unknown();
        var cases = new List<(string Source, Condition Runtime)>();
        cases.Add(("Sql.Exists(Sql.Select(Sql.RowField(Sql.Row(new IField[] { Sql.Value(7), Sql.Literal((int?)null) }))))",
            Sql.Exists(Sql.Select(Sql.RowField(Sql.Row(new IField[] { Sql.Value(7), Sql.Literal((int?)null) }))))));
        cases.Add(("Sql.NotExists(Sql.Select(Sql.RowField(Sql.Row(new IField[] { Sql.Literal(1) })).As(\"pair\")).Where(Sql.False()))",
            Sql.NotExists(Sql.Select(Sql.RowField(Sql.Row(new IField[] { Sql.Literal(1) })).As("pair")).Where(Sql.False()))));
        void Binary(string name, Func<Condition,Condition,Condition> cc, Func<Condition,Field<bool>,Condition> cb,
            Func<Condition,Field<bool?>,Condition> cn)
        {
            cases.Add(($"{left}.{name}(Sql.Unknown())", cc(constant, unknown)));
            cases.Add(($"{left}.{name}(Sql.Value(false))", cb(constant, required)));
            cases.Add(($"{left}.{name}(Sql.Value((bool?)null))", cn(constant, nullable)));
        }
        Binary("And", (l,r) => l.And(r), (l,r) => l.And(r), (l,r) => l.And(r));
        Binary("AndNot", (l,r) => l.AndNot(r), (l,r) => l.AndNot(r), (l,r) => l.AndNot(r));
        Binary("Or", (l,r) => l.Or(r), (l,r) => l.Or(r), (l,r) => l.Or(r));
        Binary("OrNot", (l,r) => l.OrNot(r), (l,r) => l.OrNot(r), (l,r) => l.OrNot(r));
        Binary("Xor", (l,r) => l.Xor(r), (l,r) => l.Xor(r), (l,r) => l.Xor(r));
        Binary("XorNot", (l,r) => l.XorNot(r), (l,r) => l.XorNot(r), (l,r) => l.XorNot(r));
        cases.Add(("Sql.And()", Sql.And()));
        cases.Add(("Sql.Or()", Sql.Or()));
        cases.Add(("Sql.Xor()", Sql.Xor()));
        cases.Add(("Sql.And(Sql.Unknown())", Sql.And(unknown)));
        cases.Add(($"Sql.Or({left}, Sql.Unknown(), Sql.False())", Sql.Or(constant, unknown, Sql.False())));
        cases.Add(($"Sql.Xor(Sql.NoCondition(), {left}, Sql.False())", Sql.Xor(Sql.NoCondition(), constant, Sql.False())));
        foreach (ConditionOperator connective in Enum.GetValues<ConditionOperator>())
            cases.Add(($"Sql.Condition(ConditionOperator.{connective}, Sql.True(), {left}, Sql.Unknown())",
                Sql.Condition(connective, Sql.True(), constant, unknown)));
        cases.Add(("Sql.And(new Condition[] { })", Sql.And(new Condition[] { })));
        cases.Add(("Sql.Or(new Condition[] { Sql.Unknown() })", Sql.Or(new[] { Sql.Unknown() })));
        cases.Add(($"Sql.Xor(new[] {{ {left}, Sql.False(), Sql.True() }})", Sql.Xor(new[] { constant, Sql.False(), Sql.True() })));
        cases.Add(("Sql.Condition(conditions: (System.Collections.Generic.IEnumerable<Condition>)new[] { Sql.True(), Sql.Unknown() }, operation: ConditionOperator.Or)",
            Sql.Condition(conditions: (IEnumerable<Condition>)new[] { Sql.True(), Sql.Unknown() }, operation: ConditionOperator.Or)));
        cases.Add(($"Sql.Field({left}).GetCondition()", Sql.Field(constant).GetCondition()));
        cases.Add(("Sql.Value((bool?)null).WithCondition(Sql.True()).GetCondition()", nullable.WithCondition(Sql.True()).GetCondition()));
        cases.Add(($"({left}).Not().GetNotCondition()", constant.Not().GetNotCondition()));
        cases.Add(($"({left}).WithBooleanField(Sql.Value(true))", constant.WithBooleanField(Sql.Value(true))));
        cases.Add(($"({left}).WithBooleanField(Sql.Value((bool?)null))", constant.WithBooleanField(nullable)));
        cases.Add(($"({left}).Not().WithNotCondition(Sql.Unknown())", constant.Not().WithNotCondition(unknown)));
        cases.Add(($"({left}).Not().WithNotField(Sql.Value(false))", constant.Not().WithNotField(required)));
        cases.Add(($"({left}).Not().WithNotField(Sql.Value((bool?)null))", constant.Not().WithNotField(nullable)));
        cases.Add(($"({left}).AddConditions()", constant.AddConditions()));
        cases.Add(($"({left}).AddConditions(Sql.False(), Sql.Unknown())", constant.AddConditions(Sql.False(), unknown)));
        cases.Add(("Sql.NoCondition().AddConditions(ConditionOperator.Or, Sql.False(), Sql.True())",
            Sql.NoCondition().AddConditions(ConditionOperator.Or, Sql.False(), Sql.True())));
        cases.Add(($"({left}).AddConditions((System.Collections.Generic.IEnumerable<Condition>)new[] {{ Sql.Unknown() }})",
            constant.AddConditions((IEnumerable<Condition>)new[] { unknown })));
        cases.Add(($"ConditionOperations.AddConditions(added: (System.Collections.Generic.IEnumerable<Condition>)new[] {{ Sql.False(), Sql.Unknown() }}, op: ConditionOperator.Xor, left: {left})",
            ConditionOperations.AddConditions(added: (IEnumerable<Condition>)new[] { Sql.False(), unknown }, op: ConditionOperator.Xor, left: constant)));
        cases.Add(("Sql.NoCondition()", Sql.NoCondition()));
        cases.Add(("Sql.Condition(Sql.Not(Sql.Value(false)))", Sql.Condition(Sql.Not(required))));
        cases.Add(("Sql.Condition(Sql.Not(Sql.Value((bool?)null)))", Sql.Condition(Sql.Not(nullable))));
        cases.Add(("Sql.Value(false).IsTrue()", required.IsTrue()));
        cases.Add(("Sql.Literal((bool?)null).IsFalse()", Sql.Literal((bool?)null).IsFalse()));
        cases.Add(("Sql.Value(1).IsTrue()", Sql.Value(1).IsTrue()));
        cases.Add(("Sql.Value(0L).IsFalse()", Sql.Value(0L).IsFalse()));
        cases.Add(("Sql.Value((short?)null).IsTrue()", Sql.Value((short?)null).IsTrue()));
        cases.Add(("Sql.Value(\"yes\").IsTrue()", Sql.Value("yes").IsTrue()));
        cases.Add(("Sql.Value(\"{}\",SqlTypes.Text).IsJson()", Sql.Value("{}", SqlTypes.Text).IsJson()));
        cases.Add(("Sql.Value<string?>((string?)null).IsNotJson()", Sql.Value<string?>((string?)null).IsNotJson()));
        cases.Add(("Sql.Value(\"{}\",SqlTypes.Text).IsNotJson().WithIsJsonField(Sql.Value(\"bad\",SqlTypes.Text))",
            Sql.Value("{}", SqlTypes.Text).IsNotJson().WithIsJsonField(Sql.Value("bad", SqlTypes.Text))));
        cases.Add(("Sql.Value(\"[1]\",SqlTypes.Text).IsNotJson().GetIsJsonField().AsField(SqlTypes.Text).IsJson()",
            Sql.Value("[1]", SqlTypes.Text).IsNotJson().GetIsJsonField().AsField(SqlTypes.Text).IsJson()));
        cases.Add(("Sql.Literal(Sql.Json(null).JsonData(),SqlTypes.Text).IsJson()",
            Sql.Literal(Sql.Json(null).JsonData(), SqlTypes.Text).IsJson()));
        cases.Add(("Sql.Literal(Sql.Jsonb(\" [ 1, 2 ] \").JsonData(),SqlTypes.Text).IsJson()",
            Sql.Literal(Sql.Jsonb(" [ 1, 2 ] ").JsonData(), SqlTypes.Text).IsJson()));
        cases.Add(("Sql.Literal(Sql.JsonOrNull(\"{}\")!.Value.JsonData(),SqlTypes.Text).IsNotJson()",
            Sql.Literal(Sql.JsonOrNull("{}")!.Value.JsonData(), SqlTypes.Text).IsNotJson()));
        cases.Add(("Sql.Literal(Sql.JsonbOrNull(\"null\")!.Value.JsonData(),SqlTypes.Text).IsNotJson()",
            Sql.Literal(Sql.JsonbOrNull("null")!.Value.JsonData(), SqlTypes.Text).IsNotJson()));
        foreach (ConditionOperator op in Enum.GetValues<ConditionOperator>())
            cases.Add(($"ConditionOperator.{op}.Identity()", op.Identity()));
        cases.Add(("Sql.Condition(Sql.Condition(Sql.Value(true)).GetBooleanField().AsField(SqlTypes.Boolean))",
            Sql.Condition(Sql.Condition(Sql.Value(true)).GetBooleanField().AsField(SqlTypes.Boolean))));
        cases.Add(("Sql.Condition(Sql.Condition(Sql.Value((bool?)null)).Not().GetNotField().AsField(type: SqlTypes.NullableBoolean))",
            Sql.Condition(Sql.Condition(Sql.Value((bool?)null)).Not().GetNotField().AsField(SqlTypes.NullableBoolean))));
        cases.Add(("SqlFieldOperand.From(Sql.Value((short)7)).AsField(SqlTypes.Int16).IsTrue()",
            SqlFieldOperand.From(Sql.Value((short)7)).AsField(SqlTypes.Int16).IsTrue()));
        cases.Add(("SqlFieldOperand.From(Sql.One()).AsField(SqlTypes.Int32).IsFalse()",
            SqlFieldOperand.From(Sql.One()).AsField(SqlTypes.Int32).IsFalse()));
        cases.Add(("SqlFieldOperand.From(Sql.Value(\"hello\",SqlTypes.Text)).AsField(SqlTypes.Text).IsTrue()",
            SqlFieldOperand.From(Sql.Value("hello", SqlTypes.Text)).AsField(SqlTypes.Text).IsTrue()));
        foreach (ConditionOperator connective in Enum.GetValues<ConditionOperator>())
        {
            cases.Add(($"Sql.Literal(ConditionOperator.{connective}.ToSql(), SqlTypes.Text).IsTrue()",
                Sql.Literal(connective.ToSql(), SqlTypes.Text).IsTrue()));
            cases.Add(($"Sql.Literal<string>(OperatorMetadata.ToKeyword(op: ConditionOperator.{connective}).Text).IsTrue()",
                Sql.Literal<string>(connective.ToKeyword().Text).IsTrue()));
        }
        const string map = "System.Collections.Generic.KeyValuePair";
        cases.Add(($"Sql.Condition(new {map}<Field<int>,int>[] {{}})", Sql.Condition(Array.Empty<KeyValuePair<Field<int>,int>>())));
        cases.Add(($"Sql.Condition(new {map}<Field<int>,int>[] {{ new(value: 7, key: Sql.One()) }})",
            Sql.Condition(new KeyValuePair<Field<int>,int>[] { new(value: 7, key: Sql.One()) })));
        cases.Add(($"Sql.Condition(new[] {{ {map}.Create(Sql.Value(3), 3), new {map}<Field<int>,int>(value: 7, key: Sql.One()) }})",
            Sql.Condition(new[] { KeyValuePair.Create(Sql.Value(3), 3), KeyValuePair.Create(Sql.One(), 7) })));
        cases.Add(($"Sql.Condition(new[] {{ {map}.Create(Sql.Value<string>(\"text\"), (string)null!) }})",
            Sql.Condition(new[] { KeyValuePair.Create(Sql.Value<string>("text"), (string)null!) })));
        const string nested = "Sql.Select(Sql.Value(23)).Where(Sql.Condition((bool?)true))";
        var filtered = Sql.Select(Sql.Value(23)).Where(Sql.Condition((bool?)true));
        cases.Add(($"Sql.Exists({nested})", Sql.Exists(filtered)));
        cases.Add(($"Sql.NotExists({nested})", Sql.NotExists(filtered)));
        cases.Add(($"Sql.Unique({nested})", Sql.Unique(filtered)));
        cases.Add(($"Sql.NotUnique({nested})", Sql.NotUnique(filtered)));
        cases.Add(($"Sql.Unknown().AndExists({nested})", unknown.AndExists(filtered)));
        cases.Add(($"Sql.Unknown().AndNotExists({nested})", unknown.AndNotExists(filtered)));
        cases.Add(($"Sql.Unknown().OrExists({nested})", unknown.OrExists(filtered)));
        cases.Add(($"Sql.Unknown().OrNotExists({nested})", unknown.OrNotExists(filtered)));
        cases.Add(($"Sql.Unknown().XorExists({nested})", unknown.XorExists(filtered)));
        cases.Add(($"Sql.Unknown().XorNotExists({nested})", unknown.XorNotExists(filtered)));
        cases.Add(("Sql.Exists(Sql.Select(Sql.Value((uint?)null)).Where(Sql.False()))",
            Sql.Exists(Sql.Select(Sql.Value((uint?)null)).Where(Sql.False()))));
        var equalRecord = Sql.NoCondition().And(Sql.Value(3).Eq(3)).And(Sql.Literal((short)4).Eq((short)4));
        cases.Add(("Sql.Condition(row, Sql.Value(3), Sql.Literal((short)4))", equalRecord));
        cases.Add(("Sql.Condition(fields: new IField[] { Sql.Value(3), Sql.Literal((short)4) }, record: row)", equalRecord));
        cases.Add(("Sql.Condition(row, Sql.Value(3L).Cast(SqlTypes.Int32), Sql.Literal(4L).Cast(SqlTypes.Int16))",
            Sql.NoCondition().And(Sql.Value(3L).Cast(SqlTypes.Int32).Eq(3)).And(Sql.Literal(4L).Cast(SqlTypes.Int16).Eq((short)4))));
        var methods = cases.Select((c,i) => $"object Q{i}(OrmSession s, DynamicRecord row) => Sql.Select(Sql.Field({c.Source})).First(s);");
        const string dynamicSites = """
            object Dynamic(OrmSession s, Condition[] list) => Sql.Select(Sql.Field(Sql.And(list))).First(s);
            object DynamicOperator(OrmSession s, ConditionOperator op) => Sql.Select(Sql.Field(Sql.Condition(op, Sql.True()))).First(s);
            object Iterable(OrmSession s, System.Collections.Generic.IEnumerable<Condition> list) =>
                Sql.Select(Sql.Field(Sql.Condition(ConditionOperator.And, list))).First(s);
            object WrongSource(OrmSession s) => Sql.Select(Sql.Field(Sql.True().WithBooleanField(Sql.Value(false)))).First(s);
            object NotMissing(OrmSession s) => Sql.Select(Sql.Field(Sql.True().GetNotCondition())).First(s);
            object Escaped(OrmSession s, Query<int> q) => Sql.Select(Sql.Field(Sql.Exists(q))).First(s);
            object DynamicIdentity(OrmSession s, ConditionOperator op) => Sql.Select(Sql.Field(op.Identity())).First(s);
            object InvalidIdentity(OrmSession s) => Sql.Select(Sql.Field(((ConditionOperator)9).Identity())).First(s);
            object BadWitness(OrmSession s) => Sql.Select(SqlFieldOperand.From(Sql.One()).AsField(SqlTypes.Int64)).First(s);
            object InvalidGetter(OrmSession s) => Sql.Select(Sql.True().GetBooleanField().AsField(SqlTypes.Boolean)).First(s);
            object UnprovedWitness(OrmSession s, object value) => Sql.Select(SqlFieldOperand.From((IField)value).AsField(SqlTypes.Int32)).First(s);
            object EscapedWitness(OrmSession s, SqlFieldOperand operand) => Sql.Select(operand.AsField(SqlTypes.Boolean)).First(s);
            object DynamicSpelling(OrmSession s, ConditionOperator op) => Sql.Select(Sql.Literal(op.ToSql())).First(s);
            object InvalidKeyword(OrmSession s) => Sql.Select(Sql.Literal(((ConditionOperator)9).ToKeyword().Text)).First(s);
            object EscapedToken(OrmSession s, SqlKeyword token) => Sql.Select(Sql.Literal(token.Text)).First(s);
            object DynamicMap(OrmSession s, System.Collections.Generic.KeyValuePair<Field<int>,int>[] data) =>
                Sql.Select(Sql.Field(Sql.Condition(data))).First(s);
            object UnknownEntry(OrmSession s, System.Collections.Generic.KeyValuePair<Field<int>,int> pair) =>
                Sql.Select(Sql.Field(Sql.Condition(new[] { pair }))).First(s);
            object NullableCell(OrmSession s, DynamicRecord row) => Sql.Select(Sql.Field(Sql.Condition(row, Sql.Value((int?)3)))).First(s);
            object EscapedFields(OrmSession s, DynamicRecord row, IField[] fields) => Sql.Select(Sql.Field(Sql.Condition(row, fields))).First(s);
            object UnprovedCell(OrmSession s, DynamicRecord row) => Sql.Select(Sql.Field(Sql.Condition(row, Sql.One().Add(Sql.One())))).First(s);
            object InvalidOperator(OrmSession s) => Sql.Select(Sql.Field(Sql.Condition((ConditionOperator)77))).First(s);
            object NonScalarDynamicCell(OrmSession s) => Sql.Select(Sql.Field(Sql.Exists(Sql.SelectDynamic(Sql.RowField(Sql.Row(new IField[] { Sql.One() })))))).First(s);
            object WrongJsonOperand(OrmSession s) => Sql.Select(Sql.Field(Sql.One().IsJson())).First(s);
            object WrongJsonGetter(OrmSession s) => Sql.Select(Sql.True().GetIsJsonField().AsField(SqlTypes.Text)).First(s);
            object WrongJsonRebuild(OrmSession s) => Sql.Select(Sql.Field(Sql.True().WithIsJsonField(Sql.Value("[]")))).First(s);
            object RuntimeJson(OrmSession s, string text) => Sql.Select(Sql.Literal(Sql.Json(text).JsonData())).First(s);
            object MalformedJson(OrmSession s) => Sql.Select(Sql.Literal(Sql.Json("{").JsonData())).First(s);
            object NullUnwrap(OrmSession s) => Sql.Select(Sql.Literal(Sql.JsonbOrNull(null)!.Value.JsonData())).First(s);
            object OpaqueRowCells(OrmSession s, IField[] fields) => Sql.Select(Sql.Field(Sql.Exists(Sql.Select(Sql.RowField(Sql.Row(fields)))))).First(s);
            """;
        var text = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class C {" + string.Join("\n", methods) + dynamicSites + "}",
            Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "Booleans.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (!sites.Skip(cases.Count).Select(result => result.Diagnostic?.Code).SequenceEqual(["ORMPC004", "ORMPC004", "ORMPC004", "ORMPC008", "ORMPC008", "ORMPC003", "ORMPC004", "ORMPC008", "ORMPC008", "ORMPC008", "ORMPC003", "ORMPC003", "ORMPC004", "ORMPC008", "ORMPC004", "ORMPC004", "ORMPC004", "ORMPC004", "ORMPC004", "ORMPC012", "ORMPC008", "ORMPC008", "ORMPC012", "ORMPC008", "ORMPC008", "ORMPC004", "ORMPC008", "ORMPC008", "ORMPC004"]))
            throw new InvalidOperationException("Dynamic condition arrays and unproved connectives must retain their own diagnostics.");
        if (sites.Length != cases.Count + 29) throw new InvalidOperationException("Boolean projection sites changed.");
        foreach (var (site, expected) in sites.Zip(cases))
        {
            var plan = site.Plan ?? throw new InvalidOperationException(expected.Source + ": " + site.Diagnostic?.Message);
            foreach (var profile in profiles)
            {
                var runtime = SqlRenderer.Render(Sql.Select(Sql.Field(expected.Runtime)), profile.Profile);
                var frozen = plan.Variants.Single().Templates[profile.Name];
                if (runtime.Id != frozen.TemplateId || runtime.Sql != frozen.Sql ||
                    !frozen.Parameters.Select(p => p.Type).SequenceEqual(runtime.Parameters.Select(p => p.Type)))
                    throw new InvalidOperationException("Boolean SQL or parameter type changed on " + profile.Name + " for " + expected.Source);
            }
        }
    }
}
