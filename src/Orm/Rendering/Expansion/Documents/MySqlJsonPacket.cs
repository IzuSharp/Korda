namespace Korda.Orm;

// MySQL's native JSON wire spelling is wider than its compact GROUP_CONCAT
// payload. A unary JSON_ARRAY adds exactly two brackets. Other widening
// consumers require a proof at their own evaluation point.
internal static class MySqlJsonPacket
{
    internal static bool TryWriteUnary(JsonConstructionNode array, ISqlWriter writer)
    {
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        if ((!mysql && writer.Profile.Family != DatabaseFamily.MariaDb) || !Unary(array)) return false;
        SqlNode child=array;
        int wrappers=0;
        while (child is JsonConstructionNode nested && Unary(nested))
        {
            wrappers++;
            child=SqlSemanticBuilder.Unalias(nested.Arguments[0]);
        }
        bool path = MySqlDocumentPathWriter.CheckedOrigin(child) && child is JsonConstructionNode typed &&
            MySqlDocumentPathWriter.WireType(typed.ResultType) == Sql.NullableJsonType.Descriptor;
        if (!path && (!mysql || !MariaJsonAggregateWriter.RequiresCheckedMySqlArray(child))) return false;
        if (mysql && MySqlDocumentPathWriter.TextualJson(child))
        {
            writer.Write("CONCAT('" + new string('[', wrappers) + "',COALESCE(");
            MySqlDocumentPathWriter.Write((JsonConstructionNode)child, writer, checked(wrappers * 2));
            writer.Write(",'null'),'" + new string(']', wrappers) + "')");
            return true;
        }
        for (int i=0;i<wrappers;i++) writer.Write(mysql ? "JSON_ARRAY(" : "JSON_ARRAY(JSON_EXTRACT(");
        if (path) MySqlDocumentPathWriter.Write((JsonConstructionNode)child, writer, checked(wrappers * 2));
        else MariaJsonAggregateWriter.Write((AggregateCallNode)child, writer, checked(wrappers * 2));
        for (int i=0;i<wrappers;i++) writer.Write(mysql ? ")" : ", '$'))");
        return true;
    }

    internal static bool TextualJson(SqlNode value)
    {
        while (value is JsonConstructionNode constructor && Unary(constructor))
            value = SqlSemanticBuilder.Unalias(constructor.Arguments[0]);
        return MySqlDocumentPathWriter.TextualJson(value);
    }

    // JSON_LENGTH reads the native document and returns an integer. An IS NULL
    // test inspects SQL presence without formatting the JSON. A declared scalar
    // return type alone says nothing about an arbitrary routine's internal work.
    private static bool SafeScalar(SqlNode node) => node is NullTestNode or
        JsonConstructionNode { Operation: FunctionId.JsonArrayLength, Returning: null };

    private static bool Unary(JsonConstructionNode node) => node.Operation==FunctionId.JsonArray &&
        node.Arguments.Length==1 && node.Arguments[0] is not QueryNode && node.Returning is null &&
        node.NullPolicy!=DocumentNullPolicy.Absent;

    internal static void ValidateConsumers(SqlNode root, SqlProfile profile)
    {
        if (profile.Family == DatabaseFamily.MySql)
            ValidateOrigins(root, profile, MariaJsonAggregateWriter.RequiresCheckedMySqlArray, false);
        if (profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
            ValidateOrigins(root, profile, MySqlDocumentPathWriter.CheckedOrigin, true);
    }

    private static void ValidateOrigins(SqlNode root, SqlProfile profile, Func<SqlNode,bool> origin, bool pathResult)
    {
        var origins = new ProjectionOrigins();
        var consumers=new List<SqlNode>();
        bool guarded=false;
        var seen=new HashSet<SqlNode>(ReferenceEqualityComparer.Instance);
        Inspect(root);
        if (!guarded) return;
        foreach (var consumer in consumers)
        {
            if (!QueryExpressions.Children(consumer).Any(HasProtectedValue)) continue;
            if (SafeScalar(consumer) || consumer is JsonConstructionNode node && ProvenUnary(node)) continue;
            throw ExpansionSelect.Unsupported(profile, pathResult ? "document.json-table-path.enclosing-packet" : "document.aggregate.mysql-enclosing-packet");
        }

        void Inspect(SqlNode node)
        {
            if (!seen.Add(node)) return;
            guarded |= origin(node);
            origins.Observe(node);
            // Query/alias boundaries carry a value unchanged; their projections
            // and expressions are inspected independently. Every other consumer
            // must prove its own output, including arbitrary routines and casts.
            if (node is not (QueryNode or CteDefinitionNode or DerivedTableNode or CteReferenceNode or
                RelationDecorationNode or JoinedRelationNode or JoinNode or AliasNode or NullabilityNode or ScalarSubqueryNode))
                consumers.Add(node);
            foreach (var child in QueryExpressions.Children(node)) Inspect(child);
        }

        bool ProvenUnary(JsonConstructionNode node)
        {
            SqlNode child=node;
            while (child is JsonConstructionNode current && Unary(current))
                child=SqlSemanticBuilder.Unalias(current.Arguments[0]);
            return origin(child) && (!pathResult || SqlSemanticBuilder.RelationalFieldType(child)?.Id.Value == "json");
        }

        bool HasProtectedValue(SqlNode value) => Carries(value,new(ReferenceEqualityComparer.Instance));
        bool Carries(SqlNode value,HashSet<SqlNode> path)
        {
            if (!path.Add(value)) return false;
            if (origin(value)) return true;
            if (value is ColumnNode column) return origins.Column(column.Relation, column.Name.Segments[^1], path, child => Carries(child, path));
            if (value is ScalarSubqueryNode scalar) return ProjectionOrigins.Output(scalar.Query, 0, child => Carries(child, path));
            if (value is QueryNode query) return ProjectionOrigins.Output(query, 0, child => Carries(child, path));
            if (SafeScalar(value)) return false;
            return QueryExpressions.Children(value).Any(child=>Carries(child,path));
        }
    }
}
