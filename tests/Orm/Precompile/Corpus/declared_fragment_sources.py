"""Exercise pinned X01 overloads at their original typed roles and declared database profiles."""

from collections import defaultdict
import json
from pathlib import Path
import sys

from cte_degrees import write_groups
from routine_composite_sources import checked
from scalar_operators import documentation_id

ROOT = Path(__file__).resolve().parents[4]
PROFILES = {
    'PostgreSql': 'PostgreSqlProfile.Create()',
    'Sqlite': 'SqliteProfile.Create()',
    'MySql': 'MySqlProfile.Create(0)',
    'MariaDb': 'MariaDbProfile.Create(0)',
}
PROJECTION = 'Sql.Select(Sql.One().As("n")).Projection'
QUERY = 'SELECT n FROM declared_frag_input WHERE '
PART = 'SqlTemplatePart.From'
INTS = f'{PART}(Sql.Literal(7)),{PART}(Sql.Two())'
CELL = f'{PART}(Sql.Literal("cell"))'


def fragment(factory, text, parts=''):
    args = ',' + parts if parts else ''
    return f'Sql.Fragment({factory},{json.dumps(text)}{args})'


def sample(source, method, family):
    native = PROFILES[family]
    signature = source['Signature']
    op = source['OperationId']
    bound = '... ' in signature
    wrapped = '(SQL ' in signature
    obj = 'Object... ' in signature
    if op == 'declared.storage':
        base = 'Sql.CreateTable("fragment_storage").Column("n",SqlTypes.Int32).PrimaryKey("n")'
        clause = {'PostgreSql': 'WITH (fillfactor = 73)', 'Sqlite': 'WITHOUT ROWID',
                  'MySql': 'ENGINE=InnoDB', 'MariaDb': 'ENGINE=InnoDB'}[family]
        if wrapped:
            args = fragment(native, clause)
        elif obj:
            args = native + ',"WITH (fillfactor = {0})",Sql.Literal(73)'
        elif bound:
            args = (native + ',"WITH (fillfactor = {0})",SqlTemplatePart.From(Sql.Literal(73))' if family == 'PostgreSql'
                    else native + ',' + json.dumps(clause) + ',new SqlTemplatePart[]{}')
        else:
            args = native + ',' + json.dumps(clause)
        query = f'{base}.Storage({args}).ToCommand().Execute(session)'
        body = '{ '+query+'; return 1; }'
        return body, 'InvalidStorage' if obj and family != 'PostgreSql' else 'Storage'

    if op in ('declared.raw','declared.command'):
        query = 'UPDATE declared_frag_input SET value=7 WHERE n=2'
        if op == 'declared.raw':
            stmt = f'Sql.Raw({native},"UPDATE declared_frag_input SET value=7 WHERE n=2 AND tag=\'{{9}}?\'").AsCommand()'
        elif wrapped:
            stmt = f'{fragment(native,query)}.AsCommand()'
        elif bound:
            query = 'UPDATE declared_frag_input SET value={0} WHERE n={1} AND value<>{0}'
            args = 'Sql.Value(7),Sql.Value(2)' if obj else f'{PART}(Sql.Value(7)),{PART}(Sql.Value(2))'
            stmt = f'Sql.Command({native},{json.dumps(query)},{args})'
        else:
            stmt = f'Sql.Command({native},{json.dumps(query)})'
        return f'{{ var changed={stmt}.Execute(session); return checked((int)changed); }}', 'Command'

    if op in ('declared.result-query', 'declared.list'):
        if op == 'declared.list':
            elements = INTS
            if 'Collection<' in signature:
                elements = '(System.Collections.Generic.IEnumerable<SqlTemplatePart>)new SqlTemplatePart[]{'+elements+'}'
            query = f'Sql.ResultQuery({native},"{QUERY}n IN ({{0}}) AND value=12",{PROJECTION},SqlTemplatePart.List({elements}))'
            expected = 2
        elif wrapped:
            query = f'Sql.ResultQuery({fragment(native,QUERY+"n=7")},{PROJECTION})'
            expected = 7
        elif bound:
            query = f'Sql.ResultQuery({native},"{QUERY}n={{0}} AND n<>{{1}}",{PROJECTION},{INTS})'
            expected = 7
        else:
            query = f'Sql.ResultQuery({native},"{QUERY}n=2",{PROJECTION})'
            expected = 2
        return checked(query, expected)[0], 'Query'

    if op == 'declared.table':
        text = '(SELECT n FROM declared_frag_input WHERE n=7)'
        table = fragment(native, '(SELECT n FROM declared_frag_input WHERE n={0})', f'{PART}(Sql.Literal(7))') if bound else fragment(native, text)
        table += f'.AsTable("f",{PROJECTION}.Shape)'
        return checked(f'Sql.Select(Sql.One()).From({table})', 1)[0], 'Query'

    if op == 'declared.condition':
        expr = fragment(native, '{0} > {1}', INTS) if bound else fragment(native, '7 > 2')
        return checked(f'Sql.Select(Sql.One()).Where({expr}.AsCondition())', 1)[0], 'Query'

    if op in ('declared.field', 'declared.inferred-field', 'declared.fragment'):
        known = fragment(native, '{0}', CELL)
        opaque = fragment(native, "'cell'")
        if not method['Parameters'] and method['GenericArity'] == 0 and method['MethodName'] == 'AsField':
            sql = f'Sql.SelectDynamic({known}.AsField()).First(session)'
            return f'{{ var record={sql}; return record.Get(0,SqlTypes.Text)=="cell" ? 1 : 0; }}', 'Query'
        if method['MethodName'] == 'AsField' and not method['Parameters']:
            expr = known+'.AsField<string>()'
        else:
            expr = (known if bound else opaque)+'.AsField(SqlTypes.Text)'
        return checked(f'Sql.Select({expr})','"cell"')[0], 'Query'
    raise ValueError(source['Id'])


