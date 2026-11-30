using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm.Schema;

internal static class Program
{
    internal static void Require(bool value, string name)
    {
        if (!value) throw new InvalidOperationException(name);
    }

    private static void Main(string[] args)
    {
        Require(!RuntimeFeature.IsDynamicCodeSupported, "Native AOT schema consumer");
        var archive = Fixture.Archive();
        var declared = SchemaBindingResolver.Resolve(archive, archive.Relations[0].Columns[0].Id)!;
        var descriptor = Korda.Orm.SqlTypes.Int64.Descriptor;
        Require(declared.SqlTypeMember == "Korda.Orm.SqlTypes." + nameof(Korda.Orm.SqlTypes.Int64) &&
            descriptor.ClrType == typeof(long) && declared.ClrTypeName == typeof(long).FullName, "Built-in Types binding");
        var canonical = File.ReadAllBytes(args.Single());
        Require(SchemaSnapshotCodec.Write(archive).SequenceEqual(canonical), "Hand-authored declarative schema");
        var fromJson = SchemaSnapshotCodec.Read(canonical);
        Require(fromJson.Diagnostics.IsEmpty && SchemaSnapshotCodec.Write(fromJson.Snapshot!).SequenceEqual(canonical), "CanonicalRoundTrip");
        var integer = archive.Types.Single();
        var relation = archive.Relations.Single();
        var id = relation.Columns.Single();
        Require(id.Options.SqliteRowIdAlias == true && id.Options.SqliteAutoIncrement == false, "SqliteRowIdKinds");

        var catalogEmpty = relation.Name with { Catalog = "" };
        Require(SchemaIdentity.Relation(relation.Kind, catalogEmpty) != relation.Id, "NullVsAbsentCatalog");
        Require(SchemaIdentity.Type(new(null, "", "😀.猫")).Value == "type|-1:0:8:😀.猫", "UTF-8 identity lengths");
        var tagName = new SchemaQualifiedName(null, null, "State");
        var tag = integer with { Id = SchemaIdentity.Type(tagName), StoreName = tagName, Kind = SchemaTypeKind.Enum, EnumLabels = ["second", "first"] };
        var domainName = tagName with { Name = "Domain" };
        var domain = tag with { Id = SchemaIdentity.Type(domainName), StoreName = domainName, Kind = SchemaTypeKind.Domain,
            EnumLabels = [], BaseTypeId = tag.Id };
        var a = archive with { Types = [integer, tag, domain] };
        var b = a with { Types = [domain, integer, tag] };
        var before = SchemaSnapshotCodec.Fingerprint(a);
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
        Require(before == SchemaSnapshotCodec.Fingerprint(b), "Canonical order/culture");
        Require(before != SchemaSnapshotCodec.Fingerprint(b with { Types = [integer, tag with { EnumLabels = ["first", "second"] }, domain] }), "EnumOrder");
        Require(domain.Id != tag.Id && domain.BaseTypeId == tag.Id, "DomainIdentity");
        CheckErrors(archive with { FormatVersion = 2 }, "ORMSCHEMA002");
        CheckErrors(archive with { FormatVersion = 0 }, "ORMSCHEMA002");
        CheckErrors(archive with { Profile = archive.Profile with { Id = "unknown" } }, "ORMSCHEMA002");
        CheckErrors(archive with { Types = default }, "ORMSCHEMA001");
        CheckErrors(archive with { Types = [integer, integer] }, "ORMSCHEMA003");
        CheckErrors(archive with { Types = [integer with { Facets = new(Length: -1) }] }, "ORMSCHEMA005");
        CheckErrors(a with { Types = [integer, tag, domain with { BaseTypeId = domain.Id }] }, "ORMSCHEMA005");
        CheckErrors(a with { Types = [integer, domain] }, "ORMSCHEMA004");

        var unresolved = archive with { Types = [integer with { Kind = SchemaTypeKind.Unresolved, Binding = null }] };
        var warning = SchemaSnapshotCodec.Read(SchemaSnapshotCodec.Write(unresolved));
        Require(warning.Snapshot != null && warning.Diagnostics.Single().Code == "ORMSCHEMA007", "UnknownType recording");
        Require(SchemaSnapshotTransform.Apply(unresolved, [], [], [], UnresolvedTypePolicy.Error).Snapshot == null, "UnknownType strict");
        var mapped = new SchemaOverride(integer.Id, TypeBinding: new("Example.Carrier", "Example.Types.Custom", "private-codec"));
        Require(SchemaSnapshotTransform.Apply(unresolved, [], [], [mapped], UnresolvedTypePolicy.Error).Snapshot != null, "Explicit unresolved codec");

        foreach (var (family, profile) in new[] { ("MySql", "mysql-8.4"), ("MariaDb", "mariadb-11.8") })
        {
            var enumRelation = relation with { Options = new(), Columns = [id with { TypeId = tag.Id, Options = new() }] };
            var catalog = archive with { Profile = archive.Profile with { Family = family, Id = profile },
                Types = [tag with { Binding = null }], Relations = [enumRelation] };
            var record = SchemaSnapshotValidator.Validate(catalog, UnresolvedTypePolicy.Record);
            Require(record.Length == 1 && record[0].Code == "ORMSCHEMA007" && record[0].Severity == SchemaDiagnosticSeverity.Warning,
                "Recording an unbound native enum preserves its labels and reports the missing codec");
            Require(SchemaSnapshotTransform.Apply(catalog, [], [], [], UnresolvedTypePolicy.Error).Snapshot == null,
                "A native enum needs an explicit codec");
            Require(SchemaSnapshotTransform.Apply(catalog, [], [], [mapped with { Target = id.Id }], UnresolvedTypePolicy.Error).Snapshot != null,
                "A column-specific codec resolves a native enum");
            var typeBinding = mapped with { Target = tag.Id };
            var missingColumnCodec = new SchemaOverride(id.Id, TypeBinding: new("Example.Carrier", "Example.Types.Other"));
            Require(SchemaSnapshotTransform.Apply(catalog, [], [], [typeBinding, missingColumnCodec], UnresolvedTypePolicy.Error).Snapshot == null,
                "A replacement column binding without a codec supersedes the type-level codec");
            Require(SchemaSnapshotTransform.Apply(catalog, [], [], [typeBinding, new(id.Id, "DisplayName")], UnresolvedTypePolicy.Error).Snapshot != null,
                "Renaming a column preserves its inherited type-level codec");
        }

        var shadowed = unresolved with { Types = [unresolved.Types[0] with { Binding = mapped.TypeBinding }] };
        var missingCodec = new SchemaOverride(integer.Id, TypeBinding: new("Example.Carrier", "Example.Types.Other"));
        Require(SchemaSnapshotTransform.Apply(shadowed, [], [], [missingCodec], UnresolvedTypePolicy.Error).Snapshot == null,
            "A replacement binding supersedes the stored codec");
        CheckErrors(archive with { Relations = [relation with { Columns = [id with { Ordinal = 5 }] }] }, "ORMSCHEMA003");

        var wide = Fixture.Column(relation, "Text", 1, integer.Id) with { Nullable = true, Facets = new(Length: 80),
            Generation = new(SchemaColumnGenerationKind.Default, "NULL", null) };
        var narrow = id with { Facets = new(Length: 40) };
        var composite = new SchemaKey(SchemaIdentity.Key(relation.Id, SchemaKeyKind.Primary, "", [wide.Id, id.Id]),
            "", SchemaKeyKind.Primary, [wide.Id, id.Id]);
        var pair = archive with { Relations = [relation with { Columns = [wide, narrow], Keys = [composite] }] };
        var round = SchemaSnapshotCodec.Read(SchemaSnapshotCodec.Write(pair)).Snapshot!.Relations.Single();
        Require(round.Keys.Single().Columns.SequenceEqual([wide.Id, id.Id]), "CompositeKeyOrder");
        Require(round.Columns[0].TypeId == round.Columns[1].TypeId && round.Columns[0].Facets.Length == 40 &&
            round.Columns[1].Facets.Length == 80, "TypmodSamePhysicalType");
        Require(round.Columns[1].Nullable && round.Columns[1].Generation.Expression == "NULL" &&
            round.Columns[0].Generation.Kind == SchemaColumnGenerationKind.None && round.Columns[0].Generation.Expression == null, "GeneratedAndDefault");
        CheckErrors(pair with { Relations = [relation with { Columns = [wide, narrow with { Ordinal = 1 }] }] }, "ORMSCHEMA003");
        var seq = new SchemaIdentityOptions("-99999999999999999999999999", "1", null, null, "64", false);
        var generated = id with { Generation = new(SchemaColumnGenerationKind.IdentityAlways, null, seq) };
        var identity = archive with { Relations = [relation with { Columns = [generated] }] };
        Require(SchemaSnapshotCodec.Read(SchemaSnapshotCodec.Write(identity)).Snapshot!.Relations[0].Columns[0].Generation.Identity == seq, "IdentityStructuralOnly");
        CheckErrors(archive with { Relations = [relation with { Columns = [generated with
            { Generation = generated.Generation with { Identity = seq with { Start = "-0" } } }] }] }, "ORMSCHEMA005");
        Filters(archive, domain, tag);
        Names(archive);
        JsonFailures(canonical);
        Metadata(archive);
        Large(archive);
        Console.WriteLine("Schema v1 canonical, identity, naming, filtering and compiler metadata checks passed in Native AOT.");
    }

