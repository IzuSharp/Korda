"""Exercise the four DSL.unique declarations against a composite uniqueness constraint."""
from pathlib import Path
import json
import sys

from foreign_key_degrees import column_list
from scalar_operators import documentation_id


def write(destination):
    destination.mkdir(parents=True, exist_ok=True)
    root = Path(__file__).resolve().parents[4]
    catalog = json.loads((root / "src/Orm/Language/Catalog/operations/A05.json").read_bytes())
    declarations = []
    methods = []
    for row in catalog["Signatures"]:
        if row["OperationId"] != "model.a05.sql.unique.constraint":
            continue
        method, = row["CSharpMethods"]
        kind = method["Parameters"][0]["Type"]
        shape, container = {
            "Korda.Orm.SqlName[]": ("Name", ""),
            "System.String[]": ("String", ""),
            "Korda.Orm.IField[]": ("Field", "array"),
            "System.Collections.Generic.IEnumerable`1<Korda.Orm.IField>": ("Field", "collection"),
        }[kind]
        name = "Create" + row["Id"].split(".")[-1]
        fields = column_list(shape, "table", ("left_key", "right_key"), container)
        body = [f"    internal static int {name}(OrmSession session)", "    {"]
        if shape == "Field":
            body.append('        var table = Table.Define(Sql.Name("a05_unique"));')
        body += ['        return Sql.CreateTable("a05_unique").Column(Sql.Name("left_key"), SqlTypes.Int32)',
                 f'            .Column(Sql.Name("right_key"), SqlTypes.Int32).Constraint(Sql.Unique({fields})).ToCommand().Execute(session);',
                 "    }"]
        methods.extend(body)
        declarations.append(dict(group="UniqueConstraints", method=name, source=row["Id"], symbol=documentation_id(method)))
    assert len(declarations) == 4
    lines = ["using Korda.Orm;", "using Korda.Orm.Execution;", "using System.Data.Common;"]
    for prefix in ("", "Original"):
        if prefix:
            lines.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Compare ordinary UNIQUE constraint enforcement.")]')
        lines += [f"internal static class {prefix}UniqueConstraints", "{", *methods, "}"]
    lines += ["internal static class UniqueConstraintControls", "{",
              "    internal static void Verify(DbConnection connection, OrmSession session)", "    {",
              "        using var command = connection.CreateCommand();",
              "        void Execute(string sql) { command.CommandText = sql; command.ExecuteNonQuery(); }",
              "        void Check(Func<OrmSession, int> create)", "        {",
              '            Execute("DROP TABLE IF EXISTS a05_unique");',
              "            create(session);",
              '            Execute("INSERT INTO a05_unique VALUES (1, 2), (1, 3), (2, 2)");',
              '            try { Execute("INSERT INTO a05_unique VALUES (1, 2)"); }',
              "            catch (DbException)", "            {",
              '                command.CommandText = "SELECT count(*) FROM a05_unique";',
              "                if (Convert.ToInt32(command.ExecuteScalar()) == 3) return;",
              "            }", '            throw new InvalidOperationException("Composite UNIQUE rejected the wrong tuple or allowed duplicates.");',
              "        }"]
    for row in declarations:
        for prefix in ("", "Original"):
            lines.append(f"        Check({prefix}UniqueConstraints.{row['method']});")
    (destination / "UniqueConstraints.cs").write_text("\n".join(["using System;", *lines, "    }", "}", ""]))
    (destination / "unique-constraints.json").write_text(json.dumps(declarations, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
