using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Enumerates immediate JSON children, exposing SQLite's statically typed type, id, parent, fullkey and path columns.</summary>
    public static TableFunction JsonEach<T>(Field<T> document, Field<string>? path = null) =>
        SqliteDocumentTable(TableFunctionKind.JsonEach, document, path);

    /// <summary>Recursively enumerates typed SQLite JSON tree metadata for a document or bound root path.</summary>
    public static TableFunction JsonTree<T>(Field<T> document, Field<string>? path = null) =>
        SqliteDocumentTable(TableFunctionKind.JsonTree, document, path);

    private static TableFunction SqliteDocumentTable<T>(TableFunctionKind kind, Field<T> document, Field<string>? path)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.TypeDescriptor.Id.Value is not ("json" or "text") || path is not null && path.TypeDescriptor.Id.Value != "text")
            throw SqlSemanticBuilder.TypeMismatch("Document.Table");
        // The raw key, atom and value columns have SQLite storage classes that can vary by row.
        // Only these five columns have a stable result descriptor without a dynamic-value codec.
        ImmutableArray<ResultColumn> columns = [new(0, "type", SqlTypes.Text.Descriptor), new(1, "id", SqlTypes.Int64.Descriptor),
            new(2, "parent", SqlTypes.NullableInt64.Descriptor), new(3, "fullkey", SqlTypes.Text.Descriptor), new(4, "path", SqlTypes.Text.Descriptor)];
        string name = kind == TableFunctionKind.JsonEach ? "json_each" : "json_tree";
        return new(SqlSemanticBuilder.TableFunction(null, kind, path is null ? [document.Node] : [document.Node, path.Node],
            columns, false, null, true, name, RelationId.Allocate(), "sqlite." + name),
            path is null ? document.Captured : ParameterValues.MergeCaptured(document.Captured, path.Captured));
    }
}