    private static void Filters(SchemaSnapshot archive, SchemaType domain, SchemaType tag)
    {
        var parent = archive.Relations.Single();
        var id = parent.Columns.Single() with { TypeId = domain.Id };
        parent = parent with { Columns = [id] };
        var key = new SchemaKey(SchemaIdentity.Key(parent.Id, SchemaKeyKind.Primary, "pk", [id.Id]), "pk", SchemaKeyKind.Primary, [id.Id]);
        parent = parent with { Keys = [key] };
        var name = new SchemaQualifiedName("", null, "child*😀");
        var child = parent with { Id = SchemaIdentity.Relation(parent.Kind, name), Name = name, Keys = [], Columns = [] };
        var source = Fixture.Column(child, "ref", 0, archive.Types[0].Id);
        var fk = new SchemaForeignKey(SchemaIdentity.ForeignKey(child.Id, "fk", [source.Id], parent.Id, [id.Id]), "fk",
            [source.Id], parent.Id, parent.Name, [new(id.Id, id.Name, id.TypeId, id.Facets, id.Dimensions)], key.Id, false,
            SchemaReferentialAction.Cascade, SchemaReferentialAction.SetNull, SchemaForeignKeyMatch.Full, true, false);
        child = child with { Columns = [source], ForeignKeys = [fk] };
        var model = archive with { Relations = [parent, child], Types = [archive.Types[0], tag, domain] };
        var filter = new SchemaNameFilter("", null, "*\\*😀");
        var result = SchemaSnapshotTransform.Apply(model, [filter], [], [], UnresolvedTypePolicy.Error);
        Require(result.Diagnostics.IsEmpty && result.Snapshot!.Relations.Single().Id == child.Id, "NullEmptyWildcardFilter");
        var external = result.Snapshot!.Relations[0].ForeignKeys.Single();
        Require(external.ExternalTarget && external.TargetKeyId == key.Id && external.TargetColumns[0].TypeId == domain.Id &&
            result.Snapshot.Types.Any(t => t.Id == tag.Id), "ExternalForeignKeyTypeClosure");
        Require(SchemaSnapshotTransform.Apply(model, [filter], [filter], [], UnresolvedTypePolicy.Error).Snapshot!.Relations.IsEmpty, "Exclusion wins");
        Require(SchemaSnapshotTransform.Apply(model, [filter with { NamePattern = "\\x" }], [], [], UnresolvedTypePolicy.Error).Snapshot == null, "Invalid glob");
        Require(SchemaSnapshotTransform.Apply(model, [filter], [], [new(parent.Id, "Absent")], UnresolvedTypePolicy.Error)
            .Diagnostics.Any(d => d.Code == "ORMSCHEMA006"), "UnknownOverrideAfterSelection");
        var type = new SchemaOverride(archive.Types[0].Id, TypeBinding: new("Example.A", "Example.Sql.A"));
        var column = new SchemaOverride(source.Id, TypeBinding: new("Example.B", "Example.Sql.B"));
        var bound = SchemaSnapshotTransform.Apply(model, [], [], [type, column], UnresolvedTypePolicy.Error).Snapshot!;
        Require(SchemaBindingResolver.Resolve(bound, source.Id) == column.TypeBinding &&
            SchemaBindingResolver.Resolve(bound, type.Target) == type.TypeBinding, "Column versus type binding");
        Require(SchemaSnapshotCodec.Fingerprint(bound) == SchemaSnapshotCodec.Fingerprint(
            SchemaSnapshotTransform.Apply(bound, [], [], [column, type], UnresolvedTypePolicy.Error).Snapshot!), "Authoritative replacement is idempotent");
        CheckErrors(model with { Relations = [child] }, "ORMSCHEMA004");
        CheckErrors(model with { Relations = [parent, child with { ForeignKeys = [fk with { TargetKeyId = source.Id }] }] }, "ORMSCHEMA004");
        CheckErrors(model with { Relations = [parent, child with { ForeignKeys = [fk with { TargetColumns = [] }] }] }, "ORMSCHEMA004");
        CheckErrors(model with { Relations = [parent, child with { ForeignKeys = [fk with { TargetColumns = [fk.TargetColumns[0] with { TypeId = tag.Id }] }] }] }, "ORMSCHEMA004");
        CheckErrors(bound with { Overrides = [type, type] }, "ORMSCHEMA006");
        CheckErrors(bound with { Overrides = [column with { TypeBinding = new("Invalid()", "Example.Sql.B") }] }, "ORMSCHEMA006");
    }

