"""Exercise implicit targets with and without an ordered parent key declaration."""

from collections import defaultdict
from pathlib import Path
import json
import re
import sys

from cte_degrees import write_groups
from scalar_operators import documentation_id


def write(directory, only=None):
    root = Path(__file__).resolve().parents[4]
    doc = json.loads(
        (root / "src/Orm/Language/Catalog/operations/D07.json").read_bytes()
    )
    rows = []
    groups = defaultdict(list)
    for r in doc["Signatures"]:
        owner = r["DeclaringType"].split(".")[-1]
        match = re.fullmatch("ConstraintForeignKeyReferencesStep(N|[0-9]+)", owner)
        if (
            match is None
            or len(r["Signature"].split(" references(")[-1].rstrip(")").split(",")) != 1
            or only is not None
            and r["Id"] not in only
        ):
            continue
        variable = match[1] == "N"
        width = 3 if variable else int(match[1])
        nums = range(1, width + 1)
        ints = ",".join("int" for _ in nums)
        children = ",".join(f'child.Column("c{i}",SqlTypes.Int32)' for i in nums)
        named = ",".join(f'"c{i}"' for i in nums)
        fk = (
            f"Sql.ForeignKey((System.Collections.Generic.IEnumerable<IField>)new IField[]{{{children}}})"
            if variable
            else f"Sql.ForeignKey<{ints}>({children})"
        )
        columns = ",".join(f'Sql.Column(Sql.Name("c{i}"),SqlTypes.Int32)' for i in nums)
        for n, b in enumerate(r["CSharpMethods"]):
            types = [p["Type"] for p in b["Parameters"]]
            table = types[1].endswith(".Table")
            operand = (
                "parent"
                if table
                else (
                    'Sql.Name("ddl_d07_implicit_parent")'
                    if types[1].endswith(".SqlName")
                    else '"ddl_d07_implicit_parent"'
                )
            )
            if variable and len(types) == 3:
                clr = (
                    "IField"
                    if table
                    else "SqlName"
                    if types[1].endswith(".SqlName")
                    else "string"
                )
                operand += f",columns:new {clr}[]{{}}"
            for variant in ("Bare", "Declared", "Self") if table else ("Bare", "Self"):
                pre = 'var child=Table.Define(Sql.Name("ddl_d07_implicit_child")); '
                if table:
                    keys = ",".join(f'"p{i}"' for i in reversed(nums))
                    arg = (
                        ", [new TableKeyDefinition([" + keys + "], true, true)]"
                        if variant == "Declared"
                        else ""
                    )
                    pre += f'var parent=Table.Define(Sql.Name("ddl_d07_implicit_parent"){arg}); '
                target = operand
                definition = f'Sql.CreateTable("ddl_d07_implicit_child").Columns(new[]{{{columns}}})'
                if variant == "Self":
                    # The child columns have their own competing UNIQUE key. Only the separately
                    # declared reversed primary key is the target of an implicit self-reference.
                    pre = pre.replace("ddl_d07_implicit_parent", "ddl_d07_implicit_child")
                    target = target.replace("ddl_d07_implicit_parent", "ddl_d07_implicit_child")
                    parent_columns = ",".join(f'Sql.Column(Sql.Name("p{i}"),SqlTypes.Int32)' for i in nums)
                    primary_columns = ",".join(f'"p{i}"' for i in reversed(nums))
                    definition = (f'Sql.CreateTable("ddl_d07_implicit_child").Columns(new[]{{{columns},{parent_columns}}})'
                                  f'.PrimaryKey(new string[]{{{primary_columns}}}).Unique(new string[]{{{named}}})')
                statement = f'{definition}.Constraint({fk}.References({target})).ToCommand().Execute(session);'
                method = "Verify" + owner + r["Id"].rsplit(".", 1)[-1] + f"m{n}" + variant
                prefix = "ImplicitKeys"
                group = f"{prefix}{len(rows) // 12:02}"
                groups[group].append(
                    (method, "{ " + pre + statement + " return 1; }", 1, False)
                )
                rows.append(
                    dict(
                        source=r["Id"],
                        symbol=documentation_id(b),
                        operation=r["OperationId"],
                        method=method,
                        group=group,
                        scenario=variant + str(width),
                        noSupportedProfile=False,
                    )
                )
    directory.mkdir(exist_ok=True, parents=True)
    write_groups(
        directory,
        groups,
        "Verify the database referential pairing, including reordered primary columns.",
    )
    (directory / "implicit-key-sources.json").write_text(
        json.dumps(rows, indent=2) + "\n"
    )


if __name__ == "__main__":
    write(Path(sys.argv[1]))
