using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.Text;
using System.Text;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class ArrayQueryCases
{
    private static Field<SqlXml> XmlRoot => Sql.XmlElement(Sql.UnquotedName("r"), SqlXml.Type, Sql.One());
    private static SqlType<SqlXml?> XmlNullable => SqlTypes.NullableReference(SqlXml.Type);
    private static Field<string> XmlPath => Sql.Literal("/r");
    private static Field<string> XmlMarkup => Sql.Literal("<r/>");

    private static string ExpandXml(string source) => source
        .Replace(nameof(XmlRoot), "Sql.XmlElement(Sql.UnquotedName(\"r\"), SqlXml.Type, Sql.One())", StringComparison.Ordinal)
        .Replace(nameof(XmlNullable), "SqlTypes.NullableReference(SqlXml.Type)", StringComparison.Ordinal)
        .Replace(nameof(XmlPath), "Sql.Literal(\"/r\")", StringComparison.Ordinal)
        .Replace(nameof(XmlMarkup), "Sql.Literal(\"<r/>\")", StringComparison.Ordinal);

    private static ArrayCase Serialize<T>(Func<Field<T>> field, [CallerArgumentExpression(nameof(field))] string source = "") =>
        Case(() => Sql.Select(Sql.XmlSerializeContent(field(), SqlTypes.Text)),
            "() => Sql.Select(Sql.XmlSerializeContent(" + ExpandXml(source[(source.IndexOf("=>", StringComparison.Ordinal) + 2)..].Trim()) + ", SqlTypes.Text))");

    private static ArrayCase XmlCase<T>(Func<Query<T>> query, [CallerArgumentExpression(nameof(query))] string source = "") =>
        Case(query, ExpandXml(source));

    private static string RuntimeXmlText => "<r/>";
    private static SqlXml RuntimeXml => SqlXml.ValueOf("<r/>");

    internal static void VerifyXml(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        XmlBoundaries(basis, profiles);
        VerifyCases(basis, profiles, SerializedQueries(), ["document.serialized-data", "document.lexical", "document.runtime-value",
            "aggregate.closed-order"], "SerializedAndOrdered");
        VerifyCases(basis, profiles, XmlQueries().Concat(XmlModelQueries()), ["xml.closed"], "SqlXml");
        VerifyCases(basis, profiles, XmlValueQueries(), ["xml.captured-value"], "XmlCapturedValue", ", SqlXml RuntimeXml");
        VerifyCases(basis, profiles, XmlTextQueries(), ["xml.captured-text"], "XmlCapturedText", ", string RuntimeXmlText");
    }

    private static IEnumerable<ArrayCase> SerializedQueries() =>
    [
        XmlCase(() => Sql.Select(Sql.Literal(SqlXml.ValueOf("<r/>").Data))),
        XmlCase(() => Sql.Select(Sql.Literal(SqlXml.ValueOf(null).ToString()))),
        XmlCase(() => Sql.Select(Sql.Literal(SqlXml.OrNull(null) is null))),
        XmlCase(() => Sql.Select(Sql.Literal(SqlXml.ValueOf("<r/>").Equals((object)SqlXml.OrNull("<r/>")!)))),
        XmlCase(() => Sql.Select(Sql.Value(SqlXml.ValueOf("lexical").GetHashCode()))),
        XmlCase(() => Sql.Select(Sql.Literal(SqlGeometry.OrNull(null) is null))),
        XmlCase(() => Sql.Select(Sql.Literal(SqlGeometry.ValueOf("POINT(4 5)").Data))),
        XmlCase(() => Sql.Select(Sql.Literal(SqlGeography.OrNull("POINT(8 9)")!.Data))),
        XmlCase(() => Sql.Select(Sql.Literal(SqlGeography.ValueOf(null).Data))),
        XmlCase(() => Sql.Select(Sql.Literal(SqlDecfloat.OrNull(null) is null))),
        XmlCase(() => Sql.Select(Sql.Literal(SqlDecfloat.ValueOf("1.000E+50").Data))),
        XmlCase(() => Sql.Select(Sql.Rank(new IField[]{ Sql.One() }).OrderBy(Sql.Two().Desc()))),
        XmlCase(() => Sql.Select(Sql.GroupConcat(Sql.One()).OrderBy((IEnumerable<SortField>)[Sql.Two().Asc()]))),
        XmlCase(() => Sql.Select(Sql.GroupConcat(Sql.One(), Sql.Literal("!")))),
        XmlCase(() => Sql.Select(Sql.GroupConcatDistinct(Sql.One()))),
        XmlCase(() => Sql.Select(Sql.GroupConcatDistinct(Sql.One(), Sql.Literal(";")))),
        XmlCase(() => Sql.Select(Sql.JsonArrayAgg(Sql.One()).OrderBy(Sql.Two().Desc()))),
        Serialize(() => Sql.XmlAgg(XmlRoot, XmlNullable).OrderBy((IEnumerable<SortField>)[Sql.One().Asc()]))
    ];

    private static void XmlBoundaries(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using Korda.Orm; using Korda.Orm.Execution;
            class XmlBoundaries
            {
                string Positive(OrmSession s) => Sql.Select(Sql.XmlSerializeContent(Sql.XmlElement("r", SqlXml.Type, Sql.One())
                    .IsDocument().GetXmlDocumentField().AsField(SqlXml.Type), SqlTypes.Text)).First(s);
                string Negative(OrmSession s) => Sql.Select(Sql.XmlSerializeContent(Sql.XmlElement("r", SqlXml.Type, Sql.One())
                    .IsNotDocument().GetXmlDocumentField().AsField(SqlXml.Type), SqlTypes.Text)).First(s);
                int LiteralHash(OrmSession s) => Sql.Select(Sql.Literal(SqlXml.ValueOf("hash").GetHashCode())).First(s);
                string WrongShape(OrmSession s) => Sql.Select(Sql.XmlElement("r", SqlXml.Type, Sql.One()).GetXmlCommentText().AsField(SqlTypes.Text)).First(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("XmlPredicateReceivers.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 4 || sites[0].Plan?.StructuralQuery?.ReceiverOperations.Values.Single() != "model.e14.isdocument.read-field" ||
            sites[1].Plan?.StructuralQuery?.ReceiverOperations.Values.Single() != "model.e14.isnotdocument.read-field" ||
            sites[2].Diagnostic?.Code != "ORMPC004" || sites[3].Diagnostic?.Code != "ORMPC008")
            throw new InvalidDataException("The XML predicates lost their positive/negative model operation or accepted an unrelated XML node.");
    }

    private static IEnumerable<ArrayCase> XmlValueQueries() =>
    [
        XmlCase(() => Sql.Select(Sql.XmlSerializeContent(RuntimeXml, SqlTypes.Text))),
        XmlCase(() => Sql.Select(Sql.XmlSerializeDocument(RuntimeXml, SqlTypes.Text))),
        XmlCase(() => Sql.Select(Sql.One()).Where(Sql.XmlExists(XmlPath).Passing(RuntimeXml))),
        XmlCase(() => Sql.Select(Sql.One()).Where(Sql.XmlExists(XmlPath).PassingByRef(RuntimeXml))),
        XmlCase(() => Sql.Select(Sql.Literal((int)Sql.XmlExists(XmlPath).PassingByValue(RuntimeXml).GetXmlExistsPassingMode()))),
        XmlCase(() => Sql.Select(Sql.XmlQuery(XmlPath).Passing(RuntimeXml))),
        Serialize(() => Sql.XmlQuery(XmlPath).PassingByRef(RuntimeXml))
    ];

    private static IEnumerable<ArrayCase> XmlTextQueries() =>
    [
        Serialize(() => Sql.XmlComment(RuntimeXmlText, SqlXml.Type)),
        Serialize(() => Sql.XmlParseDocument(RuntimeXmlText, SqlXml.Type)),
        Serialize(() => Sql.XmlParseContent(RuntimeXmlText, SqlXml.Type)),
        XmlCase(() => Sql.Select(Sql.XmlExists(RuntimeXmlText).Passing(XmlRoot).GetXmlExistsPath().AsField(SqlTypes.Text))),
        XmlCase(() => Sql.Select(Sql.XmlQuery(RuntimeXmlText).Passing(XmlRoot, XmlNullable).GetXmlQueryPath().AsField(SqlTypes.Text)))
    ];

    private static IEnumerable<ArrayCase> XmlQueries() =>
    [
        Serialize(() => Sql.XmlParseDocument(XmlMarkup, SqlXml.Type)),
        Serialize(() => Sql.XmlParseContent(XmlMarkup, SqlXml.Type)),
        Serialize(() => Sql.XmlComment(Sql.Literal("comment"), SqlXml.Type)),
        Serialize(() => Sql.XmlConcat(SqlXml.Type, XmlRoot, XmlRoot)),
        Serialize(() => Sql.XmlConcat(SqlXml.Type, (IEnumerable<Field<SqlXml>>)[XmlRoot, XmlRoot])),
        Serialize(() => Sql.XmlForest(SqlXml.Type, Sql.One().As("n"))),
        Serialize(() => Sql.XmlForest(SqlXml.Type, (IEnumerable<IField>)[Sql.One().As("n")])),
        Serialize(() => Sql.XmlElement(Sql.UnquotedName("r"), SqlXml.Type, (IEnumerable<IField>)[Sql.One()])),
        Serialize(() => Sql.XmlElement(Sql.UnquotedName("r"), Sql.XmlAttributes(Sql.One().As("n")), SqlXml.Type, Sql.One())),
        Serialize(() => Sql.XmlElement(Sql.UnquotedName("r"), Sql.XmlAttributes((IEnumerable<IField>)[Sql.Two().As("n")]), SqlXml.Type,
            (IEnumerable<IField>)[Sql.One()])),
        Serialize(() => Sql.XmlElement("r", SqlXml.Type, Sql.One())),
        Serialize(() => Sql.XmlElement("r", SqlXml.Type, (IEnumerable<IField>)[Sql.One()])),
        Serialize(() => Sql.XmlElement("r", Sql.XmlAttributes(Sql.One().As("n")), SqlXml.Type, Sql.One())),
        Serialize(() => Sql.XmlElement("r", Sql.XmlAttributes(Sql.One().As("n")), SqlXml.Type, (IEnumerable<IField>)[Sql.One()])),
        Serialize(() => Sql.XmlPi(Sql.UnquotedName("go"), SqlXml.Type, Sql.Literal("next"))),
        Serialize(() => Sql.XmlPi(Sql.UnquotedName("go"), SqlXml.Type, (IField)Sql.One())),
        Serialize(() => Sql.XmlPi("go", SqlXml.Type)),
        Serialize(() => Sql.XmlPi("go", SqlXml.Type, Sql.One())),
        Serialize(() => Sql.XmlAgg(XmlRoot, XmlNullable)),
        Serialize(() => Sql.XmlQuery(XmlPath, XmlRoot, XmlNullable, XmlPassingMode.Default)),
        Serialize(() => Sql.XmlQuery(XmlPath).Passing(XmlRoot, XmlNullable)),
        Serialize(() => Sql.XmlQuery(XmlPath).PassingByRef(XmlRoot, XmlNullable)),
        XmlCase(() => Sql.Select(Sql.XmlSerializeDocument(XmlRoot, SqlTypes.Text))),
        XmlCase(() => Sql.Select(Sql.One()).Where(XmlRoot.IsDocument())),
        XmlCase(() => Sql.Select(Sql.One()).Where(XmlRoot.IsNotDocument())),
        XmlCase(() => Sql.Select(Sql.One()).Where(Sql.XmlExists(XmlPath, XmlRoot, XmlPassingMode.Default))),
        XmlCase(() => Sql.Select(Sql.One()).Where(Sql.XmlExists(XmlPath).Passing(XmlRoot))),
        XmlCase(() => Sql.Select(Sql.One()).Where(Sql.XmlExists(XmlPath).PassingByRef(XmlRoot))),
        XmlCase(() => Sql.Select(Sql.One()).Where(Sql.XmlExists(XmlPath).PassingByValue(XmlRoot)))
    ];

    private static IEnumerable<ArrayCase> XmlModelQueries() =>
    [
        XmlCase(() => Sql.Select(Sql.Literal(Sql.XmlAttributes(Sql.One().As("n")).GetAttributes().Length))),
        Serialize(() => Sql.XmlElement(XmlRoot.GetXmlElementName(), XmlRoot.GetXmlElementAttributes(), SqlXml.Type, Sql.One())),
        XmlCase(() => Sql.Select(Sql.Literal(XmlRoot.GetXmlElementContent().Length))),
        XmlCase(() => Sql.Select(Sql.Literal(Sql.XmlForest(SqlXml.Type, Sql.One().As("n"))
            .WithXmlForestFields(new IField[]{ Sql.Two().As("m") }).GetXmlForestFields().Length))),
        XmlCase(() => Sql.Select(Sql.XmlParseDocument(XmlMarkup, SqlXml.Type).GetXmlParseContent().AsField(SqlTypes.Text))),
        XmlCase(() => Sql.Select(Sql.Literal(Sql.XmlParseContent(XmlMarkup, SqlXml.Type).GetXmlParseIsContent()))),
        Serialize(() => Sql.XmlPi("go", SqlXml.Type).WithXmlPiTarget(Sql.XmlPi("stop", SqlXml.Type).GetXmlPiTarget())),
        XmlCase(() => Sql.Select(Sql.XmlPi("go", SqlXml.Type).WithXmlPiContent(Sql.Two()).GetXmlPiContent()!.AsField(SqlTypes.Int32))),
        XmlCase(() => Sql.Select(Sql.XmlQuery(XmlPath).PassingByRef(XmlRoot, XmlNullable).GetXmlQueryPath().AsField(SqlTypes.Text))),
        Serialize(() => Sql.XmlQuery(XmlPath).Passing(XmlRoot, XmlNullable).GetXmlQueryPassing().AsField(SqlXml.Type)),
        XmlCase(() => Sql.Select(Sql.Literal((int)Sql.XmlQuery(XmlPath).PassingByRef(XmlRoot, XmlNullable).GetXmlQueryPassingMode()))),
        XmlCase(() => Sql.Select(Sql.XmlExists(XmlPath).Passing(XmlRoot).GetXmlExistsPath().AsField(SqlTypes.Text))),
        Serialize(() => Sql.XmlExists(XmlPath).Passing(XmlRoot).GetXmlExistsPassing().AsField(SqlXml.Type)),
        XmlCase(() => Sql.Select(Sql.Literal((int)Sql.XmlExists(XmlPath).PassingByValue(XmlRoot).GetXmlExistsPassingMode()))),
        Serialize(() => Sql.XmlSerializeDocument(XmlRoot, SqlTypes.Text).WithXmlSerializeValue(XmlRoot).GetXmlSerializeValue().AsField(SqlXml.Type)),
        XmlCase(() => Sql.Select(Sql.XmlSerializeDocument(XmlRoot, Sql.XmlSerializeContent(XmlRoot, SqlTypes.Text).GetXmlSerializeType())
            .WithXmlSerializeType(SqlTypes.NullableText))),
        XmlCase(() => Sql.Select(Sql.Literal(Sql.XmlSerializeDocument(XmlRoot, SqlTypes.Text)
            .WithXmlSerializeIsContent(true).GetXmlSerializeIsContent()))),
        XmlCase(() => Sql.Select(Sql.XmlComment(Sql.Literal("first"), SqlXml.Type).WithXmlCommentText(Sql.Literal("second"))
            .GetXmlCommentText().AsField(SqlTypes.Text))),
        Serialize(() => Sql.XmlAgg(XmlRoot, XmlNullable).WithXmlAggField(XmlRoot).GetXmlAggField().AsField(SqlXml.Type)),
        Serialize(() => XmlRoot.IsDocument().WithXmlDocumentField(XmlRoot).GetXmlDocumentField().AsField(SqlXml.Type)),
        Serialize(() => XmlRoot.IsNotDocument().WithXmlDocumentField(XmlRoot).GetXmlDocumentField().AsField(SqlXml.Type))
    ];
}
