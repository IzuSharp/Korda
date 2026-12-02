using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A declared column in an SQL/JSON or SQL/XML table.</summary>
public class SqlDocumentColumn
{
    internal DocumentTableColumn Node { get; }
    internal ParameterValues Captured { get; }
    internal SqlDocumentColumn(DocumentTableColumn node, ParameterValues captured) => (Node, Captured) = (node, captured);
}

/// <summary>A named document column whose declaration may be completed with FOR ORDINALITY.</summary>
public sealed class SqlOrdinalityColumn
{
    private readonly string name;
    internal SqlOrdinalityColumn(string name) => this.name = SqlName.Segment(name);
    /// <summary>Declares the one-based SQL row ordinal.</summary>
    public SqlDocumentColumn<long> ForOrdinality() => Sql.ForOrdinality(name);
}

/// <summary>A document-table column with a statically declared SQL and CLR type.</summary>
public sealed class SqlDocumentColumn<T> : SqlDocumentColumn
{
    internal SqlType<T> Type { get; }
    internal SqlDocumentColumn(SqlType<T> type, DocumentTableColumn node, ParameterValues captured) : base(node, captured) => Type = type;

    /// <summary>Sets this column's structural JSON path or XPath.</summary>
    public SqlDocumentColumn<T> Path(string path) => new(Type, Node with { Path = SqlSemanticBuilder.DocumentPath(path) }, Captured);
    /// <summary>Uses SQL NULL for an absent value.</summary>
    public SqlDocumentColumn<T> NullOnEmpty() => Outcome(true, DocumentOnOutcome.Null, null);
    /// <summary>Requires the database to report an absent value.</summary>
    public SqlDocumentColumn<T> ErrorOnEmpty() => Outcome(true, DocumentOnOutcome.Error, null);
    /// <summary>Uses the typed fallback for an absent value.</summary>
    public SqlDocumentColumn<T> DefaultOnEmpty(Field<T> value) => Outcome(true, DocumentOnOutcome.Value, value);
    /// <summary>Uses SQL NULL on a document extraction or conversion error.</summary>
    public SqlDocumentColumn<T> NullOnError() => Outcome(false, DocumentOnOutcome.Null, null);
    /// <summary>Requires the database to report an extraction or conversion error.</summary>
    public SqlDocumentColumn<T> ErrorOnError() => Outcome(false, DocumentOnOutcome.Error, null);
    /// <summary>Uses the typed fallback for an extraction or conversion error.</summary>
    public SqlDocumentColumn<T> DefaultOnError(Field<T> value) => Outcome(false, DocumentOnOutcome.Value, value);

    private SqlDocumentColumn<T> Outcome(bool empty, DocumentOnOutcome kind, Field<T>? fallback)
    {
        if (Node.Ordinality) throw SqlSemanticBuilder.DocumentTableError("An ordinality column has no path outcome.");
        if (kind == DocumentOnOutcome.Value) ArgumentNullException.ThrowIfNull(fallback);
        if (fallback is not null) SqlSemanticBuilder.RequireMatch(Type.Descriptor, fallback.TypeDescriptor, "DocumentTable.Default");
        var outcome = new DocumentOutcome(kind, fallback?.Node);
        var other = empty ? Node.OnError : Node.OnEmpty;
        var retained = other.DefaultValue is { } value ? ModelCaptures.From(Captured, [value]) : ParameterValues.Empty;
        var captures = fallback is null ? retained : ParameterValues.MergeCaptured(retained, fallback.Captured);
        return new(Type, empty ? Node with { OnEmpty = outcome } : Node with { OnError = outcome }, captures);
    }
}

/// <summary>A table expression with an immutable, ordered set of declared document columns.</summary>
public sealed class DocumentTable : TableLike
{
    /// <summary>The physical and logical projection of the row source.</summary>
    public ResultShape Shape { get; }
    internal DocumentTable(RelationId id, SqlNode node, ResultShape shape, ParameterValues captured) : base(id, node, captured) => Shape = shape;

    /// <summary>Refers to a column by its declared name and exact SQL type.</summary>
    public Field<T> Column<T>(string name, SqlType<T> type)
    {
        var (alias, columns, origin) = Node is JsonTableNode json
            ? (json.Alias, json.Columns, DocumentOrdinalitySource.JsonTable)
            : (((XmlTableNode)Node).Alias, ((XmlTableNode)Node).Columns, DocumentOrdinalitySource.XmlTable);
        var ordinality = columns.Any(column => column.Ordinality && column.Name == name);
        return ProjectedColumn.Create(this, alias, Shape, name, type, ordinality ? origin : null);
    }
}