    private static void Names(SchemaSnapshot archive)
    {
        var relation = archive.Relations[0];
        var sql = new[] { "class", "a-b", "a_u002D_b", "Table", "a", "A", "9Grüße", "😀", "日本", "𐐀" };
        var columns = sql.Select((name, ordinal) => Fixture.Column(relation, name, ordinal, archive.Types[0].Id)).ToImmutableArray();
        var model = archive with { Relations = [relation with { Columns = columns }] };
        var names = SchemaIdentifierMap.Create(model);
        Require(names[columns[0].Id] == "@class" && names[columns[3].Id] == "Table__59ff5ed20913", "KeywordCollision");
        Require(names[columns[1].Id] == "a_u002D_b__1d7263780f2a" && names[columns[2].Id] == "a_u002D_b__556b8d6057f3", "EscapedNameCollision");
        Require(names[columns[4].Id] != names[columns[5].Id] && names[columns[6].Id] == "_9Grüße" &&
            names[columns[7].Id] == "_u01F600_" && names[columns[8].Id] == "日本" && names[columns[9].Id] == "_u010400_", "QuotedUnicode");
        CheckErrors(model with { Overrides = [new(columns[0].Id, "As")] }, "ORMSCHEMA006");
        CheckErrors(model with { Overrides = [new(relation.Id, "Table")] }, "ORMSCHEMA006");
        CheckErrors(model with { Overrides = [new(columns[9].Id, "𐐀")] }, "ORMSCHEMA006");
        CheckErrors(model with { Overrides = [new(columns[0].Id, "bad-name")] }, "ORMSCHEMA006");
        var renamed = model with { Overrides = [new(columns[0].Id, "Renamed")] };
        Require(SchemaIdentifierMap.Create(renamed)[columns[0].Id] == "Renamed" && model.Relations[0].Columns[0].Name == "class", "Override preserves SQL name");
    }

