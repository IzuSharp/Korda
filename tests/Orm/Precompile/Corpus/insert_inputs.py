"""Execute the unnumbered INSERT overloads with ordered, variable-degree input."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id


OPERATIONS = {'insert.target', 'insert.target-columns', 'insert.columns', 'insert.select', 'insert.defaults', 'insert.values', 'insert.rows', 'insert.records'}
SETUP = 'var t=Table.Define(Sql.Name("write_input_rows")); var id=t.Column("id",SqlTypes.Int32); var val=t.Column("v",SqlTypes.Int32); '
COLUMNS = 'new IField[]{id,val}'
FIELDS = 'new IField[]{Sql.Literal(201),Sql.Literal(707)}'
TYPED = 'Sql.InsertInto(t).Columns(' + COLUMNS + ')'
QUERY = 'Sql.Select(Sql.Literal(201),Sql.Literal(707))'


def arguments(parameter, name):
    if parameter == 'Korda.Orm.IField[]':
        return FIELDS, 1
    if parameter == 'System.Object[]':
        return 'new object?[]{201,707}', 1
    if 'ICollection' in parameter:
        return '(System.Collections.Generic.ICollection<int>)new int[]{201,707}', 1
    if parameter == 'Korda.Orm.RowExpressionN':
        return 'Sql.Row(' + FIELDS + ')', 1
    if parameter == 'Korda.Orm.DynamicRecord':
        return 'read(session,201)', 1
    record = 'DynamicRecord' in parameter
    element = 'DynamicRecord' if record else 'RowExpressionN'
    pair = 'read(session,201),read(session,202)' if record else 'Sql.Row(' + FIELDS + '),Sql.Row(new IField[]{Sql.Literal(202),Sql.Literal(708)})'
    if name not in {'ValuesOfRows', 'ValuesOfRecords'}:
        raise ValueError(parameter)
    sequence = f'new {element}[]{{{pair}}}'
    return (f'(System.Collections.Generic.IEnumerable<{element}>)' if 'IEnumerable' in parameter else '') + sequence, 2


def example(operation, method):
    parameters = method['Parameters']
    last = parameters[-1]['Type']
    columns = ('(System.Collections.Generic.IEnumerable<IField>)' if 'IEnumerable' in last else '') + COLUMNS
    if operation == 'insert.target':
        return 'Sql.InsertInto(t).Set(id,Sql.Literal(201)).Set(val,Sql.Literal(707)).AsInsert()', 1
    if operation == 'insert.target-columns':
        return f'Sql.InsertInto(t,{columns}).Values({FIELDS})', 1
    if operation == 'insert.columns':
        return f'Sql.InsertInto(t).Columns({columns}).Values({FIELDS})', 1
    if operation == 'insert.defaults':
        return 'Sql.InsertInto(t).DefaultValues()', 0
    if operation == 'insert.select':
        if method['MethodName'] == 'SetSelect':
            columns = ('(System.Collections.Generic.IEnumerable<IField>)' if 'IEnumerable' in parameters[1]['Type'] else '') + COLUMNS
            return f'Sql.InsertInto(t).SetSelect({columns},{QUERY})', 1
        return f'{TYPED}.Select({QUERY})', 1
    values, count = arguments(last, method['MethodName'])
    target = 'Sql.InsertInto(t,' + COLUMNS + ')' if method['DeclaringType'].endswith('.DmlOperations') else TYPED
    name = method['MethodName'] + ('<int>' if 'ICollection' in last else '')
    return f'{target}.{name}({values})', count


def write(destination):
    p = Path(__file__).resolve().parents[4] / 'src/Orm/Language/Catalog/operations/M01.json'
    groups, manifest = defaultdict(list), []
    for row in json.loads(p.read_bytes())['Signatures']:
        operation = row['OperationId']
        if operation not in OPERATIONS or row['DeclaringType'].rsplit('.', 1)[-1].removeprefix('InsertValuesStep').isdigit():
            continue
        for i, method in enumerate(row['CSharpMethods']):
            if operation in ('insert.target-columns', 'insert.columns') and method['GenericArity']:
                continue
            command, count = example(operation, method)
            name = row['DeclaringType'].rsplit('.', 1)[-1] + row['Id'].rsplit('.', 1)[-1] + str(i)
            group = 'InsertInput' + ''.join(s.capitalize() for s in operation.split('.')[1].split('-'))
            groups[group].append((name, SETUP + 'return ' + command + '.Execute(session);', count))
            manifest.append(dict(group=group, method=name, source=row['Id'], symbol=documentation_id(method)))
    destination.mkdir(parents=True, exist_ok=True)
    for group, rows in groups.items():
        accessor = 'System.Func<OrmSession,int,DynamicRecord>'
        methods = '\n'.join(f'    internal static int {name}(OrmSession session,{accessor} read) {{ {body} }}' for name, body, _ in rows)
        body = '\n{\n' + methods + '\n}\n'
        controls = '\n'.join(f'        check("{name}","Insert","{count}","Portable", s=>{group}.{name}(s,read),s=>Ordinary{group}.{name}(s,read));' for name, _, count in rows)
        (destination / (group + '.cs')).write_text('using Korda.Orm;\nusing Korda.Orm.Execution;\ninternal static class ' + group + body +
            '[SqlPrecompile(SqlPrecompilePolicy.Off,Reason="Compare physical source order, default columns and affected rows.")]\ninternal static class Ordinary' + group + body +
            f'internal static class {group}Controls\n{{\n    internal static void Run(System.Action<string,string,string,string,System.Func<OrmSession,int>,System.Func<OrmSession,int>> check,{accessor} read)\n    {{\n' + controls + '\n    }\n}\n')
    (destination / 'insert-inputs.json').write_text(json.dumps(manifest,indent=2)+'\n')


if __name__ == '__main__':
    write(Path(sys.argv[1]))
