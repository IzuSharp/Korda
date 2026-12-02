"""Pin each jOOQ operator position to its closed degree and inspect the reconstructed operand."""

from collections import defaultdict
import json
from pathlib import Path
import sys

from cte_degrees import write_groups
from routine_composite_sources import checked
from scalar_operators import documentation_id

ROOT = Path(__file__).resolve().parents[4]
DOCUMENT = 'Sql.JsonObject(Sql.Literal(19).As("x"))'
OTHER_DOCUMENT = 'Sql.JsonObject(Sql.Literal(37).As("x"),Sql.Literal(43).As("y"))'
JSON_TYPE = 'Sql.GetDataType<JsonText?>()'
PATH_TYPES = f'{JSON_TYPE},Sql.GetDataType<JsonText>(),SqlTypes.Text'
RECOVER = {
    0: 'GetScalarOperator()',
    1: 'GetScalarOperator(SqlTypes.Text)',
    2: 'GetScalarOperator(SqlTypes.Float64,SqlTypes.Float64)',
    3: 'GetScalarOperator(SqlTypes.Text,SqlTypes.Text,SqlTypes.Int32)',
    4: 'GetScalarOperator(SqlTypes.Float64,SqlTypes.Float64,SqlTypes.Float64,SqlTypes.Int32)',
    5: 'GetSampleOperator(SqlTypes.Int64,SqlTypes.Int32)',
    6: f'GetJsonQueryOperator({PATH_TYPES})',
    8: f'GetJsonValueOperator({PATH_TYPES})',
}
PROTOTYPE = {
    0: 'Sql.Pi()',
    1: 'Sql.Lower(Sql.Literal("A"))',
    2: 'Sql.Power(Sql.Literal(2D),Sql.Literal(3D))',
    3: 'Sql.SplitPart(Sql.Literal("a,b"),Sql.Literal(","),Sql.Two())',
    4: 'Sql.WidthBucket(Sql.Literal(3D),Sql.Literal(1D),Sql.Literal(9D),Sql.Two())',
    5: 'Table.Define(Sql.Name("operator_sample_a")).TableSample(Sql.Literal(31L)).Repeatable(Sql.Two())',
    6: f'Sql.JsonQuery({DOCUMENT},Sql.Literal("$.x"))',
    8: f'Sql.JsonValue({DOCUMENT},Sql.Literal("$.x")).Returning(SqlTypes.Int32).DefaultOnEmpty(Sql.Literal(7)).DefaultOnError(Sql.Literal(9))',
}

# The select expression observes the actual position even when a different argument has the same CLR type.
# The two physical sample tables contain one and two rows respectively.
VALUE = '{}'
DOCUMENT_VALUE = 'Sql.Literal({}.GetJsonObjectEntries().Length)'
NULL_VALUE = 'Sql.Literal({} is null)'
ENUM_VALUE = 'Sql.Literal((int){})'
TYPE_VALUE = 'Sql.Literal({}!.Descriptor.Id.Value)'
SLOTS = {
    1: [(VALUE, '"A"', 'Sql.Literal("New")', '"New"')],
    2: [(VALUE, 2, 'Sql.Literal(7D)', 7), (VALUE, 3, 'Sql.Literal(11D)', 11)],
    3: [(VALUE, '"a,b"', 'Sql.Literal("q:r")', '"q:r"'), (VALUE, '","', 'Sql.Literal(":")', '":"'),
        (VALUE, 2, 'Sql.One()', 1)],
    4: [(VALUE, 3, 'Sql.Literal(8D)', 8), (VALUE, 1, 'Sql.Literal(0D)', 0),
        (VALUE, 9, 'Sql.Literal(12D)', 12), (VALUE, 2, 'Sql.Literal(4)', 4)],
    5: [('table', 1, 'Table.Define(Sql.Name("operator_sample_b"))', 2),
        (VALUE, 31, 'Sql.Literal(37L)', 37), (NULL_VALUE, 'true', 'SampleMethod.System', 'false'),
        (NULL_VALUE, 'true', 'SampleSizeType.Rows', 'false'), ('{}!', 2, 'Sql.Literal(23)', 23)],
    6: [(TYPE_VALUE, '"json"', JSON_TYPE, '"json"'), (DOCUMENT_VALUE, 1, OTHER_DOCUMENT, 2),
        (VALUE, '"$.x"', 'Sql.Literal("$.other")', '"$.other"'), (ENUM_VALUE, 0, 'JsonPathOutcome.EmptyArray', 3),
        (ENUM_VALUE, 0, 'JsonPathOutcome.Error', 2), (NULL_VALUE, 'true', JSON_TYPE, 'false')],
    8: [(TYPE_VALUE, '"json"', JSON_TYPE, '"json"'), (DOCUMENT_VALUE, 1, OTHER_DOCUMENT, 2),
        (VALUE, '"$.x"', 'Sql.Literal("$.other")', '"$.other"'), (ENUM_VALUE, 5, 'JsonPathOutcome.Null', 1),
        (ENUM_VALUE, 5, 'JsonPathOutcome.Error', 2), ('{}!', 7, 'Sql.Literal(13)', 13),
        ('{}!', 9, 'Sql.Literal(17)', 17), (TYPE_VALUE, '"int32"', 'SqlTypes.Int32', '"int32"')],
}


