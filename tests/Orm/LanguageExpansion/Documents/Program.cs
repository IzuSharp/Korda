using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compilation;

if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Expected Native AOT.");
if (args is ["--mysql-json-value", var mysqlDirectory])
{
    Directory.CreateDirectory(mysqlDirectory);
    var profile = new SqlProfile(DatabaseFamily.MySql, new(8,4), new(8,5),
        PlaceholderStyle.Named, ImmutableDictionary<string,string>.Empty);
    OrderedJsonArrayCases.Run(mysqlDirectory, profile);
    MySqlJsonValueCases.Run(mysqlDirectory);
    MySqlDocumentPathCases.Run(mysqlDirectory, DatabaseFamily.MySql);
    MySqlTemporalPrecisionCases.Run(mysqlDirectory, DatabaseFamily.MySql);
    MySqlJsonQueryTemporalCases.Run(mysqlDirectory, DatabaseFamily.MySql);
    return;
}
if (args is ["--maria-json", var directory])
{
    Directory.CreateDirectory(directory);
    MySqlDocumentPathCases.Run(directory, DatabaseFamily.MariaDb);
    var profile = new SqlProfile(DatabaseFamily.MariaDb, new(11,8), new(11,9),
        PlaceholderStyle.Named, ImmutableDictionary<string,string>.Empty);
    OrderedJsonArrayCases.Run(directory, profile);
    MariaJsonCases.Run(directory, profile);
    MySqlTemporalPrecisionCases.Run(directory, DatabaseFamily.MariaDb);
    MySqlJsonQueryTemporalCases.Run(directory, DatabaseFamily.MariaDb);
    return;
}
var pg = new SqlProfile(DatabaseFamily.PostgreSql, new(18,0), new(19,0), PlaceholderStyle.Numbered, ImmutableDictionary<string,string>.Empty);
var sqlite = pg with { Family = DatabaseFamily.Sqlite };
var write = new TestWriter(pg);
var field = Sql.Literal(1, SqlTypes.Int32);
var declared = new SqlFunctionSignature<int>(new(["typed schema", "measure"]), SqlTypes.Int32, "fixture.measure",
    RoutineVolatility.StablePerStatement, SqlTypes.Int32.Descriptor);
var native = new DialectCapabilitySet("source", "rules", pg,
    [new("function.aggregate-distinct", "fixture.measure", SqlCapabilityState.Native, [], null, ExpansionPhase.None, null, [], CommandTransportRequirement.Any),
     new("function.scalar", "fixture.measure", SqlCapabilityState.Native, [], null, ExpansionPhase.None, null, [], CommandTransportRequirement.Any)]);
var udf = Sql.Function(declared, field);
NamedFunctionWriter.Write((NamedFunctionNode)udf.Node, native, write);
Check(write.Take() == "\"typed schema\".\"measure\"(1)", "quoted scalar function SQL");
var distinct = Sql.AggregateDistinct(declared, field);
QueryValidator.Validate(Sql.Select(distinct).Node);
NamedFunctionWriter.Write((NamedFunctionNode)distinct.Node, native, write);
Check(write.Take() == "\"typed schema\".\"measure\"(DISTINCT 1)", "native DISTINCT aggregate SQL");
Reject("KORM-TYPE-003", () => Sql.Function(declared, Sql.Literal("1", SqlTypes.Text)));
Reject("KORM-DIALECT-001", () => NamedFunctionWriter.Write((NamedFunctionNode)udf.Node, new DialectCapabilitySet("source", "rules", pg, []), write));

var array = Sql.ArrayType(SqlTypes.Int32);
var empty = Sql.Array(array);
ArrayFunctionWriter.Write((FunctionNode)empty.Node, write);
Check(write.Take() == "ARRAY[]::integer[]", "typed empty array SQL");
var source = Sql.Array(array, field, Sql.Literal(2, SqlTypes.Int32));
ArrayFunctionWriter.Write((FunctionNode)source.Node, write);
Check(write.Take() == "ARRAY[1, 2]", "constructor child order");
Reject("KORM-DIALECT-001", () => ArrayFunctionWriter.Write((FunctionNode)source.Node, new TestWriter(sqlite)));
var captured = CompiledSqlValues.FromCaptured(ParameterCapture.Capture(SqlTypes.Int32, 2));
int executions = 0;
var mapper = Sql.Lambda("element", SqlTypes.Int32, x =>
{
    executions++;
    return x.Add(captured);
});
Check(executions == 1 && mapper.Node.Parameters[0].Name == "element" &&
    mapper.Node.CapturedSlots.SequenceEqual([((ParameterNode)captured.Node).Slot]), "lambda argument and captures");
