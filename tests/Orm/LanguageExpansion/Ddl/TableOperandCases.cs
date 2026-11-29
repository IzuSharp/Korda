using Korda.Orm;

internal static partial class RenderCases
{
    // Each replacement reads its sibling operand on the immutable copy, without a SQL writer.
    private static void CheckTableOperands()
    {
        var source = N("original");
        var copy = N("replacement");

        var createtable = Sql.CreateTable(source);
        if (Equals(createtable.WithComment(Sql.Comment("copy")).GetComment(), createtable.GetComment()))
            throw new InvalidOperationException("createtable.WithComment failed to expose an independent GetComment operand.");
        if (Equals(createtable.WithDataMode(SqlTableData.WithData).GetWithData(), createtable.GetWithData()))
            throw new InvalidOperationException("createtable.WithDataMode failed to expose an independent GetWithData operand.");
        if (Equals(createtable.WithIfNotExists(true).GetIfNotExists(), createtable.GetIfNotExists()))
            throw new InvalidOperationException("createtable.WithIfNotExists failed to expose an independent GetIfNotExists operand.");
        if (Equals(createtable.WithOnCommit(SqlTableCommitAction.Drop).GetOnCommit(), createtable.GetOnCommit()))
            throw new InvalidOperationException("createtable.WithOnCommit failed to expose an independent GetOnCommit operand.");
        if ((createtable.WithSelect(Sql.Select(Sql.Literal(3L))).GetSelect() is null || createtable.GetSelect() is not null))
            throw new InvalidOperationException("createtable.WithSelect failed to expose an independent GetSelect operand.");
        if ((createtable.WithStorage(Sql.Fragment(new Writer(DatabaseFamily.PostgreSql).Profile, "WITH (fillfactor=80)")).GetStorage() is null || createtable.GetStorage() is not null))
            throw new InvalidOperationException("createtable.WithStorage failed to expose an independent GetStorage operand.");
        if (Equals(createtable.WithTable(Table.Define(copy)).GetTable()?.Node.Name, createtable.GetTable()?.Node.Name))
            throw new InvalidOperationException("createtable.WithTable failed to expose an independent GetTable operand.");
        if (Equals(createtable.WithTableElements([Sql.Column(copy, SqlTypes.Int64)]).GetTableElements().Length, createtable.GetTableElements().Length))
            throw new InvalidOperationException("createtable.WithTableElements failed to expose an independent GetTableElements operand.");
        if (Equals(createtable.WithTableScope(SqlTableScope.Temporary).GetTableScope(), createtable.GetTableScope()))
            throw new InvalidOperationException("createtable.WithTableScope failed to expose an independent GetTableScope operand.");
        if (Equals(createtable.WithTemporary(true).GetTemporary(), createtable.GetTemporary()))
            throw new InvalidOperationException("createtable.WithTemporary failed to expose an independent GetTemporary operand.");

        var droptable = Sql.DropTable(source);
        if (Equals(droptable.WithCascade(SqlDependencyMode.Cascade).GetCascade(), droptable.GetCascade()))
            throw new InvalidOperationException("droptable.WithCascade failed to expose an independent GetCascade operand.");
        if (Equals(droptable.WithIfExists(true).GetIfExists(), droptable.GetIfExists()))
            throw new InvalidOperationException("droptable.WithIfExists failed to expose an independent GetIfExists operand.");
        if (Equals(droptable.WithTable(Table.Define(copy)).GetTable()?.Node.Name, droptable.GetTable()?.Node.Name))
            throw new InvalidOperationException("droptable.WithTable failed to expose an independent GetTable operand.");
        if (Equals(droptable.WithTableScope(SqlTableScope.Temporary).GetTableScope(), droptable.GetTableScope()))
            throw new InvalidOperationException("droptable.WithTableScope failed to expose an independent GetTableScope operand.");
        if (Equals(droptable.WithTemporary(true).GetTemporary(), droptable.GetTemporary()))
            throw new InvalidOperationException("droptable.WithTemporary failed to expose an independent GetTemporary operand.");

        var truncate = Sql.TruncateTable(source);
        if (Equals(truncate.WithCascade(SqlDependencyMode.Cascade).GetCascade(), truncate.GetCascade()))
            throw new InvalidOperationException("truncate.WithCascade failed to expose an independent GetCascade operand.");
        if (Equals(truncate.WithRestartIdentity(SqlIdentityRestart.Restart).GetRestartIdentity(), truncate.GetRestartIdentity()))
            throw new InvalidOperationException("truncate.WithRestartIdentity failed to expose an independent GetRestartIdentity operand.");
        if (Equals(truncate.WithTable([Table.Define(copy)]).GetTable()[0].Node.Name, truncate.GetTable()[0].Node.Name))
            throw new InvalidOperationException("truncate.WithTable failed to expose an independent GetTable operand.");

        var alterdatabase = Sql.AlterDatabase(source);
        if (Equals(alterdatabase.WithDatabase(copy).GetDatabase(), alterdatabase.GetDatabase()))
            throw new InvalidOperationException("alterdatabase.WithDatabase failed to expose an independent GetDatabase operand.");
        if (Equals(alterdatabase.WithIfExists(true).GetIfExists(), alterdatabase.GetIfExists()))
            throw new InvalidOperationException("alterdatabase.WithIfExists failed to expose an independent GetIfExists operand.");
        if (Equals(alterdatabase.WithRenameTo(copy).GetRenameTo(), alterdatabase.GetRenameTo()))
            throw new InvalidOperationException("alterdatabase.WithRenameTo failed to expose an independent GetRenameTo operand.");

        var alterschema = Sql.AlterSchema(source);
        if (Equals(alterschema.WithIfExists(true).GetIfExists(), alterschema.GetIfExists()))
            throw new InvalidOperationException("alterschema.WithIfExists failed to expose an independent GetIfExists operand.");
        if (Equals(alterschema.WithRenameTo(copy).GetRenameTo(), alterschema.GetRenameTo()))
            throw new InvalidOperationException("alterschema.WithRenameTo failed to expose an independent GetRenameTo operand.");
        if (Equals(alterschema.WithSchema(copy).GetSchema(), alterschema.GetSchema()))
            throw new InvalidOperationException("alterschema.WithSchema failed to expose an independent GetSchema operand.");

        var createdatabase = Sql.CreateDatabase(source);
        if (Equals(createdatabase.WithDatabase(copy).GetDatabase(), createdatabase.GetDatabase()))
            throw new InvalidOperationException("createdatabase.WithDatabase failed to expose an independent GetDatabase operand.");
        if (Equals(createdatabase.WithIfNotExists(true).GetIfNotExists(), createdatabase.GetIfNotExists()))
            throw new InvalidOperationException("createdatabase.WithIfNotExists failed to expose an independent GetIfNotExists operand.");

        var createschema = Sql.CreateSchema(source);
        if (Equals(createschema.WithIfNotExists(true).GetIfNotExists(), createschema.GetIfNotExists()))
            throw new InvalidOperationException("createschema.WithIfNotExists failed to expose an independent GetIfNotExists operand.");
        if (Equals(createschema.WithSchema(copy).GetSchema(), createschema.GetSchema()))
            throw new InvalidOperationException("createschema.WithSchema failed to expose an independent GetSchema operand.");

        var dropdatabase = Sql.DropDatabase(source);
        if (Equals(dropdatabase.WithDatabase(copy).GetDatabase(), dropdatabase.GetDatabase()))
            throw new InvalidOperationException("dropdatabase.WithDatabase failed to expose an independent GetDatabase operand.");
        if (Equals(dropdatabase.WithIfExists(true).GetIfExists(), dropdatabase.GetIfExists()))
            throw new InvalidOperationException("dropdatabase.WithIfExists failed to expose an independent GetIfExists operand.");

        var dropschema = Sql.DropSchema(source);
        if (Equals(dropschema.WithCascade(SqlDependencyMode.Cascade).GetCascade(), dropschema.GetCascade()))
            throw new InvalidOperationException("dropschema.WithCascade failed to expose an independent GetCascade operand.");
        if (Equals(dropschema.WithIfExists(true).GetIfExists(), dropschema.GetIfExists()))
            throw new InvalidOperationException("dropschema.WithIfExists failed to expose an independent GetIfExists operand.");
        if (Equals(dropschema.WithSchema(copy).GetSchema(), dropschema.GetSchema()))
            throw new InvalidOperationException("dropschema.WithSchema failed to expose an independent GetSchema operand.");

        var alterdomain = Sql.AlterDomain(source);
        if ((alterdomain.WithAddConstraint(Sql.Check(Sql.Literal(3L).Gt(Sql.Literal(0L)))).GetAddConstraint() is null || alterdomain.GetAddConstraint() is not null))
            throw new InvalidOperationException("alterdomain.WithAddConstraint failed to expose an independent GetAddConstraint operand.");
        if (Equals(alterdomain.WithCascade(SqlDependencyMode.Cascade).GetCascade(), alterdomain.GetCascade()))
            throw new InvalidOperationException("alterdomain.WithCascade failed to expose an independent GetCascade operand.");
        if (Equals(alterdomain.WithDomain(new SqlDomainDeclaration(copy, SqlTypes.Int64.Descriptor)).GetDomain()?.Name, alterdomain.GetDomain()?.Name))
            throw new InvalidOperationException("alterdomain.WithDomain failed to expose an independent GetDomain operand.");
        if ((alterdomain.WithDropConstraint(new SqlConstraintReference(copy)).GetDropConstraint() is null || alterdomain.GetDropConstraint() is not null))
            throw new InvalidOperationException("alterdomain.WithDropConstraint failed to expose an independent GetDropConstraint operand.");
        if (Equals(alterdomain.WithDropConstraintIfExists(true).GetDropConstraintIfExists(), alterdomain.GetDropConstraintIfExists()))
            throw new InvalidOperationException("alterdomain.WithDropConstraintIfExists failed to expose an independent GetDropConstraintIfExists operand.");
        if (Equals(alterdomain.WithDropDefault(true).GetDropDefault(), alterdomain.GetDropDefault()))
            throw new InvalidOperationException("alterdomain.WithDropDefault failed to expose an independent GetDropDefault operand.");
        if (Equals(alterdomain.WithDropNotNull(true).GetDropNotNull(), alterdomain.GetDropNotNull()))
            throw new InvalidOperationException("alterdomain.WithDropNotNull failed to expose an independent GetDropNotNull operand.");
        if (Equals(alterdomain.WithIfExists(true).GetIfExists(), alterdomain.GetIfExists()))
            throw new InvalidOperationException("alterdomain.WithIfExists failed to expose an independent GetIfExists operand.");
        if ((alterdomain.WithRenameConstraint(new SqlConstraintReference(copy)).GetRenameConstraint() is null || alterdomain.GetRenameConstraint() is not null))
            throw new InvalidOperationException("alterdomain.WithRenameConstraint failed to expose an independent GetRenameConstraint operand.");
        if (Equals(alterdomain.WithRenameConstraintIfExists(true).GetRenameConstraintIfExists(), alterdomain.GetRenameConstraintIfExists()))
            throw new InvalidOperationException("alterdomain.WithRenameConstraintIfExists failed to expose an independent GetRenameConstraintIfExists operand.");
        if ((alterdomain.WithRenameConstraintTo(new SqlConstraintReference(copy)).GetRenameConstraintTo() is null || alterdomain.GetRenameConstraintTo() is not null))
            throw new InvalidOperationException("alterdomain.WithRenameConstraintTo failed to expose an independent GetRenameConstraintTo operand.");
        if (Equals(alterdomain.WithRenameTo(copy).GetRenameTo(), alterdomain.GetRenameTo()))
            throw new InvalidOperationException("alterdomain.WithRenameTo failed to expose an independent GetRenameTo operand.");
        if ((alterdomain.WithSetDefault(Sql.Literal(3L)).GetSetDefault() is null || alterdomain.GetSetDefault() is not null))
            throw new InvalidOperationException("alterdomain.WithSetDefault failed to expose an independent GetSetDefault operand.");
        if (Equals(alterdomain.WithSetNotNull(true).GetSetNotNull(), alterdomain.GetSetNotNull()))
            throw new InvalidOperationException("alterdomain.WithSetNotNull failed to expose an independent GetSetNotNull operand.");

        var altertype = Sql.AlterType(source);
        if ((altertype.WithAddValue(Sql.Literal("label", SqlTypes.Text)).GetAddValue() is null || altertype.GetAddValue() is not null))
            throw new InvalidOperationException("altertype.WithAddValue failed to expose an independent GetAddValue operand.");
        if (Equals(altertype.WithIfExists(true).GetIfExists(), altertype.GetIfExists()))
            throw new InvalidOperationException("altertype.WithIfExists failed to expose an independent GetIfExists operand.");
        if (Equals(altertype.WithRenameTo(copy).GetRenameTo(), altertype.GetRenameTo()))
            throw new InvalidOperationException("altertype.WithRenameTo failed to expose an independent GetRenameTo operand.");
        if ((altertype.WithRenameValue(Sql.Literal("label", SqlTypes.Text)).GetRenameValue() is null || altertype.GetRenameValue() is not null))
            throw new InvalidOperationException("altertype.WithRenameValue failed to expose an independent GetRenameValue operand.");
        if ((altertype.WithRenameValueTo(Sql.Literal("label", SqlTypes.Text)).GetRenameValueTo() is null || altertype.GetRenameValueTo() is not null))
            throw new InvalidOperationException("altertype.WithRenameValueTo failed to expose an independent GetRenameValueTo operand.");
        if (Equals(altertype.WithSetSchema(copy).GetSetSchema(), altertype.GetSetSchema()))
            throw new InvalidOperationException("altertype.WithSetSchema failed to expose an independent GetSetSchema operand.");
        if (Equals(altertype.WithType(new SqlNamedType(copy)).GetNamedType()?.Name, altertype.GetNamedType()?.Name))
            throw new InvalidOperationException("altertype.WithType failed to expose an independent GetNamedType operand.");

        var createdomain = Sql.CreateDomain(source);
        if (Equals(createdomain.WithConstraints([Sql.Check(Sql.Literal(3L).Gt(Sql.Literal(0L)))]).GetConstraints().Length, createdomain.GetConstraints().Length))
            throw new InvalidOperationException("createdomain.WithConstraints failed to expose an independent GetConstraints operand.");
        if (Equals(createdomain.WithDataType(SqlTypes.Int64.Descriptor).GetDataType(), createdomain.GetDataType()))
            throw new InvalidOperationException("createdomain.WithDataType failed to expose an independent GetDataType operand.");
        if ((createdomain.WithDefault(Sql.Literal(3L)).GetDefault() is null || createdomain.GetDefault() is not null))
            throw new InvalidOperationException("createdomain.WithDefault failed to expose an independent GetDefault operand.");
        if (Equals(createdomain.WithDomain(new SqlDomainDeclaration(copy, SqlTypes.Int64.Descriptor)).GetDomain()?.Name, createdomain.GetDomain()?.Name))
            throw new InvalidOperationException("createdomain.WithDomain failed to expose an independent GetDomain operand.");
        if (Equals(createdomain.WithIfNotExists(true).GetIfNotExists(), createdomain.GetIfNotExists()))
            throw new InvalidOperationException("createdomain.WithIfNotExists failed to expose an independent GetIfNotExists operand.");

        var createtype = Sql.CreateType(source);
        if (Equals(createtype.WithAttributes([Sql.Column(copy, SqlTypes.Int64)]).GetAttributes().Length, createtype.GetAttributes().Length))
            throw new InvalidOperationException("createtype.WithAttributes failed to expose an independent GetAttributes operand.");
        if (Equals(createtype.WithIfNotExists(true).GetIfNotExists(), createtype.GetIfNotExists()))
            throw new InvalidOperationException("createtype.WithIfNotExists failed to expose an independent GetIfNotExists operand.");
        if (Equals(createtype.WithType(new SqlNamedType(copy)).GetNamedType()?.Name, createtype.GetNamedType()?.Name))
            throw new InvalidOperationException("createtype.WithType failed to expose an independent GetNamedType operand.");
        if (Equals(createtype.WithValues([Sql.Literal("label", SqlTypes.Text)]).GetValues().Length, createtype.GetValues().Length))
            throw new InvalidOperationException("createtype.WithValues failed to expose an independent GetValues operand.");

        var dropdomain = Sql.DropDomain(source);
        if (Equals(dropdomain.WithCascade(SqlDependencyMode.Cascade).GetCascade(), dropdomain.GetCascade()))
            throw new InvalidOperationException("dropdomain.WithCascade failed to expose an independent GetCascade operand.");
        if (Equals(dropdomain.WithDomain(new SqlDomainDeclaration(copy, SqlTypes.Int64.Descriptor)).GetDomain()?.Name, dropdomain.GetDomain()?.Name))
            throw new InvalidOperationException("dropdomain.WithDomain failed to expose an independent GetDomain operand.");
        if (Equals(dropdomain.WithIfExists(true).GetIfExists(), dropdomain.GetIfExists()))
            throw new InvalidOperationException("dropdomain.WithIfExists failed to expose an independent GetIfExists operand.");

        var droptype = Sql.DropType(source);
        if (Equals(droptype.WithCascade(SqlDependencyMode.Cascade).GetCascade(), droptype.GetCascade()))
            throw new InvalidOperationException("droptype.WithCascade failed to expose an independent GetCascade operand.");
        if (Equals(droptype.WithIfExists(true).GetIfExists(), droptype.GetIfExists()))
            throw new InvalidOperationException("droptype.WithIfExists failed to expose an independent GetIfExists operand.");
        if (Equals(droptype.WithTypes([new SqlNamedType(copy)]).GetTypes()[0].Name, droptype.GetTypes()[0].Name))
            throw new InvalidOperationException("droptype.WithTypes failed to expose an independent GetTypes operand.");

        var alterindex = Sql.AlterIndex(source);
        if (Equals(alterindex.WithIfExists(true).GetIfExists(), alterindex.GetIfExists()))
            throw new InvalidOperationException("alterindex.WithIfExists failed to expose an independent GetIfExists operand.");
        if (Equals(alterindex.WithIndex(Sql.Index(copy)).GetIndex()?.Name, alterindex.GetIndex()?.Name))
            throw new InvalidOperationException("alterindex.WithIndex failed to expose an independent GetIndex operand.");
        if (Equals(alterindex.WithOn(Table.Define(copy)).GetOn()?.Node.Name, alterindex.GetOn()?.Node.Name))
            throw new InvalidOperationException("alterindex.WithOn failed to expose an independent GetOn operand.");
        if (Equals(alterindex.WithRenameTo(Sql.Index(copy)).GetRenameTo()?.Name, alterindex.GetRenameTo()?.Name))
            throw new InvalidOperationException("alterindex.WithRenameTo failed to expose an independent GetRenameTo operand.");

        var createindex = Sql.CreateIndex(source);
        if (Equals(createindex.WithExcludeNullKeys(true).GetExcludeNullKeys(), createindex.GetExcludeNullKeys()))
            throw new InvalidOperationException("createindex.WithExcludeNullKeys failed to expose an independent GetExcludeNullKeys operand.");
        if (Equals(createindex.WithIfNotExists(true).GetIfNotExists(), createindex.GetIfNotExists()))
            throw new InvalidOperationException("createindex.WithIfNotExists failed to expose an independent GetIfNotExists operand.");
        if (Equals(createindex.WithInclude([SqlKeyColumn.From(copy)]).GetInclude().Length, createindex.GetInclude().Length))
            throw new InvalidOperationException("createindex.WithInclude failed to expose an independent GetInclude operand.");
        if (Equals(createindex.WithIndex(Sql.Index(copy)).GetIndex()?.Name, createindex.GetIndex()?.Name))
            throw new InvalidOperationException("createindex.WithIndex failed to expose an independent GetIndex operand.");
        if (Equals(createindex.WithOn([SqlIndexKey.From(copy)]).GetOn().Length, createindex.GetOn().Length))
            throw new InvalidOperationException("createindex.WithOn failed to expose an independent GetOn operand.");
        if (Equals(createindex.WithTable(Table.Define(copy)).GetTable()?.Node.Name, createindex.GetTable()?.Node.Name))
            throw new InvalidOperationException("createindex.WithTable failed to expose an independent GetTable operand.");
        if (Equals(createindex.WithUnique(true).GetUnique(), createindex.GetUnique()))
            throw new InvalidOperationException("createindex.WithUnique failed to expose an independent GetUnique operand.");
        if ((createindex.WithWhere(Sql.Literal(3L).Gt(Sql.Literal(0L))).GetWhere() is null || createindex.GetWhere() is not null))
            throw new InvalidOperationException("createindex.WithWhere failed to expose an independent GetWhere operand.");

        var dropindex = Sql.DropIndex(source);
        if (Equals(dropindex.WithCascade(SqlDependencyMode.Cascade).GetCascade(), dropindex.GetCascade()))
            throw new InvalidOperationException("dropindex.WithCascade failed to expose an independent GetCascade operand.");
        if (Equals(dropindex.WithIfExists(true).GetIfExists(), dropindex.GetIfExists()))
            throw new InvalidOperationException("dropindex.WithIfExists failed to expose an independent GetIfExists operand.");
        if (Equals(dropindex.WithIndex(Sql.Index(copy)).GetIndex()?.Name, dropindex.GetIndex()?.Name))
            throw new InvalidOperationException("dropindex.WithIndex failed to expose an independent GetIndex operand.");
        if (Equals(dropindex.WithOn(Table.Define(copy)).GetOn()?.Node.Name, dropindex.GetOn()?.Node.Name))
            throw new InvalidOperationException("dropindex.WithOn failed to expose an independent GetOn operand.");
    }
}
