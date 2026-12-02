"""Exercise the INSERT QOM reading and replacement paths against retained and replaced input."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from merge_predicates import write_groups
from scalar_operators import documentation_id


SETUP = ('var t=Table.Define(Sql.Name("write_model_inputs")); var old=Table.Define(Sql.Name("write_model_old")); '
         'var id=t.Column("id",SqlTypes.Int32); var val=t.Column("v",SqlTypes.Int32); ')
COLUMNS = 'new IField[]{id,val}'
ROWS = '.Values(new IField[]{Sql.Literal(201),Sql.Literal(707)})'
INSERT = 'Sql.InsertInto(t,' + COLUMNS + ')' + ROWS
SOURCE = '.SourceOptions()'
TARGET = INSERT + '.OnConflict(id)'
UPDATE = TARGET + '.BeginUpdate().Set(val,Sql.Literal(707)).AsInsert()'
OPTIONS = UPDATE + '.ConflictOptions()'


def metadata(expression, expected):
    return 'return Sql.Select(Sql.Literal(' + expression + ')).Single(session);', 'Read', str(expected), 'Portable'


def flag(expression, expected):
    return 'return Sql.Select(Sql.Literal(' + expression + ')).Single(session) ? 1 : 0;', 'Read', str(int(expected)), 'Portable'


def insert(command, expected='Fresh', mode='Portable'):
    return 'return ' + command + '.Execute(session);', 'Write', expected, mode


def examples(operation, method):
    member = method['MethodName']
    if operation == 'insert.option-flags' or operation.endswith(('with-on-duplicate-key-ignore','with-on-duplicate-key-update')):
        ignore = member == 'OnDuplicateKeyIgnore'
        base = TARGET + '.ConflictOptions()' if ignore else OPTIONS
        yield insert(base + f'.{member}(true).AsInsert()', 'Ignore' if ignore else 'Updated', 'Explicit')
        yield flag(base + f'.{member}(true).{member}(false).GetOnDuplicateKey' + ('Ignore' if ignore else 'Update') + '()', False)
        return
    key = operation.removeprefix('insert.model-insert-')
    if key == 'get-columns':
        yield metadata(INSERT + '.GetColumns().Length',2)
        yield metadata('Sql.InsertInto(t).GetColumns().Length',0)
    elif key == 'with-columns':
        yield insert(INSERT + '.WithColumns(new[]{MutationField.From(val),MutationField.From(id)})')
    elif key == 'get-default-values':
        suffix = '.SourceOptions()' if method['DeclaringType'].endswith('InsertSourceOptions') else ''
        for on, command in [(True,'Sql.InsertInto(t).DefaultValues()'),(False,INSERT)]:
            yield flag(command + suffix + '.GetDefaultValues()',on)
    elif key == 'with-default-values':
        yield insert('Sql.InsertInto(t).SourceOptions().WithDefaultValues(true).AsInsert()', 'Defaults')
        yield flag('Sql.InsertInto(t).DefaultValues().SourceOptions().WithDefaultValues(false).GetDefaultValues()',False)
    elif key == 'get-into':
        yield insert('Sql.InsertInto(Sql.InsertInto(t).GetInto()).DefaultValues()', 'Defaults')
    elif key == 'with-into':
        yield insert('Sql.InsertInto(old).WithInto(t).DefaultValues()', 'Defaults')
    elif key == 'get-on-conflict':
        for arbiter, n in [(TARGET,1),(INSERT+'.OnAnyUniqueKey()',0)]:
            yield metadata(arbiter+'.ConflictOptions().GetOnConflict().Length',n)
    elif key == 'with-on-conflict':
        yield insert(INSERT+'.OnConflict(val).BeginUpdate().Set(val,Sql.Literal(707)).AsInsert().ConflictOptions().WithOnConflict(new[]{MutationField.From(id)}).AsInsert()', 'Updated','Explicit')
    elif key in ('get-on-conflict-where','get-update-where'):
        for present in (False,True):
            c=OPTIONS
            if present:c+= '.WithOnConflictWhere(Sql.True())' if key=='get-on-conflict-where' else '.WithUpdateWhere(Sql.False())'
            yield flag(c+'.'+member+'() is not null',present)
    elif key == 'with-on-conflict-where':
        yield flag(OPTIONS+'.WithOnConflictWhere(Sql.True()).WithOnConflictWhere(null).GetOnConflictWhere() is null',True)
        yield insert(OPTIONS+'.WithOnConflictWhere(Sql.True()).AsInsert()','Updated','Explicit')
    elif key == 'with-update-where':
        yield insert(OPTIONS+'.WithUpdateWhere(Sql.False()).AsInsert()','Ignore','Explicit')
        yield insert(OPTIONS+'.WithUpdateWhere(Sql.False()).WithUpdateWhere(null).AsInsert()','Updated','Explicit')
    elif key in ('get-on-duplicate-key-ignore','get-on-duplicate-key-update'):
        for on in (False,True):
            options = OPTIONS if key.endswith('update') else TARGET+'.DoNothing().ConflictOptions()'
            yield flag((options if on else TARGET+'.ConflictOptions()')+'.'+member+'()',on)
    elif key == 'get-select':
        yield flag(INSERT+'.GetSelect() is null',True)
        yield flag('Sql.InsertInto(t).SetSelect('+COLUMNS+',Sql.Select(Sql.One(),Sql.One())).GetSelect() is not null',True)
    elif key == 'with-select':
        yield insert(INSERT+'.WithSelect(MutationSelect.From(Sql.Select(Sql.Literal(202),Sql.Literal(708))))','Replaced')
    elif key == 'get-update-set':
        for c,n in [(TARGET+'.ConflictOptions()',0),(OPTIONS,1)]:yield metadata(c+'.GetUpdateSet().Length',n)
    elif key == 'with-update-set':
        yield insert(OPTIONS+'.WithUpdateSet(new[]{MutationAssignment.From(Sql.Set(val,Sql.Literal(708)))}).AsInsert()','OtherUpdate','Explicit')
    elif key == 'get-values':
        yield metadata(INSERT+ROWS+'.GetValues().Length',2)
        yield metadata('Sql.InsertInto(t).GetValues().Length',0)
    elif key == 'with-values':
        yield insert(INSERT+'.WithValues(new[]{MutationRow.From(Sql.Literal(202),Sql.Literal(708))})','Replaced')
    elif key == 'get-with':
        yield flag('Sql.InsertInto(t).GetWith() is null',True)
        yield flag('Sql.With("witness","n").As(Sql.Select(Sql.One())).InsertInto(t).GetWith() is not null',True)
    elif key in ('returning-get-insert','returning-with-insert','returning-get-returning','returning-with-returning'):
        core=INSERT+'.ReturningResult(id)'
        if key=='returning-get-insert': yield insert(core+'.GetInsert()')
        elif key=='returning-with-insert':
            replacement=INSERT+'.WithValues(new[]{MutationRow.From(Sql.Literal(202),Sql.Literal(708))})'
            yield 'return '+core+'.WithInsert('+replacement+').Single(session);','Return','Replaced','Returning'
        else:
            yield 'return '+INSERT+'.ReturningResult(val).WithReturning('+core+'.GetReturning()).Single(session);','Return','Fresh','Returning'
    else: raise ValueError(key)


def write(destination):
    p=Path(__file__).resolve().parents[4]/'src/Orm/Language/Catalog/operations/M01.json'
    groups,manifest=defaultdict(list),[]
    for row in json.loads(p.read_bytes())['Signatures']:
        op=row['OperationId'] or ''
        if not (op.startswith('insert.model-insert-') or op=='insert.option-flags'):continue
        for i,method in enumerate(row['CSharpMethods']):
            for j,(body,action,outcome,mode) in enumerate(examples(op,method)):
                group='InsertModel'+action+mode
                name=row['DeclaringType'].rsplit('.',1)[-1]+row['Id'].rsplit('.',1)[-1]+str(i)+str(j)
                groups[group].append((name,SETUP+body,action,outcome,mode))
                manifest.append(dict(group=group,method=name,source=row['Id'],symbol=documentation_id(method)))
    write_groups(destination,groups,manifest,'insert-models.json','Compare original and replaced INSERT inputs, prefix, actions and RETURNING projection.')


if __name__=='__main__':write(Path(sys.argv[1]))