/// <summary>The document and row path for a JSON_TABLE or XMLTABLE invocation.</summary>
public sealed class DocumentTableSource
{
    private readonly bool xml;
    private readonly SqlNode input;
    private readonly string path;
    private readonly XmlPassing passing;
    private readonly ParameterValues captured;

    internal DocumentTableSource(bool xml, SqlNode input, string path, XmlPassing passing, ParameterValues captured) =>
        (this.xml, this.input, this.path, this.passing, this.captured) = (xml, input, SqlSemanticBuilder.DocumentPath(path), passing, captured);

    /// <summary>Freezes the column definitions and binds a fresh relation identity to the alias.</summary>
    public DocumentTable As(string alias, params SqlDocumentColumn[] columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        return SqlSemanticBuilder.DocumentTableSource(xml, input, path, passing, captured, alias, columns);
    }
}

/// <summary>An XMLTABLE row path awaiting its document input.</summary>
public sealed class XmlTablePath
{
    private readonly string path;
    internal XmlTablePath(string path) => this.path = SqlSemanticBuilder.DocumentPath(path);
    /// <summary>Passes a typed XML document to the row path.</summary>
    public DocumentTableSource Passing<T>(Field<T> input) => Bind(input, XmlPassing.Default);
    /// <summary>Specifies PASSING BY REF.</summary>
    public DocumentTableSource PassingByRef<T>(Field<T> input) => Bind(input, XmlPassing.ByReference);
    /// <summary>Specifies PASSING BY VALUE.</summary>
    public DocumentTableSource PassingByValue<T>(Field<T> input) => Bind(input, XmlPassing.ByValue);
    /// <summary>Captures a document with its declared XML codec type.</summary>
    public DocumentTableSource Passing<T>(T input, SqlType<T> type) => Passing(ExpressionOperand.Capture(input, type));
    /// <summary>Captures an XML value and passes it by reference.</summary>
    public DocumentTableSource PassingByRef<T>(T input, SqlType<T> type) => PassingByRef(ExpressionOperand.Capture(input, type));
    /// <summary>Captures an XML value and passes it by value.</summary>
    public DocumentTableSource PassingByValue<T>(T input, SqlType<T> type) => PassingByValue(ExpressionOperand.Capture(input, type));

    private DocumentTableSource Bind<T>(Field<T> input, XmlPassing mode) =>
        input.TypeDescriptor.Id.Value == "xml" ? new(true, input.Node, path, mode, input.Captured) : throw SqlSemanticBuilder.TypeMismatch("XmlTable.Passing");
}

public static partial class Sql
{
    /// <summary>Defines a SQL document-table column with an optional explicit path.</summary>
    public static SqlDocumentColumn<T> DocumentColumn<T>(string name, SqlType<T> type, string? path = null)
    {
        var absent = new DocumentOutcome(DocumentOnOutcome.Default, null);
        return new(type, new(SqlName.Segment(name), type.Descriptor, path is null ? null : SqlSemanticBuilder.DocumentPath(path), false, absent, absent), ParameterValues.Empty);
    }

    /// <summary>Declares a typed document column using an unqualified identifier.</summary>
    public static SqlDocumentColumn<T> DocumentColumn<T>(SqlName name, SqlType<T> type) => DocumentColumn(ColumnSegment(name), type);

    /// <summary>Declares a typed document column using a field's static name.</summary>
    public static SqlDocumentColumn<T> DocumentColumn<T>(IField field, SqlType<T> type) => DocumentColumn(ColumnName(field), type);

    /// <summary>Inherits the static name and SQL type of a declared field.</summary>
    public static SqlDocumentColumn<T> DocumentColumn<T>(Field<T> field) => DocumentColumn(ColumnName(field), field.Type);

    /// <summary>Starts a named FOR ORDINALITY column declaration.</summary>
    public static SqlOrdinalityColumn DocumentColumn(string name) => new(name);

    /// <summary>Starts a FOR ORDINALITY declaration using an unqualified identifier.</summary>
    public static SqlOrdinalityColumn DocumentColumn(SqlName name) => new(ColumnSegment(name));

    internal static string ColumnSegment(SqlName name) => name.Segments.Length == 1 ? name.Segments[0] :
        throw SqlSemanticBuilder.DocumentTableError("A document column requires one unqualified identifier.");

    internal static string ColumnName(IField field) => QueryProjection.Payload(field).Node switch
    {
        ColumnNode c => c.Name.Segments[^1], AliasNode alias => alias.Alias,
        _ => throw SqlSemanticBuilder.DocumentTableError("A document field declaration requires a named column or explicit alias.")
    };

