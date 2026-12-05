using System.Runtime.CompilerServices;
using Korda.Orm;

if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Expected Native AOT.");
NestedLoweringCarrierChecks.Run();
GeneratedReadChecks.Run();
NestedPortableRecipeCases.Run();
CollectionSourceChecks.Run();
WideReadChecks.Run();
var parent = Table.Define(Sql.Name("parent"));
var child = Table.Define(Sql.Name("child"), [new(["seq"], true, true)]);
var parentId = parent.Column("id", SqlTypes.Int32);
var parentKey = child.Column("parent", SqlTypes.Int32);
var seq = child.Column("seq", SqlTypes.Int32);
var id = child.Column("id", SqlTypes.Int32);
var name = child.Column("name", SqlTypes.NullableText);
var score = child.Column("score", SqlTypes.NullableInt32);
var children = Sql.Select(Sql.Project<Row<int,string?,int?>>(id, name, score)).From(child)
    .Where(parentKey.Eq(parentId)).OrderBy(id.Asc(), seq.Asc());
var options = new NestedOptions(4096, 16, 8);
foreach (var family in Enum.GetValues<DatabaseFamily>())
{
    var profile = ExpansionFixtureProfiles.For(family) with { Rules = new Rules() };
    var query = Sql.Select(Nested.Collect(children,options).As("items")).From(parent);
    var result = SqlRenderer.Render(query,profile);
    var physical = result.Result.Columns.Single();
    Require(physical.ConversionId == "nested.payload.utf8" && result.Result.Members.Single()
        is {Name:"items", Kind:ResultMemberKind.Collection, Width:1, Nested.JsonMembers.Length:3}, family + " layout.");
    Require(result.Sql.Contains("ORDER BY ", StringComparison.Ordinal), family + " order.");
    Require(result.Sql.Contains(family switch {
        DatabaseFamily.PostgreSql => "jsonb_agg(", DatabaseFamily.Sqlite => "json_group_array(",
        DatabaseFamily.MySql => "ROWS BETWEEN UNBOUNDED PRECEDING AND UNBOUNDED FOLLOWING",
        DatabaseFamily.MariaDb => "LEAST(4096, @@session.group_concat_max_len)", _ => throw new ArgumentOutOfRangeException()
    }, StringComparison.OrdinalIgnoreCase), family + " collection SQL: " + result.Sql);

    var optional = Nested.Optional(Sql.Project<string?>(name),seq);
    var select = Sql.Select(optional.As("address")).From(child);
    var row = SqlRenderer.Render(select,profile);
    Require(row.Result.Columns.Length == 2 && row.Result.Members.Single().Kind == ResultMemberKind.OptionalRow &&
        row.Sql.Contains("CASE", StringComparison.OrdinalIgnoreCase) && row.Sql.Contains(
            family == DatabaseFamily.PostgreSql ? " AS BIGINT)" : family == DatabaseFamily.Sqlite ? " AS INTEGER)" : " AS SIGNED)",
            StringComparison.OrdinalIgnoreCase), family + " discriminator cast: " + row.Sql);

    if (family is DatabaseFamily.MariaDb)
    {
        var bounded = children.LimitLiteral(2);
        foreach (var (value, path) in new[] {
            (Nested.Collect(bounded, options), "Collect.Query"),
            (Nested.Multiset(bounded, options), "Multiset.Query")
        })
        {
            try { _ = SqlRenderer.Render(Sql.Select(value).From(parent), profile); }
            catch (KordaOrmException ex) when (ex.Code == "KORM-DIALECT-001" && ex.Operation == "collection.correlated-derived" &&
                ex.Profile == profile && ex.ExpressionPath == path &&
                ex.Message == "Feature 'collection.correlated-derived' is not supported by profile 'MariaDb'.")
            { continue; }
            throw new InvalidOperationException("MariaDB must reject the correlated collection at " + path);
        }
        continue;
    }
    var limited = SqlRenderer.Render(Sql.Select(Nested.Collect(children.LimitLiteral(2),options)).From(parent),profile);
    Require(limited.Sql.Contains("LIMIT 2",StringComparison.OrdinalIgnoreCase), family + " complete correlated LIMIT source: " + limited.Sql);
}

static void Require(bool condition, string detail)
{
    if (!condition) throw new InvalidOperationException(detail);
}