def observe(view, degree, index, replacement=False):
    project, initial, _, changed = SLOTS[degree][index - 1]
    argument = f'{view}.GetArg{index}()'
    if project == 'table':
        count = changed if replacement else initial
        return (f'{{ var values=Sql.Select(Sql.One()).From({argument}).ToList(session); '
                f'return values.Count == {count} ? 1 : throw new System.IO.InvalidDataException("Wrong sample table."); }}')
    return checked(f'Sql.Select({project.format(argument)})', changed if replacement else initial)[0]


# A positional value getter and an immutable argument-list index are separate observable APIs.
# Choose an asymmetric scalar slot at each degree in addition to checking the complete list length.
INDEXED = {1: (0, 'string', '"A"'), 2: (1, 'double', 3), 3: (1, 'string', '","'),
           4: (2, 'double', 9), 5: (1, 'long', 31), 6: (2, 'string', '"$.x"'),
           8: (6, 'int', 9)}


def indexed_argument(owner):
    degree = int(owner.removeprefix('UOperator') or '3')
    if not degree:
        return None
    index, carrier, expected = INDEXED[degree]
    view = PROTOTYPE[degree]+'.'+RECOVER[degree]
    field = f'((Field<{carrier}>){view}.GetArguments()[{index}]!)'
    return checked(f'Sql.Select({field})', expected)[0]


def operator(source, method):
    owner = source['DeclaringType'].rsplit('.', 1)[-1]
    name = method['MethodName']
    if owner in ('UConvertibleOperator', 'UCommutativeOperator'):
        if method['Parameters'][0]['Type'] == 'Korda.Orm.Condition':
            condition = ('Sql.Row(Sql.Literal(11)).Lt(Sql.Row(Sql.Literal(22)))' if owner == 'UConvertibleOperator'
                         else 'Sql.Literal(11).Eq(Sql.Literal(22))')
            return checked(f'Sql.Select(Sql.Field({condition}.{name}()))', 'true' if owner == 'UConvertibleOperator' else 'false')[0]
        return checked(f'Sql.Select(Sql.BitAnd(Sql.Literal(11),Sql.Literal(22)).{name}())', 2)[0]
    degree = int(owner.removeprefix('UOperator') or '3')
    view = PROTOTYPE[degree] + '.' + RECOVER[degree]
    if name == 'GetArguments':
        return checked(f'Sql.Select(Sql.Literal({view}.GetArguments().Length))', degree)[0]
    if name == 'GetConstructor':
        if degree == 0:
            return ('{ var value=Sql.Select(' + view + '.GetConstructor()(default)).First(session); '
                    'return System.Math.Abs(value-System.Math.PI)<1e-12 ? 1 : 0; }')
        items = [s[2] for s in SLOTS[degree]]
        args = ('System.ValueTuple.Create(' + items[0] + ')') if degree == 1 else '(' + ','.join(items) + ')'
        rebuilt = f'{view}.GetConstructor()({args}).{RECOVER[degree]}'
        return observe(rebuilt, degree, 2 if degree in (6, 8) else degree, True)
    index = int(name[-1])
    if name.startswith('With'):
        view += f'.{name}({SLOTS[degree][index-1][2]}).{RECOVER[degree]}'
        return observe(view, degree, index, True)
    if name.startswith('GetArg'):
        return observe(view, degree, index)
    raise ValueError(source['Id'])


def write(directory, only=None):
    directory.mkdir(parents=True, exist_ok=True)
    doc = json.loads((ROOT / 'src/Orm/Language/Catalog/operations/A00.json').read_bytes())
    groups = defaultdict(list)
    rows = []
    for source in doc['Signatures']:
        owner = source['DeclaringType'].rsplit('.', 1)[-1]
        if not owner.startswith(('UOperator', 'UCommutativeOperator', 'UConvertibleOperator')) or owner == 'UOperator7':
            continue
        if only is not None and source['Id'] not in only:
            continue
        for i, method in enumerate(source['CSharpMethods']):
            body = operator(source, method)
            group = 'Closed' + owner
            member = 'Read' + owner + source['Id'].rsplit('.', 1)[-1] + str(i)
            groups[group].append((member, body, 1, False))
            rows.append(dict(group=group, method=member, source=source['Id'], symbol=documentation_id(method),
                             operation=source['OperationId'], reversedOperands=owner in ('UConvertibleOperator','UCommutativeOperator')))
            if method['MethodName']=='GetArguments' and (indexed := indexed_argument(owner)) is not None:
                indexed_name = 'Index'+member
                groups[group].append((indexed_name, indexed, 1, False))
                rows.append(dict(group=group, method=indexed_name, source=source['Id'], symbol=documentation_id(method),
                                 operation=source['OperationId']))
    actual = {r['source'] for r in rows}
    if only is None:
        assert len(actual) == 78 and len(rows) == 88
    else:
        assert actual == only
    write_groups(directory, groups, 'Check the ordinary SQL operator positions and constructors.')
    (directory / 'operator-model-sources.json').write_text(json.dumps(rows, indent=2)+'\n')


if __name__ == '__main__':
    write(Path(sys.argv[1]))
