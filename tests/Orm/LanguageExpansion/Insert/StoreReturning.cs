using Korda.Orm;

internal static partial class Program
{
    private static void StoreReturning(DatabaseFamily family, string folder)
    {
        if (family != DatabaseFamily.MariaDb) return;
        var declared = Books.WithColumns(Id, Sku, Price);
        var identity = declared.Identity(Id);
        var insert = Sql.InsertInto(declared, Id, Sku, Price).Values(Lit(11), Lit(110), Lit(1100));
        var delete = Sql.DeleteFrom(declared).AllRows();
        var changed = Sql.Update(declared).Set(Price, Lit(8)).AllRows();
        Write("insert-all", insert.Returning().Node);
        Write("insert-fields", insert.Returning(Price, Sku).Node);
        Write("insert-identity", insert.Returning(identity).Node);
        Write("delete-all", delete.Returning().Node);
        Write("delete-fields", delete.Returning(Price, Sku).Node);
        Write("delete-identity", delete.Returning(identity).Node);
        Fail("KORM-DIALECT-005", () => Write("unreachable", changed.Returning(identity).Node));
        Fail("KORM-DIALECT-005", () => Write("unreachable", Sql.DeleteFrom(declared).Using(Incoming).AllRows().Returning().Node));
        Fail("KORM-DIALECT-005", () => Write("unreachable", insert.ReturningResult(Sql.Count()).Node));
        Fail("KORM-DIALECT-005", () => Write("unreachable", delete.ReturningResult(Sql.RowNumber().Over()).Node));

        void Write(string name, DmlNode node)
        {
            var writer = new Leaf(family);
            if (node is InsertNode target) InsertStatementRenderer.Write(target, writer);
            else MutationStatementRenderer.Write(node, writer);
            File.WriteAllText(Path.Combine(folder, "store-" + name + ".sql"), writer.Text);
        }
    }
}
