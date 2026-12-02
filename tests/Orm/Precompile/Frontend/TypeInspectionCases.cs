using System.Collections.Immutable;
using System.Text;
using System.Runtime.CompilerServices;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class TypeInspectionCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var cases = new List<(string Source, Func<SqlProfile, (string Sql, string Id, SqlTypeDescriptor[] Parameters)> Render)>();
        void Add<T>(Field<T> field, [CallerArgumentExpression(nameof(field))] string source = "") => cases.Add((source, profile =>
        {
            var rendered = SqlRenderer.Render(Sql.Select(field), profile);
            return (rendered.Sql, rendered.Id.ToString(), rendered.Parameters.Select(p => p.Type).ToArray());
        }));
        Add(Sql.Literal(Sql.Select(Sql.Literal(1)).GetLimit() is null));
        Add(Sql.Literal(Sql.Select(Sql.Literal(1)).WithOffset(Sql.Literal(2L)).GetOffset() is not null));
        Add(Sql.Literal(Sql.Select(Sql.Literal(1)).LimitLiteral(10).Percent().GetLimitPercent()));
        Add(Sql.Literal(Sql.Select(Sql.Literal(1)).OrderBy(1).LimitLiteral(3).WithTies().GetLimitWithTies()));
        Add(Sql.Literal(Sql.Select(Sql.Literal(1)).OrderBy(Sql.Literal(1).Asc()).GetOrderBy().Length));
        Add(Sql.Literal((int)Sql.Select(Sql.Literal(1)).OrderBy(Sql.Literal(1).Desc()).GetOrderBy()[0].Direction));
        Add(Sql.Literal((int)Sql.Select(Sql.Literal(1)).OrderBy(Sql.Literal(1).NullsFirst()).GetOrderBy()[0].Nulls));
        Add(Sql.Literal(Sql.Select(Sql.Literal(1)).OrderBy(Sql.Literal(1).Asc()).GetOrderBy()[0].Field is not null));
        Add(Sql.Literal((int)Sql.Select(Sql.Literal("x")).OrderBy(Sql.Literal("y").Desc()).GetOrderBy()[0]
            .AsSort(SqlTypes.Text).GetSortOrder()));
        Add(Sql.Literal(SortDirection.Descending.ToSql(), SqlTypes.Text));
        Add(Sql.Literal(SortDirection.Default.ToKeyword().Text, SqlTypes.Text));
        Add(Sql.Literal(Sql.Literal(3).As("ordered").Asc(NullOrder.Last).GetName(), SqlTypes.Text));
        Add(Sql.Literal((int)Sql.Literal(3).Desc().WithSortOrder(SortDirection.Ascending).GetSortOrder()));
        Add(Sql.Literal((int)Sql.Literal(3).Asc().NullsLast().GetNullOrdering()));
        Add(Sql.Literal(Sql.Literal(3).Desc().WithField(Sql.Literal(4).As("changed")).GetName(), SqlTypes.Text));
        Add(Sql.Literal(Sql.Literal(3).Order(SortDirection.Descending).Term.GetSortOrder().ToKeyword().Text, SqlTypes.Text));
        Add(Sql.Literal(Sql.Literal(3).As("typed").Order(SortDirection.Ascending).Field.GetName(), SqlTypes.Text));
        Add(Sql.Literal(Sql.RecordType(Sql.Literal(2).Asc().GetField()).Fields.Length));
        Add(Sql.Literal(SqlTypes.Int32.HasFixedLength()));
        Add(Sql.Literal(SqlTypes.Int32.IsNString()));
        Add(Sql.Literal(SqlTypes.Int32.IsLob()));
        Add(Sql.Literal(SqlTypes.Int32.IsOther()));
        Add(Sql.Literal(SqlTypes.Int32.IsEnum()));
        Add(Sql.Literal(SqlTypes.Int32.IsSpatial()));
        Add(Sql.Literal(SqlTypes.Int32.IsMultiset()));
        Add(Sql.Literal(SqlTypes.Int32.IsQualifiedRecord()));
        Add(Sql.Literal(SqlTypes.Int32.IsUdtRecord()));
        Add(Sql.Literal(SqlTypes.Int32.IsUdt()));
        Add(Sql.Literal(SqlTypes.Int32.IsRecord()));
        Add(Sql.Literal(SqlTypes.Int32.IsRowId()));
        Add(Sql.Literal(SqlTypes.Int32.IsArray()));
        Add(Sql.Literal(SqlTypes.Int32.IsJson()));
        Add(Sql.Literal(SqlTypes.Int32.IsXml()));
        Add(Sql.Literal(SqlTypes.Int32.IsAssociativeArray()));
        Add(Sql.Literal(SqlTypes.TupleId.IsRowId()));
        Add(Sql.Literal(SqlXml.Type.IsXml()));
        Add(Sql.Literal(AdvancedTypeCatalog.Json.IsJson()));
        Add(Sql.Literal(AdvancedTypeCatalog.Jsonb.IsJson()));
        Add(Sql.Literal(SqlTypes.Text.Length(9).GetTypeName(), SqlTypes.Text));
        Add(Sql.Literal(SqlTypes.Text.Length(9).GetDdlTypeName(), SqlTypes.Text));
        Add(Sql.Literal(SqlTypes.Decimal.Precision(12, 4).GetCastTypeName(), SqlTypes.Text));
        Add(Sql.Literal(SqlTypes.Int32.GetTypeName(PostgreSqlProfile.Create()), SqlTypes.Text));
        Add(Sql.Literal(SqlTypes.Int32.GetDdlTypeName(SqliteProfile.Create()), SqlTypes.Text));
        Add(Sql.Literal(SqlTypes.Int32.GetCastTypeName(MySqlProfile.Create(0)), SqlTypes.Text));
        Add(Sql.Literal(SqlTypes.Text.GetDataType(MariaDbProfile.Create(0)).GetTypeName(), SqlTypes.Text));
        Add(Sql.Literal(SqlTypes.Decimal.Precision(9, 3).GetDataType(PostgreSqlProfile.Create()).GetDdlTypeName(), SqlTypes.Text));
        Add(Sql.Literal(Sql.Literal(91).GetDataType(SqliteProfile.Create()).GetCastTypeName(), SqlTypes.Text));
        Add(Sql.Literal((int)SqlTypes.Int32.GetDataType(PostgreSqlProfile.Create()).GetDialect()));
        Add(Sql.Literal((int)SqlTypes.Int32.GetDataType(SqliteProfile.Create()).GetDialect()));
        Add(Sql.Literal(SqlTypes.Int32.GetDialect() is null));
        Add(Sql.Literal(SqlTypes.TupleId.GetDialect() is not null));
        Add(Sql.Literal(SqlTypes.Int32.GetSqlDataType()!.GetTypeName(), SqlTypes.Text));
        Add(Sql.Literal(SqlTypes.TupleId.GetSqlDataType() is null));
        Add(Sql.Literal(SqlTypes.Text.GetDataType(PostgreSqlProfile.Create()).GetSqlDataType()!.GetTypeName(), SqlTypes.Text));
        Add(Sql.Literal(SqlTypes.Int32.Array().Type.IsArray()));
        Add(Sql.Literal(SqlTypes.Int32.Array().Element.IsInteger()));
        Add(Sql.Literal(SqlTypes.Int32.Array().GetArrayComponentType().Name, SqlTypes.Text));
        Add(Sql.Literal(SqlTypes.Text.Length(8).Array().GetArrayComponentDataType().Length()));
        Add(Sql.Literal(SqlTypes.Int32.Array().GetArrayBaseDataType().Id.Value, SqlTypes.Text));
        Add(Sql.Literal(SqlTypes.Int32.Array().GetArrayBaseType().Name, SqlTypes.Text));
        Add(Sql.Literal(SqlTypes.Int32.GetArrayBaseType().Name, SqlTypes.Text));
        Add(Sql.Literal(SqlTypes.Decimal.GetArrayType().Name, SqlTypes.Text));
        Add(Sql.Literal(SqlTypes.Decimal.GetArrayBaseDataType().Id.Value, SqlTypes.Text));
        Add(Sql.Literal(SqlTypes.Decimal.GetFromType().Name, SqlTypes.Text));
        Add(Sql.Literal(SqlTypes.Text.GetToType().Name, SqlTypes.Text));
        Add(Sql.Literal(SqlTypes.Boolean.GetCarrierType().Name, SqlTypes.Text));
        Add(Sql.Literal(Sql.Literal(87).GetCarrierType().Name, SqlTypes.Text));
        Add(Sql.Literal(Sql.Literal(12).GetDataType().IsInteger()));
        Add(Sql.Literal(Sql.GetDataType(Sql.Literal(12)).IsInteger()));
        Add(Sql.Literal(Sql.GetDataType<string>().Nullable()));
        Add(Sql.Literal(SqlTypes.Int32.GetRecordType() is null));
        Add(Sql.Literal(SqlTypes.Int32.GetSqlTypeCode()));
        Add(Sql.Literal(SqlTypes.Decimal.GetSqlTypeCode(MariaDbProfile.Create(0))));
        Add(Sql.Literal(SqlTypes.Int32.AsNullable().Nullable()));
        Add(Sql.Literal(SqlTypes.NullableInt32.AsNotNull().Nullable()));
        Add(Sql.Literal(SqlTypes.Text.AsNullableReference().Nullable()));
        Add(Sql.Literal(SqlTypes.NullableText.AsNotNullReference().Nullable()));
        Add(Sql.Literal(SqlTypes.Int32.WithNullable(true, SqlTypes.NullableInt32).Nullable()));
        Add(Sql.Literal(SqlTypes.NullableInt32.WithNullability(SqlNullability.NonNull, SqlTypes.Int32).Nullable()));
        Add(Sql.Literal(Sql.Type("address").DataType is null));
        Add(Sql.Literal(Sql.Type(Sql.Name("tenant", "address")).Name.First(), SqlTypes.Text));
        Add(Sql.Literal(Sql.Type("address", SqlTypes.Int32).DataType!.Id.Value, SqlTypes.Text));
        Add(Sql.Literal(Sql.Type(Sql.Name("tenant", "balance"), SqlTypes.Decimal.Precision(7, 2)).Name.Last(), SqlTypes.Text));
        Add(Sql.Literal(Sql.NoField().GetDataType().Nullable()));
        Add(Sql.Literal(Sql.NoField<int>().GetCarrierType().Name, SqlTypes.Text));
        Add(Sql.Literal(Sql.NoField(SqlTypes.Int32).GetDataType().Nullable()));
        Add(Sql.Literal(Sql.NoField(SqlTypes.NullableInt32).GetDataType().Nullable()));
        Add(Sql.Literal(Sql.NoField(Sql.Literal(87)).GetDataType().Nullable()));
        Add(Sql.Literal(Sql.NoField(Sql.NoField<int>()).GetDataType().Nullable()));
        Add(Sql.Literal(Sql.NoFieldReference<string>().GetDataType().Nullable()));
        Add(Sql.Literal(Sql.NoFieldReference(SqlTypes.Text).GetDataType().Nullable()));
        Add(Sql.Literal(Sql.NoFieldReference(Sql.Literal("x", SqlTypes.Text)).GetDataType().Nullable()));
        Add(Sql.Literal(Sql.Literal(1).As(Sql.Name("visible")).GetAlias().Last(), SqlTypes.Text));
        Add(Sql.Literal(Sql.Literal(1).As(Sql.Literal(2).As("witness")).GetName(), SqlTypes.Text));
        Add(Sql.Literal(Sql.Literal(1).As("first").GetAliased().GetName(), SqlTypes.Text));
        Add(Sql.Literal(Sql.Literal(3).Comment("physical").GetComment(), SqlTypes.Text));
        Add(Sql.Literal(Sql.Literal(true).Comment(Sql.Comment("declared")).GetComment(), SqlTypes.Text));
        Add(Sql.Literal(Sql.Literal("text", SqlTypes.Text).Collate("binary").GetCollation().Name.Last(), SqlTypes.Text));
        Add(Sql.Literal(Sql.Literal("text", SqlTypes.Text).As("subject").Collate(Sql.Name("unicode")).GetCollatedField().GetAlias().Last(), SqlTypes.Text));
        Add(Sql.Literal(Sql.Literal("text", SqlTypes.Text).Collate(Sql.Collation("local")).GetCollation().GetName(), SqlTypes.Text));
        Add(Sql.Literal(Sql.Literal(17).As("value").Field(Sql.Select(Sql.Literal(17).As("value")).Projection).GetName(), SqlTypes.Text));
        Add(Sql.Literal(Sql.Keyword("ORDER BY").Text, SqlTypes.Text));
        Add(Sql.Literal((int)SqlTableOptions.Of(SqlTableType.Temporary).Type));
        Add(Sql.Literal((int)SqlTableOptions.Table().Type));
        Add(Sql.Literal(SqlTableOptions.Expression().GetSelect<int>() is null));
        Add(Sql.Literal(SqlTableOptions.TemporaryTable().OnCommit.HasValue));
        Add(Sql.Literal(SqlTableOptions.TemporaryTable(SqlTableCommitAction.DeleteRows).OnCommit.HasValue));
        Add(Sql.Literal((int)SqlTableOptions.GlobalTemporaryTable().Type));
        Add(Sql.Literal((int)SqlTableOptions.GlobalTemporaryTable(SqlTableCommitAction.PreserveRows).OnCommit!.Value));
        Add(Sql.Literal((int)SqlTableOptions.LocalTemporaryTable().Type));
        Add(Sql.Literal(SqlTableOptions.Function().Source is null));
        Add(Sql.Literal(SqlTableOptions.Function("fn").Source!, SqlTypes.Text));
        Add(Sql.Literal(SqlTableOptions.View().Select is null));
        Add(Sql.Literal(SqlTableOptions.View("view text").Source!, SqlTypes.Text));
        Add(Sql.Literal(SqlTableOptions.View(Sql.Select(Sql.Literal(9)), "view select").Select is not null));
        Add(Sql.Literal(SqlTableOptions.View(Sql.Select(Sql.Literal(9)), static _ => "computed view").Source!, SqlTypes.Text));
        Add(Sql.Literal(SqlTableOptions.MaterializedView().GetSelect<int>() is null));
        Add(Sql.Literal(SqlTableOptions.MaterializedView("persisted").Source!, SqlTypes.Text));
        Add(Sql.Literal(SqlTableOptions.MaterializedView(Sql.Select(Sql.Literal(8)), "select 8").GetSelect<int>() is not null));
        Add(Sql.Literal(SqlTableOptions.MaterializedView(Sql.Select(Sql.Literal(8)), static _ => "materialized").Source!, SqlTypes.Text));
        Add(Sql.Literal(Sql.Literal(5).As(static _ => "constantAlias").GetAlias().Last(), SqlTypes.Text));
        Add(Sql.Literal(SqlTypes.Text.HasLength()));
        Add(Sql.Literal(SqlTypes.Int32.HasLength()));
        Add(Sql.Literal(SqlTypes.Time.HasPrecision()));
        Add(Sql.Literal(SqlTypes.Int32.HasPrecision()));
        Add(Sql.Literal(SqlTypes.Decimal.HasScale()));
        Add(Sql.Literal(SqlTypes.Int32.HasScale()));
        Add(Sql.Literal(SqlTypes.Binary.IsBinary()));
        Add(Sql.Literal(SqlTypes.Int32.IsBinary()));
        Add(Sql.Literal(SqlTypes.NullableBoolean.IsBoolean()));
        Add(Sql.Literal(SqlTypes.Int32.IsBoolean()));
        Add(Sql.Literal(SqlTypes.Date.IsDate()));
        Add(Sql.Literal(SqlTypes.Int32.IsDate()));
        Add(Sql.Literal(SqlTypes.TimestampTz.IsDateTime()));
        Add(Sql.Literal(SqlTypes.Int32.IsDateTime()));
        Add(Sql.Literal(SqlTypes.DecimalInteger.IsDecimal()));
        Add(Sql.Literal(SqlTypes.Int32.IsDecimal()));
        Add(Sql.Literal(SqlTypes.Float32.IsFloat()));
        Add(Sql.Literal(SqlTypes.Int32.IsFloat()));
        Add(Sql.Literal(SqlTypes.UInt16.IsInteger()));
        Add(Sql.Literal(SqlTypes.Uuid.IsInteger()));
        Add(Sql.Literal(SqlTypes.DayToSecond.IsInterval()));
        Add(Sql.Literal(SqlTypes.Int32.IsInterval()));
        Add(Sql.Literal(SqlTypes.Int64.IsNumeric()));
        Add(Sql.Literal(SqlTypes.Uuid.IsNumeric()));
        Add(Sql.Literal(SqlTypes.Text.IsString()));
        Add(Sql.Literal(SqlTypes.Int32.IsString()));
        Add(Sql.Literal(SqlTypes.DayToSecond.IsTemporal()));
        Add(Sql.Literal(SqlTypes.Int32.IsTemporal()));
        Add(Sql.Literal(SqlTypes.Time.IsTime()));
        Add(Sql.Literal(SqlTypes.Int32.IsTime()));
        Add(Sql.Literal(SqlTypes.OffsetTime.IsTimeWithTimeZone()));
        Add(Sql.Literal(SqlTypes.Int32.IsTimeWithTimeZone()));
        Add(Sql.Literal(SqlTypes.Timestamp.IsTimestamp()));
        Add(Sql.Literal(SqlTypes.Int32.IsTimestamp()));
        Add(Sql.Literal(SqlTypes.TimestampTz.IsTimestampWithTimeZone()));
        Add(Sql.Literal(SqlTypes.Int32.IsTimestampWithTimeZone()));
        Add(Sql.Literal(SqlTypes.Uuid.IsUuid()));
        Add(Sql.Literal(SqlTypes.Int32.IsUuid()));
        Add(Sql.Literal(SqlTypes.Text.Length(19).Length()));
        Add(Sql.Literal(SqlTypes.Int32.Length()));
        Add(Sql.Literal(SqlTypes.Text.Length(7).LengthDefined()));
        Add(Sql.Literal(SqlTypes.Int32.LengthDefined()));
        Add(Sql.Literal(SqlTypes.NullableBoolean.Nullable()));
        Add(Sql.Literal(SqlTypes.Int32.Nullable()));
        Add(Sql.Literal(SqlTypes.Time.Precision(4).Precision()));
        Add(Sql.Literal(SqlTypes.Int32.Precision()));
        Add(Sql.Literal(SqlTypes.Time.PrecisionDefined()));
        Add(Sql.Literal(SqlTypes.Int32.PrecisionDefined()));
        Add(Sql.Literal(SqlTypes.Decimal.Precision(10, 4).Scale(3).Scale()));
        Add(Sql.Literal(SqlTypes.Int32.Scale()));
        Add(Sql.Literal(SqlTypes.Decimal.Precision(15, 7).ScaleDefined()));
        Add(Sql.Literal(SqlTypes.Int32.ScaleDefined()));

        Add(Sql.Literal(SqlTypes.NullableInt32.Nullability().Nullable()));
        Add(Sql.Literal(SqlTypes.Int32.Nullability().Nullable()));
        Add(Sql.Literal(DataTypeOperations.NullabilityOf(false).Nullable()));
        Add(Sql.Literal(DataTypeOperations.NullabilityOf(true).Nullable()));
        Add(Sql.Literal(SqlNullability.Unknown.Nullable()));
        var methods = cases.Select((test,i) => $"object Q{i}(OrmSession s) => Sql.Select({test.Source}).First(s);");
        const string negatives = """
            object Invalid(OrmSession s) => Sql.Select(Sql.Literal(SqlTypes.Text.Length(0).LengthDefined())).First(s);
            object Unknown(OrmSession s, SqlType<int> custom) => Sql.Select(Sql.Literal(custom.IsInteger())).First(s);
            object WrongKind(OrmSession s) => Sql.Select(Sql.Literal(SqlTypes.Int32.Length(2).Length())).First(s);
            object ForeignFamily(OrmSession s) => Sql.Select(Sql.Literal(SqlTypes.TupleId.GetTypeName(SqliteProfile.Create()), SqlTypes.Text)).First(s);
            object UnknownFamily(OrmSession s, SqlProfile profile) => Sql.Select(Sql.Literal(SqlTypes.Int32.GetDdlTypeName(profile), SqlTypes.Text)).First(s);
            object DynamicField(OrmSession s, int x) => Sql.Select(Sql.Literal(Sql.Value(x).GetDataType(PostgreSqlProfile.Create()).GetTypeName(), SqlTypes.Text)).First(s);
            object Contradictory(OrmSession s) => Sql.Select(Sql.Literal(SqlTypes.Int32.WithNullable(false, SqlTypes.NullableInt32).Nullable())).First(s);
            object DynamicKind(OrmSession s, bool flag) => Sql.Select(Sql.Literal(SqlTypes.Int32.WithNullable(flag, SqlTypes.NullableInt32).Nullable())).First(s);
            object InvalidAlias(OrmSession s) => Sql.Select(Sql.Literal(Sql.Literal(3).GetAlias().Last(), SqlTypes.Text)).First(s);
            object DynamicWitness(OrmSession s, SqlType<int> type) => Sql.Select(Sql.Literal(Sql.NoField(type).GetDataType().Nullable())).First(s);
            object ApplicationRender(OrmSession s, System.Func<Query<int>,string> render) => Sql.Select(Sql.Literal(SqlTableOptions.View(Sql.Select(Sql.Literal(4)), render).Source!, SqlTypes.Text)).First(s);
            object InvalidCommit(OrmSession s) => Sql.Select(Sql.Literal(SqlTableOptions.GlobalTemporaryTable((SqlTableCommitAction)9999).OnCommit.HasValue)).First(s);
            object DynamicFacet(OrmSession s, int size) => Sql.Select(Sql.Literal(SqlTypes.Text.Length(size).Length())).First(s);
            object InvalidSort(OrmSession s) => Sql.Select(Sql.Literal(Sql.Literal(1).Asc().GetName(), SqlTypes.Text)).First(s);
            object DynamicSort(OrmSession s, SortDirection direction) => Sql.Select(Sql.Literal(direction.ToKeyword().Text, SqlTypes.Text)).First(s);
            object InvalidSortDirection(OrmSession s) => Sql.Select(Sql.Literal(((SortDirection)99).ToSql(), SqlTypes.Text)).First(s);
            object BadOrderWitness(OrmSession s) => Sql.Select(Sql.Literal((int)Sql.Select(Sql.Literal(1)).OrderBy(Sql.Literal(1).Asc())
                .GetOrderBy()[0].AsSort(SqlTypes.Text).GetNullOrdering())).First(s);
            object UnknownOrderQuery(OrmSession s, Query<int> input) => Sql.Select(Sql.Literal(input.GetOffset() is null)).First(s);
            object DynamicTypeName(OrmSession s, string id) =>
                Sql.Select(Sql.Literal(SqlTypes.Define<string>(new(new(id), typeof(string), SqlNullability.NonNull, new())).IsLob())).First(s);
            object SnapshotFactory(OrmSession s, System.Func<System.Func<string,string>> make) =>
                Sql.Select(Sql.Literal(SqlTypes.Define<string>(new(new("clob"), typeof(string), SqlNullability.NonNull, new()), make()).IsLob())).First(s);
            """;
        var source = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class C {" +
            string.Join("\n", methods) + negatives + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: "TypeInspections.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != cases.Count + 20 || !sites.Skip(cases.Count).Select(s => s.Diagnostic?.Code).SequenceEqual(["ORMPC008", "ORMPC004", "ORMPC008", "ORMPC008", "ORMPC004", "ORMPC004", "ORMPC008", "ORMPC004", "ORMPC008", "ORMPC004", "ORMPC004", "ORMPC008", "ORMPC004", "ORMPC008", "ORMPC004", "ORMPC008", "ORMPC008", "ORMPC004", "ORMPC004", "ORMPC004"]))
            throw new InvalidOperationException("Unexpected type inspection diagnostics: " + string.Join(",", sites.Select(s => s.Diagnostic?.Code)));
        foreach (var (site, test) in sites.Zip(cases))
        {
            var plan = site.Plan ?? throw new InvalidOperationException(test.Source + ": " + site.Diagnostic?.Message);
            foreach (var profile in profiles)
            {
                var templates = plan.Variants.Single().Templates;
                try
                {
                    var expected = test.Render(profile.Profile);
                    if (!templates.TryGetValue(profile.Name, out var frozen) || expected.Sql != frozen.Sql ||
                        expected.Id != frozen.TemplateId.ToString() || !expected.Parameters.SequenceEqual(frozen.Parameters.Select(p => p.Type)))
                        throw new InvalidOperationException("Conditional function template differs for " + profile.Name + ": " + test.Source);
                }
                catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001")
                {
                    if (templates.ContainsKey(profile.Name) || !site.RejectedProfiles.Any(p => p.Candidate.Name == profile.Name))
                        throw new InvalidOperationException("Unavailable conditional was admitted for " + profile.Name);
                }
            }
        }
    }
}
