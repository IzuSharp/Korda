"""Closed SQL identifiers and predicted-success inspection target for object DDL."""

import json

SCHEMA = "ddl_d02_namespace"
DATABASE = "ddl_d02_database"
DOMAIN = "ddl_d03_domain"
ENUM = "ddl_d03_enum"
EXTRA_TYPE = "ddl_d03_other"
RENAMED = "ddl_d03_renamed"


def name(value):
    return f'Sql.Name("{value}")'


def operand(kind, value):
    if kind == "System.String":
        return json.dumps(value)
    if kind == "Korda.Orm.SqlName":
        return name(value)
    if kind == "Korda.Orm.SqlConstraint":
        return f"Sql.Constraint({name(value)},Sql.Check(Sql.Value<int>().Gt(Sql.Literal(0))))"
    if kind == "Korda.Orm.Field`1<System.String>":
        return f'Sql.Literal("{value}")'
    raise ValueError((kind, value))


def inspect(condition):
    return (
        'Sql.CreateTable("ddl_d02_inspection").WithIfNotExists('
        + condition
        + ').Column("id",SqlTypes.Int32)',
        "Inspect",
    )