    /// <summary>Defines a 1-based row ordinality column.</summary>
    public static SqlDocumentColumn<long> ForOrdinality(string name)
    {
        var absent = new DocumentOutcome(DocumentOnOutcome.Default, null);
        return new(SqlTypes.Int64, new(SqlName.Segment(name), SqlTypes.Int64.Descriptor, null, true, absent, absent), ParameterValues.Empty);
    }

    /// <summary>Starts a typed JSON_TABLE row source at a static SQL/JSON path.</summary>
    public static DocumentTableSource JsonTable(Field<JsonText> input, string path) => new(false, input.Node, path, XmlPassing.Default, input.Captured);
    /// <summary>Starts a JSON_TABLE row source with a captured JSON document.</summary>
    public static DocumentTableSource JsonTable(JsonText input, string path) => JsonTable(ExpressionOperand.Capture(input, JsonType), path);
    /// <summary>Starts a JSONB row source at a structural SQL/JSON path.</summary>
    public static DocumentTableSource JsonbTable(Field<JsonbText> input, string path) => new(false, input.Node, path, XmlPassing.Default, input.Captured);
    /// <summary>Starts a row source using a captured JSONB value.</summary>
    public static DocumentTableSource JsonbTable(JsonbText input, string path) => JsonbTable(ExpressionOperand.Capture(input, JsonbType), path);
    /// <summary>Uses a structural path literal in JSON_TABLE.</summary>
    public static DocumentTableSource JsonTable(Field<JsonText> input, Field<string> path) => JsonTable(input, SqlSemanticBuilder.DocumentPath(path));
    /// <summary>Uses a structural path literal in a JSONB row source.</summary>
    public static DocumentTableSource JsonbTable(Field<JsonbText> input, Field<string> path) => JsonbTable(input, SqlSemanticBuilder.DocumentPath(path));
    /// <summary>Starts an XMLTABLE row source using the supplied static XPath.</summary>
    public static XmlTablePath XmlTable(string path) => new(path);
    /// <summary>Starts XMLTABLE using a structural XPath literal.</summary>
    public static XmlTablePath XmlTable(Field<string> path) => XmlTable(SqlSemanticBuilder.DocumentPath(path));
}

internal static partial class SqlSemanticBuilder
{
    internal static KordaOrmException DocumentTableError(string text) => new("KORM-QUERY-004", "DocumentTable", text);
    internal static string DocumentPath(string value) =>
        !string.IsNullOrWhiteSpace(value) && !value.Contains('\0') ? value : throw DocumentTableError("A nonempty structural document path is required.");
    internal static string DocumentPath(Field<string> field) => field.Node is LiteralNode { Value: TypedLiteral.TextValue text }
        ? DocumentPath(text.Value) : throw DocumentTableError("A document-table path must be a structural text literal.");

    // jOOQ 3.21.10 JSONTable/RowsFrom/XMLTable at 3c58109e7ab69772de75e640852935ee7e284177.
    internal static DocumentTable DocumentTableSource(bool xml, SqlNode input, string path, XmlPassing passing,
        ParameterValues captured, string alias, SqlDocumentColumn[] fields)
    {
        if (fields.Length == 0) throw DocumentTableError("A document table requires at least one column.");
        alias = SqlName.Segment(alias);
        var columns = ImmutableArray.CreateBuilder<DocumentTableColumn>(fields.Length);
        var shape = ImmutableArray.CreateBuilder<ResultColumn>(fields.Length);
        foreach (var field in fields)
        {
            ArgumentNullException.ThrowIfNull(field);
            var c = field.Node;
            if (c.Ordinality && c.Path is not null) throw DocumentTableError("An ordinality column cannot specify a path.");
            if (!xml && !c.Ordinality && c.Type.Nullability != SqlNullability.Nullable)
                throw DocumentTableError("JSON_TABLE can produce SQL NULL for a JSON null; its data columns must admit SQL NULL.");
            columns.Add(c);
            shape.Add(new(shape.Count, c.Name, c.Type));
            captured = ParameterValues.MergeCaptured(captured, field.Captured);
        }
        var result = ResultShape.Flat(shape.MoveToImmutable());
        var frozen = columns.MoveToImmutable(); var id = RelationId.Allocate();
        SqlNode node = xml ? new XmlTableNode(input, path, frozen, passing, id, alias, result) :
            new JsonTableNode(input, path, frozen, id, alias, result);
        return new(id, node, result, captured);
    }
}
