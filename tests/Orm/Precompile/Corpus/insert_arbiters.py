"""Exercise named and partial unique arbiters plus the proposed row used by conflict updates."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from merge_predicates import write_groups
from scalar_operators import documentation_id


def predicate(method, signature):
    tail = method["Parameters"][-1]["Type"]
    condition = "active.Eq(Sql.Literal(true))"
    if tail == "Korda.Orm.Condition":
        return condition, False
    if tail == "Korda.Orm.Condition[]":
        return "new Condition[] {" + condition + "}", False
    if tail.startswith("System.Collections.Generic.IEnumerable"):
        return "(System.Collections.Generic.IEnumerable<Condition>)new Condition[] {" + condition + "}", False
    if tail == "Korda.Orm.Field`1<System.Boolean>":
        return "active", False
    if tail == "Korda.Orm.Field`1<System.Nullable`1<System.Boolean>>":
        return 't.Column("active",SqlTypes.NullableBoolean)', False
    parts = "new SqlTemplatePart[] { SqlTemplatePart.From(Sql.Literal(true)) }"
    if tail == "Korda.Orm.SqlFragment":
        return f'Sql.Fragment(PostgreSqlProfile.Create(),"active = {{0}}",{parts})', True
    if tail == "Korda.Orm.IField[]":
        return 'PostgreSqlProfile.Create(),"active = {0}",Sql.Literal(true),new IField[] {}', True
    if tail == "Korda.Orm.SqlTemplatePart[]":
        if signature.endswith("(String sql)"):
            return 'PostgreSqlProfile.Create(),"active",new SqlTemplatePart[] {}', True
        return f'PostgreSqlProfile.Create(),"active = {{0}}",{parts}', True
    raise ValueError(tail)


def example(row, method):
    op = row["OperationId"]
    name = method["MethodName"]
    partial = op == "insert.target-where"
    model = op.startswith("insert.update-") and op.endswith("-excluded")
    table = '"write_arbiter_partial"' if partial else '"write_arbiter_unique"'
    keys = ',[new TableKeyDefinition(["id"],true,true),new TableKeyDefinition(["slot"],false,true)]' if model else ''
    setup = f'var t=Table.Define(Sql.Name({table}){keys}); ' + (
        'var id=t.Column("id",SqlTypes.Int32); var slot=t.Column("slot",SqlTypes.Int32); '
        'var val=t.Column("v",SqlTypes.Int32); var active=t.Column("active",SqlTypes.Boolean); ')
    base = 'Sql.InsertInto(t,new IField[] {id,slot,val,active}).Values(new IField[] {Sql.Literal(' + (
        '202),Sql.Literal(10)' if partial else '201),Sql.Literal(20)') + ',Sql.Literal(707),Sql.Literal(true)})'
    if method["DeclaringType"] == "Korda.Orm.InsertRowSet`1":
        base = "Sql.InsertInto(t).Columns(id,slot,val,active).Values(Sql.Literal(201),Sql.Literal(20),Sql.Literal(707),Sql.Literal(true))"
    elif method["DeclaringType"] == "Korda.Orm.InsertSetRows":
        base = "Sql.InsertInto(t).Set(id,Sql.Literal(201)).Set(slot,Sql.Literal(20)).Set(val,Sql.Literal(707)).Set(active,Sql.Literal(true))"
    mode, result, foreign = "Columns", "Update", False
    if partial:
        mode = "Partial"
        args, foreign = predicate(method, row["Signature"])
        command = base + f".OnConflict(slot).{name}({args}).BeginUpdate().Set(val,Sql.Excluded(val)).AsInsert()"
    elif op == "insert.conflict-columns":
        args = "new IField[] {id}"
        if method["Parameters"][-1]["Type"].startswith("System.Collections.Generic.IEnumerable"):
            args = "(System.Collections.Generic.IEnumerable<IField>)" + args
        command = base + f".{name}({args}).BeginUpdate().Set(val,Sql.Excluded(val)).AsInsert()"
    elif op == "insert.conflict-constraint":
        mode = "Constraint"
        args = 'Sql.Name("arbiter_unique_pk")'
        if name == "OnConflictUniqueConstraint":
            args = f"new InsertUniqueConstraint(t,{args})"
        command = base + f".{name}({args}).BeginUpdate().Set(val,Sql.Excluded(val)).AsInsert()"
    elif op in {"insert.conflict-nothing","insert.conflict-update"}:
        result = "Ignore" if name == "DoNothing" else "Update"
        command = base + f".OnConflict(id).{name}()" + ("" if result=="Ignore" else ".Set(val,Sql.Excluded(val)).AsInsert()")
    elif op in {"insert.any-ignore","insert.any-update"}:
        mode = "AnyIgnore" if op=="insert.any-ignore" else "AnyUpdate"
        result = "Ignore" if mode=="AnyIgnore" else "Update"
        command = base + f".{name}()" + ("" if result=="Ignore" else ".Set(val,Sql.Excluded(val)).AsInsert()")
    elif model:
        result = "Update" if name == "SetNonKeyToExcluded" else "UpdateSlot"
        command = base + f".OnConflict(id).BeginUpdate().{name}().AsInsert()"
    elif op in ("insert.excluded","insert.model-excluded-get-field","insert.model-excluded-with-field"):
        proposed = "Sql.Excluded(val)"
        if name == "GetExcludedField":
            proposed = "Sql.Excluded(Sql.Excluded(val).GetExcludedField())"
        elif name == "WithExcludedField":
            proposed = "Sql.Excluded(slot).WithExcludedField(val)"
        if row["DeclaringType"] == "org.jooq.util.mysql.MySQLDSL":
            mode = "AnyUpdate"
            command = base + f".OnDuplicateKeyUpdate().Set(val,{proposed}).AsInsert()"
        else:
            command = base + f".OnConflict(id).BeginUpdate().Set(val,{proposed}).AsInsert()"
    else:
        return None
    return setup + "return " + command + ".Execute(session);", mode, result, "Foreign" if foreign else "Portable"


def write(destination):
    path = Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations/M01.json"
    groups, manifest = defaultdict(list), []
    for row in json.loads(path.read_bytes())["Signatures"]:
        for index,method in enumerate(row["CSharpMethods"]):
            sample = example(row, method)
            if sample is None:
                continue
            group = "InsertArbiter" + sample[1]
            member = row["DeclaringType"].rsplit(".",1)[-1] + row["Id"].rsplit(".",1)[-1] + str(index)
            groups[group].append((member,*sample))
            manifest.append(dict(group=group,method=member,source=row["Id"],symbol=documentation_id(method)))
    write_groups(destination, groups, manifest, "insert-arbiters.json", "Compare proposed rows and the unique index actually selected by the mutation.")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