var mappedType = Sql.ArrayType(SqlTypes.Int64);
var map = Sql.ArrayMap(array, source, mappedType, mapper);
QueryValidator.Validate(Sql.Select(map).Node);
var lowered = ArrayLambdaLowering.Lower((FunctionNode)map.Node, new ExpansionNames(map.Node), pg);
QueryValidator.Validate(Sql.Select(new Field<SqlArray<long>>(mappedType.Type, lowered, map.Captured)).Node);
var nodes = Descendants(lowered).ToArray();
Check(!nodes.Any(n => n is SqlVariableNode or SQLLambdaNode) &&
    nodes.OfType<TableFunctionNode>().Single().WithOrdinality &&
    nodes.OfType<SelectNode>().Single(n => !n.OrderBy.IsEmpty).OrderBy.Length == 1 &&
    nodes.Count(n => ReferenceEquals(n, source.Node)) == 1, "ordered one-source map lowering");
Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(mapper.Argument).Node));
var other = Sql.Variable("element", SqlTypes.Int32);
Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(
    Sql.ArrayMap(array, source, mappedType, Sql.Lambda(other, mapper.Argument.Add(1)))).Node));
foreach (var operation in new[] { Sql.ArrayAnyMatch(array, source, Sql.Lambda(other, other.Gt(0))),
    Sql.ArrayAllMatch(array, source, Sql.Lambda(other, other.Gt(0))), Sql.ArrayNoneMatch(array, source, Sql.Lambda(other, other.Gt(0))) })
{
    var result = ArrayLambdaLowering.Lower((FunctionNode)operation.Node, new ExpansionNames(operation.Node), pg);
    Check(Descendants(result).OfType<ExistsNode>().Count() == 1, "matching uses one quantified input");
}
DocumentCases.Run(args[0], pg, sqlite);
XmlModelCases.Run(args[0], pg);
ArrayModelCases.Run(args[0], pg);
JsonModelCases.Run(args[0], pg, sqlite);
DocumentProfileCases.Run(args[0], pg);
MySqlJsonValueCases.Run(args[0]);
SqliteJsonPathCases.Run(args[0]);
SqliteJsonDocumentChoiceCases.Run(args[0]);
SqliteJsonDecimalCases.Run(args[0]);
SqliteJsonStoredIntegerCases.Run(args[0]);
SqliteJsonStoredFloatCases.Run(args[0]);
SqliteJsonTemporalItemCases.Run(args[0]);
SqlJsonIntervalCases.Run(args[0], DatabaseFamily.Sqlite);
SqliteJsonRegexCases.Run(args[0]);
SqliteJsonColumnPathCases.Run(args[0]);
SqliteJsonScalarWireCases.Run(args[0]);
PostgresJsonValueCases.Run(args[0]);
MySqlDocumentPathCases.Run(args[0], DatabaseFamily.MySql, DatabaseFamily.MariaDb);
MySqlTemporalPrecisionCases.Run(args[0], DatabaseFamily.MySql);
MySqlJsonQueryTemporalCases.Run(args[0], DatabaseFamily.MySql);
MySqlTemporalPrecisionCases.Run(args[0], DatabaseFamily.MariaDb);
MySqlJsonQueryTemporalCases.Run(args[0], DatabaseFamily.MariaDb);
DocumentInspectionCases.Run(args[0]);
Console.WriteLine("Native declared routine, SQL array and lexical lambda checks passed.");

static IEnumerable<SqlNode> Descendants(SqlNode node)
{
    yield return node;
    foreach (var child in QueryExpressions.Children(node))
        foreach (var item in Descendants(child)) yield return item;
}

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

static void Reject(string code, Action action)
{
    try { action(); }
    catch (KordaOrmException e) when (e.Code == code) { return; }
    throw new InvalidOperationException("Expected " + code);
}

