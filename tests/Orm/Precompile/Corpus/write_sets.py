"""Resolve each assignment overload against an independently observed physical mutation."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from merge_predicates import write_groups
from scalar_operators import documentation_id


OPERATIONS = {'insert.set', 'insert.update-set', 'insert.start-row', 'insert.add-record', 'update.set', 'update.set-null'}
SETUP = ('var t=Table.Define(Sql.Name("write_set_rows")); var id=t.Column("id",SqlTypes.Int32); '
         'var val=t.Column("v",SqlTypes.NullableInt32); var tag=t.Column("tag",SqlTypes.Text.AsNullableReference()); ')
INSERT = 'Sql.InsertInto(t)'
RECORD = 'new InsertRecord(Sql.Set(val,Sql.Literal((int?)707)))'
SECOND = 'new InsertRecord(Sql.Set(id,Sql.Literal(202)),Sql.Set(val,Sql.Literal((int?)708)))'
BASE_ROW = '.Set(id,Sql.Literal(201)).Set(val,Sql.Literal((int?)707))'
PROPOSED = INSERT + '.Columns(id,val).Values(Sql.Literal(201),Sql.Literal((int?)199)).AsInsert()'


def assignment(method):
    member = method['MethodName']
    args = method['Parameters']
    tail = args[-1]['Type']
    if member == 'SetNull':
        return 'val', 'Null'
    if 'IReadOnlyDictionary' in tail:
        return 'new System.Collections.Generic.Dictionary<IField,object?>{[val]=(int?)707,[tag]="mapped"}', 'Map'
    if tail.endswith('Assignment[]'):
        return 'new Assignment[]{Sql.Set(val,Sql.Literal((int?)707)),Sql.Set(tag,Sql.Literal("mapped",SqlTypes.Text.AsNullableReference()))}', 'Map'
    if tail.endswith('InsertRecord'):
        return RECORD, 'Value'
    if tail.endswith('InsertRecord[]') or 'IEnumerable`1<Korda.Orm.InsertRecord>' in tail:
        first = 'new InsertRecord(Sql.Set(id,Sql.Literal(201)),Sql.Set(val,Sql.Literal((int?)707)))'
        records = 'new InsertRecord[]{' + first + ',' + SECOND + '}'
        return ('(System.Collections.Generic.IEnumerable<InsertRecord>)' if 'IEnumerable' in tail else '') + records, 'Pair'
    if tail.startswith('Korda.Orm.Query'):
        if member == 'SetReference':
            return 'tag,Sql.Select(Sql.Literal("selected",SqlTypes.Text))', 'Text'
        value = '(int?)707' if 'Nullable' in tail else '707'
        return f'val,Sql.Select(Sql.Literal({value}))', 'Value'
    if tail.startswith('Korda.Orm.Field'):
        return 'val,Sql.Literal((int?)707)', 'Value'
    if tail == '!!0':
        return 'val,(int?)707', 'Value'
    raise ValueError((member, tail))


def examples(row, method):
    source = row['OperationId']
    owner = method['DeclaringType']
    member = method['MethodName']
    parameters = method['Parameters']
    receiver = parameters[0]['Type'] if owner.endswith('.DmlOperations') else owner
    if any(p['Type'].startswith('Korda.Orm.Param`') for p in parameters):
        # The installed explicit-write fixture supplies the handle, checks a missing bag and binds SQL NULL.
        return
    if source == 'insert.start-row':
        command = (INSERT + BASE_ROW + '.NewRecord().Set(' + SECOND + ')' if receiver.endswith('.InsertSetRows')
                   else INSERT + '.NewRecord()' + BASE_ROW + '.AddRecord(' + SECOND + ')')
        yield command + '.AsInsert()', 'Insert', 'Pair', 'Portable'
        return
    if source == 'insert.add-record':
        command = INSERT + BASE_ROW + '.AddRecord(' + SECOND + ')' if receiver.endswith('.InsertSetRows') else INSERT + '.AddRecord(' + RECORD + ').Set(id,Sql.Literal(201))'
        yield command + '.AsInsert()', 'Insert', 'Pair' if receiver.endswith('.InsertSetRows') else 'Value', 'Portable'
        return
    args, outcome = assignment(method)
    if source.startswith('update.'):
        yield f'Sql.Update(t).{member}({args}).Where(id.Eq(Sql.Literal(201)))', 'Update', outcome, 'Portable'
    elif source == 'insert.update-set':
        for mode, arbiter in [('Explicit', '.OnConflict(id)'), ('Any', '.OnAnyUniqueKey()')]:
            mutable = '.ConflictOptions().OnDuplicateKeyUpdate(true)' if receiver.endswith('.InsertConflictOptions') else '.BeginUpdate()'
            yield f'{PROPOSED}{arbiter}{mutable}.{member}({args}).AsInsert()', 'Conflict', outcome, mode
    else:
        start = INSERT + ('.NewRecord()' if receiver.endswith('.InsertSetRows') else '')
        key = '' if outcome == 'Pair' else '.Set(id,Sql.Literal(201))'
        yield f'{start}.{member}({args}){key}.AsInsert()', 'Insert', outcome, 'Portable'


def write(destination):
    catalog = Path(__file__).resolve().parents[4] / 'src/Orm/Language/Catalog/operations'
    groups, manifest = defaultdict(list), []
    for family in ('M01', 'M02'):
        for row in json.loads((catalog / (family + '.json')).read_bytes())['Signatures']:
            if row['OperationId'] not in OPERATIONS:
                continue
            for index, method in enumerate(row['CSharpMethods']):
                for variant, (command, action, outcome, mode) in enumerate(examples(row, method)):
                    group = 'WriteSet' + action + mode
                    member = row['DeclaringType'].rsplit('.', 1)[-1] + row['Id'].rsplit('.', 1)[-1] + str(index) + str(variant)
                    groups[group].append((member, SETUP + 'return ' + command + '.Execute(session);', action, outcome, mode))
                    manifest.append(dict(group=group, method=member, source=row['Id'], symbol=documentation_id(method)))
    write_groups(destination, groups, manifest, 'write-sets.json', 'Compare physically touched columns, omitted cells and explicit SQL NULL.')


if __name__ == '__main__':
    write(Path(sys.argv[1]))
