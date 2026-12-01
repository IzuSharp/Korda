using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Korda.Orm;

internal static partial class ArrayQueryCases
{
    internal static void VerifyComposite(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyRecordKeys(basis, profiles);
        VerifyCases(basis, profiles, EnumIndexCases(), ["enum.closed-index"], "ClosedEnumIndex");
        VerifyCases(basis, profiles, OptionCases(), ["sequence.closed-options"], "SequenceOptions");
        VerifyCases(basis, profiles, CapturedSequenceCases(), ["sequence.captured-size"], "SizedSequence", ", int SequenceSize");
        VerifyCases(basis, profiles, SequenceCases(), ["sequence.closed"], "ClosedSequence");
        VerifyCases(basis, profiles, DecfloatQueries(), ["value.closed-decfloat"], "ClosedDecfloat");
        VerifyCases(basis, profiles, CompositeCases(), ["composite.closed"], "ClosedComposite");
        VerifyCases(basis, profiles, CompositePathCases(), ["composite.closed-path"], "QualifiedComposite",
            declarations: """var entity = Table.Define(Sql.Name("entity"));""");
        const string source = """
            using Korda.Orm; using Korda.Orm.Execution;
            class CompositeChecks
            {
                int InvalidNumber(OrmSession s) => Sql.Select(Sql.Literal(SqlDecfloat.ValueOf("invalid").IntValue())).First(s);
                int NullNumber(OrmSession s) => Sql.Select(Sql.Literal(SqlDecfloat.OrNull(null)!.IntValue())).First(s);
                bool OpenSnapshot(OrmSession s) => Sql.Select(Sql.Literal(Sql.Composite<int>(Sql.Name("c"),
                    x => x + 1, Sql.CompositeAttribute("x", SqlTypes.Int32)).IsSynthetic)).First(s);
                bool Duplicate(OrmSession s) => Sql.Select(Sql.Literal(Sql.Composite<int>(Sql.Name("c"), static x => x,
                    Sql.CompositeAttribute("x", SqlTypes.Int32), Sql.CompositeAttribute("x", SqlTypes.Text)).IsSynthetic)).First(s);
                int Mismatch(OrmSession s) => Sql.Select(Sql.Literal(Sql.Composite<int>(Sql.Name("c"), static x => x,
                    Sql.CompositeAttribute("x", SqlTypes.Int32)).Constructor(Sql.Literal("wrong")).Arguments.Length)).First(s);
                bool UnknownCarrier(OrmSession s) => Sql.Select(Sql.Literal(Sql.Composite<CompositeChecks>(Sql.Name("c"),
                    static x => x, Sql.CompositeAttribute("x", SqlTypes.Int32)).IsSynthetic)).First(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("CompositeBoundaries.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (!sites.Select(site => site.Diagnostic?.Code).SequenceEqual(["ORMPC008","ORMPC008","ORMPC004","ORMPC008","ORMPC008","ORMPC004"]))
            throw new InvalidDataException("Composite declaration or decimal-float boundaries: " + string.Join(", ", sites.Select(site => site.Diagnostic)));
    }

    private static SqlCompositeAttribute<int> KeyMember => Sql.CompositeAttribute("key", SqlTypes.Int32);
    private static SqlComposite<int> PairType => Sql.Composite<int>(Sql.Name("pg_temp", "orm_pair"), static x => x, KeyMember);
    private static SqlComposite<int> RootType => Sql.Composite<int>(Sql.Name("pg_temp", "orm_root"), static x => x, true, KeyMember);
    private static SqlCompositeHierarchy PairHierarchy => Sql.CompositeHierarchy((PairType, RootType), (RootType, null));

    private static ArrayCase CompositeCase<T>(Func<Query<T>> query, [CallerArgumentExpression(nameof(query))] string source = "") =>
        Case(query, source.Replace(nameof(PairHierarchy), "Sql.CompositeHierarchy((PairType, RootType), (RootType, null))", StringComparison.Ordinal)
            .Replace(nameof(PairType), "Sql.Composite<int>(Sql.Name(\"pg_temp\", \"orm_pair\"), static x => x, KeyMember)", StringComparison.Ordinal)
            .Replace(nameof(RootType), "Sql.Composite<int>(Sql.Name(\"pg_temp\", \"orm_root\"), static x => x, true, KeyMember)", StringComparison.Ordinal)
            .Replace(nameof(KeyMember), "Sql.CompositeAttribute(\"key\", SqlTypes.Int32)", StringComparison.Ordinal));

    private static IEnumerable<ArrayCase> CompositePathCases()
    {
        var entity = Table.Define(Sql.Name("entity"));
        var root = Sql.CompositePath(PairType, entity, entity.Column("record", PairType.Type));
        var member = root.Member(PairType, KeyMember);
        ArrayCase PathCase<T>(Func<Query<T>> query, [CallerArgumentExpression(nameof(query))] string source = "") =>
            CompositeCase(query, source.Replace("member.", "root.Member(PairType, KeyMember).", StringComparison.Ordinal)
                .Replace("root.", "Sql.CompositePath(PairType, entity, entity.Column(\"record\", PairType.Type)).", StringComparison.Ordinal));
        return
        [
            PathCase(() => Sql.Select(member.Field).From(entity)),
            PathCase(() => Sql.Select(Sql.Literal(root.ParentField is null))),
            PathCase(() => Sql.Select(Sql.Literal(member.ParentField!.Declaration.IsSqlUsable))),
            PathCase(() => Sql.Select(Sql.Literal(member.TableField is null))),
            PathCase(() => Sql.Select(Sql.Literal(root.Qualifier.Path is null))),
            PathCase(() => Sql.Select(Sql.Literal(member.Qualifier.Path is null))),
            PathCase(() => Sql.Select(Sql.Literal(root.AsQualifier(PairType).Table is null)))
        ];
    }

    private static IEnumerable<ArrayCase> CompositeCases() =>
    [
        CompositeCase(() => Sql.Select(Sql.Literal(PairType.Descriptor.Id.Value))),
        CompositeCase(() => Sql.Select(Sql.Literal(PairType.IsSqlUsable))),
        CompositeCase(() => Sql.Select(Sql.Literal(RootType.IsSynthetic))),
        CompositeCase(() => Sql.Select(Sql.Literal(PairType.Package is null))),
        CompositeCase(() => Sql.Select(Sql.Literal(PairType.Constructor(Sql.One()).Arguments.Length))),
        CompositeCase(() => Sql.Select(PairType.Member(PairType.Constructor(Sql.Two()).Field, KeyMember))),
        CompositeCase(() => Sql.Select(PairType.Member(PairType.Construct(Sql.One()), KeyMember))),
        CompositeCase(() => Sql.Select(Sql.Literal(PairHierarchy.ParentOf(PairType)!.IsSynthetic))),
        CompositeCase(() => Sql.Select(Sql.Literal(PairHierarchy.SubtypesOf(RootType).Length))),
        CompositeCase(() => Sql.Select(Sql.Literal(PairHierarchy.IsAssignableFrom(RootType, PairType)))),
        CompositeCase(() => Sql.Select(Sql.Literal(PairHierarchy.IsAssignableFrom(PairType, RootType))))
    ];
}
