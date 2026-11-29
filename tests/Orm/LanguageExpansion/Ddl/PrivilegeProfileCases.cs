using Korda.Orm;

internal static partial class RenderCases
{
    private static void WriteCommentPrivilegeFixtures(string directory)
    {
        var table = N("ddl_grant_table");
        var tableComment = Sql.CommentOnTable(table).Is("reader's note").ToCommand().Node;
        var clear = Sql.CommentOnTable(table).Remove().ToCommand().Node;
        var view = Sql.CommentOnView("ddl_v").Is("view").ToCommand().Node;
        var mv = Sql.CommentOnMaterializedView("ddl_m").Is("materialized").ToCommand().Node;
        var column = Sql.CommentOnColumn(new SqlName(["ddl_grant_table", "id"])).Is("one id").ToCommand().Node;
        var user = Sql.User("ddl_user_token");
        var role = Sql.Role("ddl_role_token");
        var grant = Sql.Grant(Sql.Privilege("select"), SqlPrivilege.Update).On(table).To(user).WithGrantOption().ToCommand().Node;
        var revokeOption = Sql.RevokeGrantOptionFor(SqlPrivilege.Select).On(table).From(user).ToCommand().Node;
        var revoke = Sql.Revoke(SqlPrivilege.Select, SqlPrivilege.Update).On(table).From(user).ToCommand().Node;
        var roleGrant = Sql.Grant(SqlPrivilege.Select).On(table).To(role).ToCommand().Node;
        var publicGrant = Sql.Grant(SqlPrivilege.Insert).On(table).ToPublic().ToCommand().Node;
        var publicRevoke = Sql.Revoke(SqlPrivilege.Insert).On(table).FromPublic().ToCommand().Node;
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var comments = new[] { tableComment, clear, column, view, mv };
            if (family == DatabaseFamily.Sqlite)
            {
                foreach (var n in comments.Concat([grant, revokeOption, revoke, roleGrant, publicGrant, publicRevoke]))
                    Reject(family, n);
                continue;
            }
            if (family != DatabaseFamily.PostgreSql)
            {
                foreach (var n in comments.Skip(2)) Reject(family, n);
                Reject(family, revokeOption);
            }
            WriteOperations(directory, family + ".comments.sql", family == DatabaseFamily.PostgreSql ? comments : [tableComment, clear], family);
            var privileges = new List<SqlNode> { grant, revoke, roleGrant };
            if (family == DatabaseFamily.MySql)
            {
                Reject(family, publicGrant);
                Reject(family, publicRevoke);
            }
            else
            {
                privileges.Add(publicGrant);
                privileges.Add(publicRevoke);
            }
            if (family == DatabaseFamily.PostgreSql)
            {
                privileges.Add(revokeOption);
                Reject(family, Sql.Grant(SqlPrivilege.Select).On(table).ToPublic().WithGrantOption().ToCommand().Node);
            }
            WriteOperations(directory, family + ".privileges.sql", [.. privileges], family);
        }
    }
}