    private static void JsonFailures(byte[] bytes)
    {
        var json = Encoding.UTF8.GetString(bytes);
        string[] invalid = [json.Replace("\"formatVersion\": 1", "\"formatVersion\": 1, \"formatVersion\": 1"),
            json.Replace("\"namespace\"", "\"secret-value\""), json.Replace("\"INTEGER\"", "\"\\uD800\""),
            json.Replace("\"strict\": true", "\"strict\": false,"), json.Replace("1,", "1/*bad*/,"), json.Replace("1,", "1e900,")];
        foreach (var input in invalid)
        {
            var result = SchemaSnapshotCodec.Read(Encoding.UTF8.GetBytes(input));
            Require(result.Snapshot == null && result.Diagnostics[0].Code == "ORMSCHEMA001" &&
                !result.Diagnostics[0].Message.Contains("secret-value", StringComparison.Ordinal), "Strict JSON and safe diagnostics");
        }
        Require(SchemaSnapshotCodec.Read(Encoding.UTF8.GetBytes(invalid[0])).Diagnostics[0].JsonPointer == "/formatVersion", "DuplicateJsonProperty");
        Require(SchemaSnapshotCodec.Read([0xff]).Snapshot == null, "Invalid UTF-8");
    }

    private static void Metadata(SchemaSnapshot archive)
    {
        var supplementary = new string('x', 16383) + "😀after";
        var split = SchemaMetadata.Split(supplementary).ToArray();
        Require(split[0].Length == 16383 && split[1].StartsWith("😀", StringComparison.Ordinal) &&
            string.Concat(split) == supplementary, "Surrogate at the metadata chunk boundary");
        var stable = SchemaMetadata.Create(archive);
        var large = archive with { Profile = archive.Profile with { Settings = [new("semantic", new string('x', 24000))] } };
        var parts = SchemaMetadata.Create(large);
        Require(parts.Length > 1 && parts[0].CanonicalJsonChunk.Length == 16384 &&
            SchemaMetadata.Read(parts.Reverse().ToImmutableArray()).Snapshot != null, "Ordered chunk reassembly");
        Require(SchemaMetadata.Read([parts[0], parts[0]]).Snapshot == null && SchemaMetadata.Read([parts[1]]).Snapshot == null, "Duplicates/missing chunks");
        Require(SchemaMetadata.Read(stable.SetItem(0, stable[0] with { CanonicalHash = parts[0].CanonicalHash })).Snapshot == null, "Stale hash");
        Require(SchemaMetadata.Read(stable.SetItem(0, stable[0] with { SchemaId = "korda-schema-v1:Other" })).Snapshot == null, "Mismatched output namespace");
        Require(SchemaMetadata.Read(stable.SetItem(0, stable[0] with { CanonicalJsonChunk = "\uDFFF" })).Snapshot == null, "Invalid chunk Unicode");
    }

