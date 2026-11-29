using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm;

if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Expected Native AOT.");
var output = args[0];
Directory.CreateDirectory(output);
if (args is [_, "--distinct-input", var selected])
{
    DistinctMultisetCases.Write(output, selected switch {
        "mysql" => DatabaseFamily.MySql, "mariadb" => DatabaseFamily.MariaDb, _ => throw new ArgumentException(selected)
    });
    return;
}
var one = Sql.Literal(1, SqlTypes.Int32);
var two = Sql.Literal(2, SqlTypes.Int32);
var input = Sql.JsonArray(Sql.JsonObject(Sql.Literal("id", SqlTypes.Text), one), Sql.JsonObject(Sql.Literal("id", SqlTypes.Text), two),
    Sql.JsonObject(Sql.Literal("unused", SqlTypes.Text), two));
var key = Sql.DocumentColumn("id", SqlTypes.NullableInt32).Path("$.id").DefaultOnEmpty(Sql.Literal<int?>(-1, SqlTypes.NullableInt32));
var slot = Sql.Param("default_cell", SqlTypes.NullableInt32);
Field<int?> Bound(int n) => new(slot.Type, new ParameterNode(slot.Id, slot.Type.Descriptor), ParameterValues.Empty.With(slot, (int?)n));
var initialDefault = Bound(4);
var previous = key.DefaultOnEmpty(initialDefault);
var rebound = previous.DefaultOnEmpty(Bound(5));
Check(previous.Captured.GetCaptured(slot).Value == 4 && rebound.Captured.GetCaptured(slot).Value == 5, "immutable empty fallback rebinding");
var bothDefaults = previous.DefaultOnError(initialDefault);
Reject("KORM-BIND-002", () => bothDefaults.DefaultOnEmpty(Bound(5)));
Reject("KORM-BIND-002", () => bothDefaults.DefaultOnError(Bound(5)));
Check(bothDefaults.NullOnEmpty().DefaultOnError(Bound(6)).Captured.GetCaptured(slot).Value == 6 &&
    bothDefaults.ErrorOnError().DefaultOnEmpty(Bound(7)).Captured.GetCaptured(slot).Value == 7,
    "cleared document column outcomes release their old values");
var ord = Sql.ForOrdinality("n");
var fields = new SqlDocumentColumn[] { key, ord };
var source = Sql.JsonTable(input, "$[*]");
var jt = source.As("entries", fields);
fields[0] = Sql.ForOrdinality("other");
Check(jt.Shape.Columns.Select(c => c.Alias).SequenceEqual(["id","n"]), "static ordered column snapshot");
Check(source.As("entries", key, ord).Id != jt.Id, "distinct relation identity");
QueryValidator.Validate(Sql.Select(jt.Column("id", SqlTypes.NullableInt32)).From(jt).Node);
Reject("KORM-SCOPE-002", () => source.As("bad", key, key));
Reject("KORM-QUERY-004", () => source.As("bad", Sql.DocumentColumn("id", SqlTypes.Int32)));
Reject("KORM-QUERY-002", () => jt.Column("id", SqlTypes.Text));
Reject("KORM-QUERY-004", () => Sql.JsonTable(input, ExpressionOperand.Capture("dynamic", SqlTypes.Text)));
Reject("KORM-DIALECT-001", () => new Leaf(DatabaseFamily.Sqlite).Render(jt.Node));
var xt = Sql.XmlTable("/root/r").PassingByRef(Sql.XmlParseDocument(Sql.Literal("<root><r id='1'/><r id='2'/></root>", SqlTypes.Text),
    SqlTypes.Define<string>(new(new("xml"), typeof(string), SqlNullability.NonNull, new()), static s => s)))
    .As("entries", Sql.DocumentColumn("id", SqlTypes.Int32).Path("@id").ErrorOnEmpty(), ord);
QueryValidator.Validate(Sql.Select(xt.Column("n", SqlTypes.Int64)).From(xt).Node);
Reject("KORM-DIALECT-001", () => new Leaf(DatabaseFamily.MySql).Render(xt.Node));
foreach (var family in new [] { DatabaseFamily.PostgreSql, DatabaseFamily.MySql, DatabaseFamily.MariaDb })
{
    var writer = new Leaf(family);
    File.WriteAllText(Path.Combine(output, family + ".sql"), "SELECT id,n FROM " + writer.Render(jt.Node) + " ORDER BY n;");
}
File.WriteAllText(Path.Combine(output, "xml.sql"), "SELECT id,n FROM " + new Leaf(DatabaseFamily.PostgreSql).Render(xt.Node) + " ORDER BY n;");
var idMember = Sql.CompositeAttribute("id", SqlTypes.Int32);
var labelMember = Sql.CompositeAttribute("label", SqlTypes.Text, "fixture.label");
var pair = Sql.Composite<(int,string)>(Sql.Name("pg_temp", "pair's type"), static p => p, idMember, labelMember);
var pairMember = Sql.CompositeAttribute("pair", pair.Type);
var organization = Sql.Composite<int>(Sql.Name("pg_temp", "entity"), static v=>v, true, pairMember);
var hierarchy = Sql.CompositeHierarchy((pair, organization), (organization, null));
Check(hierarchy.ParentOf(pair) == organization && hierarchy.SubtypesOf(organization) is [var sub] && sub == pair &&
    hierarchy.IsAssignableFrom(organization, pair) && hierarchy.IsAssignableFrom(pair, pair) && !hierarchy.IsAssignableFrom(pair, organization) &&
    organization.IsSqlUsable && organization.IsSynthetic, "closed declared composite hierarchy");
