using Korda.Orm;

internal static partial class RenderCases
{
    private static void DeclarationGetterCases()
    {
        var table = Table.Define(new SqlName(["catalogue", "source"]));
        var field = table.Column("key", SqlTypes.Int32, "fixture.key");
        var name = N("key");
        var comment = Sql.CommentOnColumn(field).GetField()!;
        var nameOnly = Sql.CommentOnColumn(comment.Name).GetField()!;
        if (comment.Name.Segments is not ["catalogue", "source", "key"] ||
            !ReferenceEquals(comment.Field?.AsField(SqlTypes.Int32).Node, field.Node) ||
            nameOnly.Field is not null || !nameOnly.Name.Segments.SequenceEqual(comment.Name.Segments))
            throw new InvalidOperationException("A comment lost its physical column identity or invented a typed operand.");

        var key = SqlKeyColumn.From(field);
        var keyName = SqlKeyColumn.From(name);
        var sort = SqlIndexKey.From(new SortField(field, SortDirection.Descending, NullOrder.Last));
        var indexName = SqlIndexKey.From(name);
        if (key.Name.Segments is not ["key"] || key.Field?.ConversionId != "fixture.key" ||
            keyName.Name != name || keyName.Field is not null || sort.Name is not null ||
            sort.Sort is not { Direction: SortDirection.Descending, Nulls: NullOrder.Last } ordered ||
            !ReferenceEquals(ordered.Field.AsField(SqlTypes.Int32).Node, field.Node) ||
            indexName.Name != name || indexName.Sort is not null)
            throw new InvalidOperationException("A key getter changed the field, direction, null ordering or name-only variant.");

        var index = Sql.CreateIndex("ix_readback").On(table, field);
        var inline = new SqlInlineIndex(index);
        var output = new SqlTableOutput(name);
        var indexIdentity = Sql.Index(new SqlName(["catalogue", "ix_readback"]));
        if (!ReferenceEquals(inline.Index, index) || output.Name != name ||
            indexIdentity.Name.Segments is not ["catalogue", "ix_readback"])
            throw new InvalidOperationException("A table element or index getter lost its original declaration.");

        var typeName = new SqlName(["catalogue", "positive"]);
        var descriptor = SqlTypes.Int32.Descriptor;
        var first = Sql.Check(Sql.Literal(2).Gt(Sql.Value(1))).WithName(N("positive"));
        var second = Sql.Check(Sql.Literal(3).Gt(Sql.Literal(2)));
        SqlConstraint[] source = [first, second];
        var domain = new SqlDomainDeclaration(typeName, descriptor, source);
        source[0] = second;
        var named = new SqlNamedType(typeName, descriptor);
        var definition = new SqlConstraintReference(first);
        var absent = new SqlConstraintReference(name);
        if (domain.Name != typeName || domain.BaseType != descriptor || !domain.Checks.SequenceEqual([first, second]) ||
            new SqlDomainDeclaration(typeName) is not { BaseType: null, Checks.IsEmpty: true } ||
            named.Name != typeName || named.DataType != descriptor || new SqlNamedType(typeName).DataType is not null ||
            definition.Name.Segments is not ["positive"] || !ReferenceEquals(definition.Definition, first) ||
            absent.Name != name || absent.Definition is not null)
            throw new InvalidOperationException("Typed declarations lost descriptor identity, absence or frozen check order.");

        var viewField = new SqlViewField(field);
        var viewName = new SqlViewField(name);
        var role = Sql.Role(N("reader"));
        var argument = new RoutineParameterMetadata(name, descriptor, RoutineParameterMode.Input, false, false);
        var unnamed = new RoutineParameterMetadata(null, SqlTypes.Text.Descriptor, RoutineParameterMode.Output, false, true);
        if (viewField.Name.Segments is not ["key"] || !ReferenceEquals(viewField.Field?.AsField(SqlTypes.Int32).Node, field.Node) ||
            viewName.Name != name || viewName.Field is not null || role.Name.Segments is not ["reader"] ||
            argument.Name != name || argument.Type != descriptor || unnamed.Name is not null || unnamed.Type != SqlTypes.Text.Descriptor)
            throw new InvalidOperationException("View, principal or parameter inspection changed declared operands.");
    }
}
