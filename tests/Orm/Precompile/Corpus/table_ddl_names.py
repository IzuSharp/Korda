"""Typed closed table DDL operands used by the source corpus."""

import json


TABLE = "ddl_source_table"
SECOND = "ddl_source_second"
ALTER = f'Sql.AlterTable("{TABLE}")'
CREATE = f'Sql.CreateTable("{TABLE}")'


def sql_name(value):
    return f'Sql.Name("{value}")'


def field(value):
    return f'Sql.NamedTable({sql_name(TABLE)}).Column("{value}",SqlTypes.Int32)'


def identifier(kind, value):
    if kind == "System.String":
        return json.dumps(value)
    if kind == "Korda.Orm.SqlName":
        return sql_name(value)
    if kind == "Korda.Orm.Table":
        return f"Sql.NamedTable({sql_name(value)})"
    if kind.startswith("Korda.Orm.Field") or kind == "Korda.Orm.IField":
        return field(value)
    if kind == "Korda.Orm.SqlIndex":
        return f"Sql.Index({sql_name(value)})"
    if kind == "Korda.Orm.SqlConstraint":
        return f"Sql.Constraint({sql_name(value)},Sql.Check(Sql.True()))"
    raise ValueError(kind)


def collection(kind, value_type, *items):
    init = "new " + value_type + "[] { " + ",".join(items) + " }"
    return (
        "(System.Collections.Generic.IEnumerable<" + value_type + ">)" + init
        if "IEnumerable" in kind
        else init
    )


def list_or_name(kind, *values):
    if not ("IEnumerable" in kind or kind.endswith("[]")):
        assert len(values) == 1
        return identifier(kind, values[0])
    base = kind[:-2] if kind.endswith("[]") else kind.split("<", 1)[1][:-1]
    name = base.removeprefix("Korda.Orm.")
    if name == "System.String":
        name = "string"
    return collection(kind, name, *(identifier(base, value) for value in values))