    private static void Large(SchemaSnapshot archive)
    {
        var r = archive.Relations[0];
        var model = archive with { Relations = [r with { Columns = Enumerable.Range(0, 1000)
            .Select(i => Fixture.Column(r, "field_" + i.ToString(CultureInfo.InvariantCulture), i, archive.Types[0].Id)).ToImmutableArray() }] };
        long start = GC.GetAllocatedBytesForCurrentThread();
        var bytes = SchemaSnapshotCodec.Write(model);
        Require(SchemaSnapshotCodec.Write(SchemaSnapshotCodec.Read(bytes).Snapshot!).SequenceEqual(bytes), "Large canonical round trip");
        Require(GC.GetAllocatedBytesForCurrentThread() - start < 128L * 1024 * 1024, "Large snapshot allocation budget");
    }

    private static void CheckErrors(SchemaSnapshot snapshot, string code)
    {
        Require(SchemaSnapshotValidator.Validate(snapshot).Any(d => d.Code == code && d.Severity == SchemaDiagnosticSeverity.Error), code);
        try { SchemaSnapshotCodec.Write(snapshot); }
        catch (SchemaValidationException e) when (e.Diagnostics.Any(d => d.Code == code)) { return; }
        throw new InvalidOperationException("Invalid model produced bytes: " + code);
    }
}

internal static class Fixture
{
    internal static SchemaSnapshot Archive()
    {
        var name = new SchemaQualifiedName(null, null, "INTEGER");
        var type = new SchemaType(SchemaIdentity.Type(name), name, SchemaTypeKind.Scalar, null, null, null, [], [], new(),
            new("System.Int64", "Korda.Orm.SqlTypes.Int64"));
        var table = new SchemaQualifiedName(null, null, "Archive");
        var relation = new SchemaRelation(SchemaIdentity.Relation(SchemaRelationKind.Table, table), SchemaRelationKind.Table,
            table, [], [], [], new(false, true));
        return new(1, new("sqlite-3.45", "Sqlite", "3.45.3", []), new("Example.Archive", true, false),
            [type], [relation with { Columns = [Column(relation, "Id", 0, type.Id) with { Options = new(true, false) }] }], []);
    }

    internal static SchemaColumn Column(SchemaRelation relation, string name, int ordinal, SchemaId type) =>
        new(SchemaIdentity.Column(relation.Id, name), ordinal, name, type, false, new(), [],
            new(SchemaColumnGenerationKind.None, null, null), false, new());
}