Reject("KORM-TYPE-003", () => Sql.CompositeHierarchy((pair, organization), (organization, pair)));
var owner = Table.Define(Sql.Name("entity_row"));
var rootColumn = owner.Column("entity", organization.Type);
var rootPath = Sql.CompositePath(organization, owner, rootColumn);
var path = rootPath.Member(organization, pairMember);
var valuePath = path.Member(pair, labelMember);
Check(valuePath.TableField == rootColumn && valuePath.ParentField == path && valuePath.Declaration == pair &&
    valuePath.Qualifier.Path == path && path.Qualifier.Path == rootPath && rootPath.Qualifier.Table == owner,
    "UDT field qualifiers and root source identity");
Reject("KORM-SCOPE-001", () => Sql.CompositePath(organization, Table.Define(Sql.Name("other")), rootColumn));
var composite = pair.Construct(one, Sql.Literal("kept", SqlTypes.Text));
IField[] arguments = [one, Sql.Literal("kept", SqlTypes.Text)];
var constructor = pair.Constructor(arguments);
arguments[0] = two;
Check(constructor.Declaration == pair && constructor.Arguments[0] == one && constructor.Field.Node is UdtConstructorNode &&
    constructor.Declaration.Package == null, "static composite qualifier and immutable constructor arguments");
var label = pair.Member(composite, labelMember);
Check(label.Node is UdtMemberNode { ConversionId: "fixture.label" } && pair.Type.Descriptor.Id.Value == "pg.composite|7:pg_temp|11:pair's type",
    "typed UDT and mapped attribute identity");
Reject("KORM-TYPE-003", () => pair.Construct(Sql.Literal("bad", SqlTypes.Text), one));
Reject("KORM-TYPE-003", () => pair.Member(composite, Sql.CompositeAttribute("another", SqlTypes.Text)));
Reject("KORM-DIALECT-001", () => new Leaf(DatabaseFamily.MySql).Render(label.Node));
var sequence = Sql.Sequence(Sql.Name("pg_temp", "Book' sequence"), SqlTypes.Int32);
Check(sequence.NextVal().Node is SequenceValueNode { Volatility: SqlVolatility.Volatile }, "sequence stays runtime volatile");
var options = sequence.WithOptions(one, two, one, two, one, true);
Check(options.Cycle && options.StartWith == one && options.IncrementBy == two && options.Cache == one &&
    sequence.StartWith == null && !sequence.Cycle, "immutable sequence metadata");
var generated = options.NextVals(2);
Check(generated.Node is SelectNode {From:TableFunctionNode {Operation:TableFunctionKind.GenerateSeries}}, "set-returning sequence");
var mariaSequence = Sql.Sequence(Sql.Name("nested_sequence"), SqlTypes.NullableInt64);
var mariaWriter = new Leaf(DatabaseFamily.MariaDb);
var requested = mariaSequence.NextVals(3);
var repeated = mariaWriter.Render(requested.Node);
requested.Captured.ValidateBinding([], [.. mariaWriter.Parameters]);
if (mariaWriter.Parameters.Count != 1) throw new InvalidOperationException("The requested MariaDB sequence size must bind once.");
File.WriteAllText(Path.Combine(output, "maria-sequence-rows.sql"),
    "USE mysql; CREATE TEMPORARY SEQUENCE nested_sequence START WITH 11; PREPARE sizes FROM '" +
    repeated.Replace("'", "''") + "'; SET @n=0; EXECUTE sizes USING @n; SET @n=-1; EXECUTE sizes USING @n; SELECT " +
    mariaWriter.Render(mariaSequence.CurrVal().Node) + "; SET @n=3; EXECUTE sizes USING @n; SELECT " + mariaWriter.Render(mariaSequence.CurrVal().Node) + ";");
File.WriteAllText(Path.Combine(output, "maria-sequence-overflow.sql"),
    "USE mysql; CREATE TEMPORARY SEQUENCE nested_sequence START WITH 11; SET SESSION max_recursive_iterations=2; " +
    mariaWriter.Render(mariaSequence.NextVals(Sql.Literal(3)).Node) + "; SELECT " + mariaWriter.Render(mariaSequence.CurrVal().Node) + ";");
File.WriteAllText(Path.Combine(output, "maria-sequence.sql"), "USE mysql; CREATE TEMPORARY SEQUENCE nested_sequence START WITH 11; SELECT " +
    mariaWriter.Render(mariaSequence.CurrVal().Node) + "; SELECT " + mariaWriter.Render(mariaSequence.NextVal().Node) + "; SELECT " + mariaWriter.Render(mariaSequence.CurrVal().Node) + "; SELECT " +
    mariaWriter.Render(mariaSequence.NextVal().Node) + ";");
