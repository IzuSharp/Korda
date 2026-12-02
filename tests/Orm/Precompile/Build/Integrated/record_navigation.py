"""Exercise completed foreign keys with actual captured records, finite collections and signed/null values."""

SETUP = '''
var parents = Table.Define(Sql.Name("nav_parents"), [new(["region","id"],true,true)]);
var children = Table.Define(Sql.Name("nav_children"));
var id=parents.Column("id",SqlTypes.Int32); var region=parents.Column("region",SqlTypes.Int32);
var cid=children.Column("id",SqlTypes.Int32); var link=children.Column("parent_id",SqlTypes.NullableInt32); var area=children.Column("region",SqlTypes.Int32);
var parentRows=Sql.TableRow(parents,Sql.SelectDynamic(id,region).Projection);
var childRows=Sql.TableRow(children,Sql.SelectDynamic(cid,link,area).Projection);
var constraint=Sql.ForeignKey((IEnumerable<IField>)new IField[]{area,link}).References(parents,region,id);
var key=constraint.RecordReference(childRows,parentRows);
var first=childRows.Record(values[0]);
var second=childRows.Record(values[1]);
var missing=childRows.Record(values[2]);
var p1=parentRows.Record(values[3]);
var p2=parentRows.Record(values[4]);'''

TYPED_SETUP = SETUP.replace('Sql.SelectDynamic(id,region)', 'Sql.Select(id.As("id"),region.As("region"))').replace(
    'Sql.SelectDynamic(cid,link,area)', 'Sql.Select(cid.As("id"),link.As("parent_id"),area.As("region"))')
SCALAR_SETUP = '''
var parents=Table.Define(Sql.Name("nav_parents"),[new(["id"],true,true)]);
var children=Table.Define(Sql.Name("nav_children"));
var id=parents.Column("id",SqlTypes.Int32); var link=children.Column("parent_id",SqlTypes.NullableInt32);
var parentRows=Sql.TableRow(parents,Sql.Select(id).Projection);
var childRows=Sql.TableRow(children,Sql.Select(link).Projection);
var constraint=Sql.ForeignKey((IEnumerable<IField>)new IField[]{link}).References(parents,id);
var key=constraint.RecordReference(childRows,parentRows);
var first=childRows.Record(values[5]); var p1=parentRows.Record(values[6]);'''

CASES = {
    'TypedRowParent': ('key.Parent(first)', 'keyId == 1 ? 1 : 0'),
    'TypedRowsChildren': ('key.Children(p1,p2,p1)', 'keyId == 1 ? 3 : 1'),
    'TypedScalarParent': ('key.Parent(first)', 'keyId == 1 ? 2 : 0'),
    'TypedScalarChildren': ('key.Children(p1)', 'keyId == 1 ? 3 : 0'),
    'SingleParent': ('key.Parent(first)', 'keyId == 1 ? 1 : 0'),
    'FilteredParents': ('key.Parents(first,second)', '0'),
    'ProjectedChildren': ('key.Children(p1)', 'keyId == 1 ? 1 : 0'),
    'InlineParent': ('constraint.RecordReference(childRows,parentRows).Parent(first)', 'keyId == 1 ? 1 : 0'),
    'SingleNullParent': ('key.Parent(missing)', '0'),
    'ArrayParents': ('key.Parents(first,first,second,missing)', 'keyId == 1 ? 2 : 1'),
    'EnumerableParents': ('key.Parents((IEnumerable<SqlTableRecord<DynamicRecord>>)new[]{second,first})', 'keyId == 1 ? 2 : 1'),
    'EmptyParents': ('key.Parents()', '0'),
    'SingleChildren': ('key.Children(p1)', 'keyId == 1 ? 2 : 0'),
    'ArrayChildren': ('key.Children(p1,p2,p1)', 'keyId == 1 ? 3 : 1'),
    'EnumerableChildren': ('key.Children((IEnumerable<SqlTableRecord<DynamicRecord>>)new[]{p2,p1})', 'keyId == 1 ? 3 : 1'),
    'RecordParent': ('first.Parent(key)', 'keyId == 1 ? 1 : 0'),
    'RecordParents': ('new[]{first,missing,second}.Parents(key)', 'keyId == 1 ? 2 : 1'),
    'RecordChildren': ('p1.Children(key)', 'keyId == 1 ? 2 : 0'),
    'RecordSetChildren': ('ForeignKeyNavigation.Children(key:key, records:new[]{p1,p2,p1})', 'keyId == 1 ? 3 : 1'),
}