internal sealed class TestWriter(SqlProfile profile, Action<ParameterNode>? documentParameter = null) : ISqlWriter
{
    private readonly StringBuilder text = new();
    public SqlProfile Profile => profile;
    public void Write(string sql) => text.Append(sql);
    public string Quote(SqlName name)
    {
        string delimiter = Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb ? "`" : "\"";
        return string.Join('.', name.Segments.Select(s => delimiter + s.Replace(delimiter, delimiter + delimiter) + delimiter));
    }
    public void Visit(SqlNode node, int parentPrecedence)
    {
        switch (node)
        {
            case ParameterNode p when documentParameter is not null: documentParameter(p); Write("?"); break;
            case LiteralNode { Value: TypedLiteral.IntegerValue number }: text.Append(number.Value); break;
            case LiteralNode { Value: TypedLiteral.BooleanValue boolean }: Write(boolean.Value ? "TRUE" : "FALSE"); break;
            case LiteralNode { Value: TypedLiteral.FloatValue number }: text.Append(number.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)); break;
            case LiteralNode { Value: TypedLiteral.DoubleValue number }: text.Append(number.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)); break;
            case LiteralNode { Value: TypedLiteral.TextValue str }: text.Append("'").Append(str.Value.Replace("'", "''")).Append("'"); break;
            case LiteralNode { Value: TypedLiteral.NullValue }: Write("NULL"); break;
            case SelectNode select:
                Write("SELECT ");
                foreach (var item in select.Projection)
                {
                    Visit(item.Expression, 0); Write(" AS " + Quote(new([item.Alias])));
                }
                if (select.From != null) { Write(" FROM "); Visit(select.From, 0); }
                if (select.Where != null) { Write(" WHERE "); Visit(select.Where, 0); }
                for (int i = 0; i < select.OrderBy.Length; i++)
                {
                    var sort = select.OrderBy[i];
                    Write(i == 0 ? " ORDER BY " : ", "); Visit(sort.Expression, 0);
                    Write(sort.Direction == SortDirection.Descending ? " DESC" : " ASC");
                }
                if (select.Limit != null) { Write(" LIMIT "); Visit(select.Limit, 0); }
                break;
            case ScalarSubqueryNode scalar: Write("("); Visit(scalar.Query, 0); Write(")"); break;
            case DerivedTableNode derived: Write("("); Visit(derived.Query, 0); Write(") AS " + Quote(new([derived.Alias]))); break;
            case TableFunctionNode function when TableFunctionWriter.TryWrite(function, this): break;
            case NullTestNode test: Write("("); Visit(test.Expression, 0); Write(test.Negated ? " IS NOT NULL)" : " IS NULL)"); break;
            case ExistsNode exists: Write("EXISTS ("); Visit(exists.Query, 0); Write(")"); break;
            case CompareNode { Comparison: ComparisonKind.Gt or ComparisonKind.Eq } comparison:
                Write("("); Visit(comparison.Left, 0); Write(comparison.Comparison == ComparisonKind.Eq ? " = " : " > ");
                Visit(comparison.Right, 0); Write(")"); break;
            case CaseNode choice:
                Write("CASE");
                if (choice.Operand is { } operand) { Write(" "); Visit(operand, 0); }
                foreach (var branch in choice.Branches) { Write(" WHEN "); Visit(branch.Test, 0); Write(" THEN "); Visit(branch.Result, 0); }
                if (choice.Else != null) { Write(" ELSE "); Visit(choice.Else, 0); }
                Write(" END"); break;
            case AliasNode alias: Visit(alias.Expression, 0); break;
            case TableNode table: Write(Quote(table.Name)); break;
            case ColumnNode column: Write(Quote(column.Name)); break;
            case TruthNode truth: Write(truth.Value switch { true => "TRUE", false => "FALSE", _ => "NULL" }); break;
            case NotNode negated: Write("(NOT "); Visit(negated.Expression, 0); Write(")"); break;
            case CastNode { ResultType.Id.Value: "int64" } cast when Profile.Family == DatabaseFamily.MariaDb:
                Write("CAST("); Visit(cast.Value, 0); Write(" AS SIGNED)"); break;
            case CastNode or NullabilityNode or FunctionNode { Function: FunctionId.Coalesce } when AtomSqlWriter.TryWrite(node, this): break;
            case ArithmeticNode arithmetic: ArithmeticScalarWriter.Write(arithmetic, this); break;
            case NamedFunctionNode { CapabilityId: "fixture.tick" } named:
                var capabilities = new DialectCapabilitySet("fixtures", "1", Profile,
                    [new("function.scalar", named.CapabilityId, SqlCapabilityState.Native, [], null, ExpansionPhase.None, null, [], CommandTransportRequirement.Any)]);
                NamedFunctionWriter.Write(named, capabilities, this); break;
            case JsonConstructionNode json: JsonFunctionWriter.Write(json, this); break;
            case XmlConstructionNode xml: XmlFunctionWriter.Write(xml, this); break;
            case AggregateCallNode aggregate: DocumentAggregateWriter.Write(aggregate, this); break;
            case PredicateNode predicate: DocumentPredicateWriter.Write(predicate, this); break;
            case FunctionNode { Function: FunctionId.Xmlcomment or FunctionId.Xmlconcat } function: XmlFunctionWriter.Write(function, this); break;
            case FunctionNode function when ScalarFunctionWriter.TryWrite(function, this): break;
            case FunctionNode function: ArrayFunctionWriter.Write(function, this); break;
            default: throw new InvalidOperationException("Unexpected child " + node.Kind);
        }
    }
    public void VisitCore(SqlNode node, int parentPrecedence) => Visit(node, parentPrecedence);
    public string NextParameter(SlotId slot, int index, SqlTypeDescriptor type, ParameterValueConstraint constraint)
        => throw new InvalidOperationException("Unexpected parameter.");
    internal string Render(SqlNode node) { Visit(node, 0); return Take(); }
    internal string Take() { var result = text.ToString(); text.Clear(); return result; }
}