Reject("KORM-DIALECT-001", () => mariaWriter.Render(sequence.NextVal().Node));
Reject("KORM-DIALECT-001", () => mariaWriter.Render(Sql.Sequence(Sql.Name("n"), SqlTypes.Int64).CurrVal().Node));
var pgWriter = new Leaf(DatabaseFamily.PostgreSql);
File.WriteAllText(Path.Combine(output, "udt-sequence.sql"), "CREATE TEMP TABLE \"pair's type\"(id integer,label text); " +
    "CREATE TEMP SEQUENCE \"Book' sequence\" START 11; SELECT " + pgWriter.Render(label.Node) + "; SELECT " +
    pgWriter.Render(sequence.NextVal().Node) + "; SELECT " + pgWriter.Render(sequence.CurrVal().Node) + "; SELECT " +
    pgWriter.Render(sequence.NextVal().Node) + "; " + pgWriter.Render(sequence.NextVals(two).Node) + ";");
BigIntegerSequenceCases.Run(output, args[2]);
CollectionCases.Run(output);
ReferenceCases.Run(output);
RecordTypeCases.Run();
SchemaCases.Run();
TypeCases.Run(output);
RowCases.Run(output);
OptionalCases.Run(output);
LexicalCases.Run(args[1]);
Console.WriteLine("Native row operands, captures, collection shapes, optional presence, document tables, typed declarations and lexical reference vectors passed.");

static void Check(bool value, string role) { if (!value) throw new Exception(role); }
static void Reject(string code, Action check)
{
    try { check(); }
    catch (KordaOrmException error) when (error.Code == code) { return; }
    catch (ArgumentException error) when (Equals(error.Data["KordaCode"],code)) { return; }
    throw new Exception("Expected " + code);
}

internal sealed partial class Leaf(DatabaseFamily family, SqlProfile? registered = null) : ISqlWriter
{
    private readonly StringBuilder sql = new();
    public SqlProfile Profile { get; } = registered ?? new(family, new(1,0), new(2,0), PlaceholderStyle.Numbered, ImmutableDictionary<string,string>.Empty);
    public string Render(SqlNode node) { sql.Clear(); Visit(node, 0); return sql.ToString(); }
    public void Write(string text) => sql.Append(text);
    public string Quote(SqlName name)
    {
        var q = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb ? "`" : "\"";
        return string.Join(".", name.Segments.Select(s => q + s.Replace(q, q + q) + q));
    }
    public void Visit(SqlNode node, int precedence)
    {
        if (RowPredicatesWriter.TryWrite(node, this) || TryCollectionNode(node)) return;
        switch (node)
        {
            case ParameterNode p: Write(NextParameter(p.Slot, -1, p.Type, ParameterValueConstraint.None)); break;
            case JunctionNode j:
                Write("("); Visit(j.Left, 0); Write(j.Operation == BooleanKind.And ? " AND " : " OR "); Visit(j.Right, 0); Write(")");
                break;
            case LiteralNode { Value: TypedLiteral.NullValue }: Write("NULL"); break;
            case LiteralNode { Value: TypedLiteral.IntegerValue n }: Write(n.Value.ToString(CultureInfo.InvariantCulture)); break;
            case LiteralNode { Value: TypedLiteral.TextValue s }: Write("'" + s.Value.Replace("'", "''") + "'"); break;
            case JsonConstructionNode json: JsonFunctionWriter.Write(json, this); break;
            case XmlConstructionNode xml: XmlFunctionWriter.Write(xml, this); break;
            case NestedOptionalRowNode optional: OptionalRowWriter.Write(optional,this); break;
            case RangeContainsNode r: PostgresTypeWriter.Write(r, this); break;
            case UdtConstructorNode c: CompositeWriter.Write(c, this); break;
            case UdtMemberNode m: CompositeWriter.Write(m, this); break;
            case TableFunctionNode f when TableFunctionWriter.TryWrite(f, this): break;
            case SequenceValueNode sequence: CompositeWriter.Write(sequence, this); break;
            case JsonTableNode jt: DocumentTableWriter.Write(jt, this); break;
            case XmlTableNode xt: DocumentTableWriter.Write(xt, this); break;
            default: throw new InvalidOperationException("Unexpected fixture leaf " + node.Kind);
        }
    }
    public void VisitCore(SqlNode n, int precedence) => Visit(n, precedence);
    internal List<ParameterOccurrence> Parameters { get; } = [];
    public string NextParameter(SlotId slot, int index, SqlTypeDescriptor type, ParameterValueConstraint constraint)
    {
        int ordinal = Parameters.Count;
        Parameters.Add(new(slot, index, ordinal, "", type) { Constraint = constraint });
        return family == DatabaseFamily.PostgreSql ? "$" + (ordinal + 1).ToString(CultureInfo.InvariantCulture) : "?";
    }
}