def prepare(app):
    source = ['using Korda.Orm; using Korda.Orm.Execution;', 'internal static class CompiledRecordNavigation {']
    checks = []
    for method, (table, expected) in CASES.items():
        query = (f'Sql.Select(Sql.One()).From({table}).FirstOrDefault(s)' if method == 'ProjectedChildren' else
                 f'Sql.Select(Sql.Count()).From({table}).Where(Sql.False()).Single(s)' if method == 'FilteredParents' else
                 f'Sql.Select(Sql.Count()).From({table}).Single(s)')
        setup = TYPED_SETUP if method.startswith('TypedRow') else SCALAR_SETUP if method.startswith('TypedScalar') else SETUP
        source.append(f'''internal static long {method}(OrmSession s, DynamicRecord[] values) {{ {setup}
            var before=Table.Define(Sql.Name("before_query")).Id.Value;
            var answer={query};
            if (Table.Define(Sql.Name("after_query")).Id.Value != before+2) throw new Exception("{method} relation identities");
            return answer; }}''')
        checks.append(f'if ((compiled ? CompiledRecordNavigation.{method}(s,values) : OrdinaryRecordNavigation.{method}(s,values)) != ({expected})) throw new Exception("{method}");')
    text = '\n'.join(source + ['}'])
    (app / 'CompiledRecordNavigation.cs').write_text(text)
    (app / 'OrdinaryRecordNavigation.cs').write_text(text.replace('internal static class CompiledRecordNavigation',
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Ordinary record navigation control.")] internal static class OrdinaryRecordNavigation'))
    dynamic = '''using Korda.Orm; using Korda.Orm.Execution;
[SqlPrecompile(SqlPrecompilePolicy.Auto)] internal static class DynamicRecordNavigation {
    internal static long Once(OrmSession s, DynamicRecord[] values, bool fail) {''' + SETUP + '''
        int entered = 0, yielded = 0;
        IEnumerable<SqlTableRecord<DynamicRecord>> Records() {
            if (++entered != 1) throw new Exception("Repeated navigation enumeration.");
            ++yielded; yield return first;
            if (fail) throw new InvalidOperationException("Navigation source failed.");
            ++yielded; yield return second;
        }
        try {
            long count = Sql.Select(Sql.Count()).From(key.Parents(Records())).Single(s);
            if (fail || entered != 1 || yielded != 2) throw new Exception("Navigation enumeration order.");
            return count;
        } catch (InvalidOperationException e) when (fail && e.Message == "Navigation source failed." && entered == 1 && yielded == 1) {
            return -1;
        }
    }
}'''
    (app / 'DynamicRecordNavigation.cs').write_text(dynamic)
    (app / 'RecordNavigationConsumer.cs').write_text('''using Korda.Orm; using Korda.Orm.Execution; using System.Data.Common;
internal static class RecordNavigationConsumer {
    [SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Read actual records for both navigation paths.")]
    private static DynamicRecord Child(OrmSession s, int selector) {
        var table=Table.Define(Sql.Name("nav_source_children"));
        var id=table.Column("id",SqlTypes.Int32); var link=table.Column("parent_id",SqlTypes.NullableInt32); var region=table.Column("region",SqlTypes.Int32);
        return Sql.SelectDynamic(id,link,region).From(table).Where(id.Eq(Sql.Value(selector))).Single(s);
    }
    [SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Read actual records for both navigation paths.")]
    private static DynamicRecord Parent(OrmSession s, int selector) {
        var table=Table.Define(Sql.Name("nav_source_parents"));
        var id=table.Column("id",SqlTypes.Int32); var region=table.Column("region",SqlTypes.Int32);
        return Sql.SelectDynamic(id,region).From(table).Where(id.Eq(Sql.Value(selector))).Single(s);
    }
    [SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Read a nullable scalar record for both navigation paths.")]
    private static DynamicRecord ChildLink(OrmSession s,int selector) {
        var t=Table.Define(Sql.Name("nav_source_children")); var id=t.Column("id",SqlTypes.Int32); var link=t.Column("parent_id",SqlTypes.NullableInt32);
        return Sql.SelectDynamic(link).From(t).Where(id.Eq(Sql.Value(selector))).Single(s);
    }
    [SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Read a scalar record for both navigation paths.")]
    private static DynamicRecord ParentId(OrmSession s,int selector) {
        var t=Table.Define(Sql.Name("nav_source_parents")); var id=t.Column("id",SqlTypes.Int32);
        return Sql.SelectDynamic(id).From(t).Where(id.Eq(Sql.Value(selector))).Single(s);
    }
    internal static void Verify(DbConnection db, OrmSession s) {
        foreach (string sql in new[] {"CREATE TEMPORARY TABLE IF NOT EXISTS nav_parents (id INTEGER NOT NULL, region INTEGER NOT NULL)",
            "CREATE TEMPORARY TABLE IF NOT EXISTS nav_children (id INTEGER NOT NULL,parent_id INTEGER,region INTEGER NOT NULL)",
            "CREATE TEMPORARY TABLE IF NOT EXISTS nav_source_children (id INTEGER NOT NULL,parent_id INTEGER,region INTEGER NOT NULL)",
            "CREATE TEMPORARY TABLE IF NOT EXISTS nav_source_parents (id INTEGER NOT NULL,region INTEGER NOT NULL)",
            "DELETE FROM nav_source_children", "DELETE FROM nav_source_parents", "INSERT INTO nav_source_parents VALUES (1,7),(-17,7),(2,7)",
            "INSERT INTO nav_source_children VALUES (90,-17,7),(91,1,7),(92,2,7),(93,NULL,7)", "DELETE FROM nav_parents", "DELETE FROM nav_children", "INSERT INTO nav_parents VALUES (1,7),(2,7),(1,9),(3,7)",
            "INSERT INTO nav_children VALUES (10,1,7),(11,2,7),(12,1,7),(13,NULL,7),(14,1,9)"}) {
            using var command=db.CreateCommand(); command.CommandText=sql; command.ExecuteNonQuery();
        }
        foreach (int keyId in new[] {1,-17}) {
            DynamicRecord[] values = [Child(s, keyId == 1 ? 91 : 90), Child(s,92), Child(s,93), Parent(s,keyId), Parent(s,2), ChildLink(s,keyId == 1 ? 91 : 90), ParentId(s,keyId)];
            if (DynamicRecordNavigation.Once(s,values,false) != (keyId==1 ? 2 : 1) || DynamicRecordNavigation.Once(s,values,true) != -1)
                throw new Exception("A dynamic navigation record source changed behavior.");
            foreach (bool compiled in new[] {false,true}) {
''' + '\n'.join(checks) + '\n} } } }')


def verify_manifest(app, manifest):
    for path in ('CompiledRecordNavigation.cs','OrdinaryRecordNavigation.cs'):
        lines=(app/path).read_text().splitlines()
        sites=[s for s in manifest['sites'] if s['source']['logicalPath']==path]
        seen=set()
        for site in sites:
            method=next(l for l in reversed(lines[:site['source']['startLine']]) if l.startswith('internal static long ')).split('(')[0].split()[-1]
            assert method not in seen,method
            seen.add(method)
            if path.startswith('Compiled'):
                direction='reference.parents' if 'Parent' in method else 'reference.children'
                assert site['classification']=='Compiled' and site['templates'] and direction in site['bindingIds'],(method,site)
                if method == 'InlineParent':
                    assert 'reference.declare' in site['bindingIds'], site
            else:
                assert site['classification']=='RuntimeExplicit',(method,site)
        assert seen==set(CASES),seen ^ set(CASES)
    dynamic, = (s for s in manifest['sites'] if s['source']['logicalPath'] == 'DynamicRecordNavigation.cs')
    assert dynamic['classification'] == 'RuntimeOptimizationMiss' and dynamic['missReasons'] == ['ORMPC004'], dynamic