def write(directory, only_families=None, only=None):
    directory.mkdir(parents=True, exist_ok=True)
    spec = json.loads((ROOT/'src/Orm/Language/Catalog/operations/X01.json').read_bytes())
    groups = defaultdict(list)
    rows = []
    for source in spec['Signatures']:
        if only is not None and source['Id'] not in only:
            continue
        for i, method in enumerate(source['CSharpMethods']):
            for family in only_families or PROFILES:
                source_id = source['Id']
                role = source['OperationId']
                if role not in ('declared.raw', 'declared.command', 'declared.storage', 'declared.field',
                                'declared.inferred-field', 'declared.table', 'declared.condition',
                                'declared.fragment', 'declared.list', 'declared.result-query'):
                    continue
                body, scenario = sample(source, method, family)
                identity = source['DeclaringType'].rsplit('.',1)[-1]
                name = 'Read'+identity+source_id.rsplit('.', 1)[-1]+str(i)+family
                group = 'Fragment'+family+identity
                if scenario == 'InvalidStorage':
                    group += 'Invalid'
                group += {'declared.command':'Dml','declared.raw':'Dml','declared.storage':'Storage'}.get(role,'Read')
                groups[group].append((name, body, 1, False))
                rows.append(dict(group=group, method=name, source=source_id, symbol=documentation_id(method),
                                 operation=role, provider=family, scenario=scenario,
                                 expectedDiagnostic='ORMPC008' if scenario=='InvalidStorage' else None))
                if role == 'declared.inferred-field' and not method['Parameters']:
                    opaque = fragment(PROFILES[family], "LOWER('A')")
                    query = (f'Sql.SelectDynamic({opaque}.AsField()).First(session).Get(0,SqlTypes.Text)'
                             if method['GenericArity']==0 else f'Sql.Select({opaque}.AsField<string>()).First(session)')
                    invalid = 'InvalidWitness'+group
                    member = 'Opaque'+name
                    groups[invalid].append((member, f'{{ var value={query}; return value=="a" ? 1 : 0; }}', 1, False))
                    rows.append(dict(group=invalid, method=member, source=source_id, symbol=documentation_id(method),
                                     operation=role, provider=family, scenario='InvalidWitness', expectedDiagnostic='ORMPC008'))

    actual = {r['source'] for r in rows}
    if only is None:
        assert len(actual) == 46
    else:
        assert actual == only
    write_groups(directory, groups, 'Check the ordinary declared SQL result, row count and guarded grammar.')
    (directory/'declared-fragment-sources.json').write_text(json.dumps(rows,indent=2)+'\n')


if __name__=='__main__':
    write(Path(sys.argv[1]))
