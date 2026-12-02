"""Exercise the pinned CREATE/ALTER/DROP DOMAIN and TYPE methods through their real model."""

from object_ddl_names import (
    DOMAIN,
    ENUM,
    EXTRA_TYPE,
    RENAMED,
    SCHEMA,
    inspect,
    name,
    operand,
)

C = f'Sql.CreateDomain("{DOMAIN}")'
A = f"Sql.AlterDomain({name(DOMAIN)},SqlTypes.Int32)"
D = f'Sql.DropDomain("{DOMAIN}")'
T = f'Sql.CreateType("{ENUM}")'
U = f'Sql.AlterType("{ENUM}")'
V = f'Sql.DropType("{ENUM}")'
CK = 'Sql.Constraint(Sql.Name("ddl_d03_ck"),Sql.Check(Sql.Value<int>().Gt(Sql.Literal(0))))'
REF = 'new SqlConstraintReference(Sql.Name("ddl_d03_ck"))'
NEWREF = 'new SqlConstraintReference(Sql.Name("ddl_d03_revised_ck"))'
ENUM_VALUES = 'new Field<string>[] {Sql.Literal("hot"),Sql.Literal("cold")}'
COLUMN = 'Sql.Column(Sql.Name("value"),SqlTypes.Int32)'
QUAL = f'Sql.NamedTable(Sql.Name("{ENUM}")).Column("value",SqlTypes.Int32)'


def val(kind, value=41):
    return f"Sql.Literal({value})" if "Field" in kind else str(value)


def domain_models(owner, n):
    src = {"CreateDomain": C, "DropDomain": D, "AlterDomain": A}[owner]
    successful = lambda body, scenario: (src + body, scenario)
    if n in ("GetDomain", "WithDomain"):
        blank = src.replace(DOMAIN, "ddl_d03_unused")
        stable = src + ".GetDomain()"
        end = {
            "CreateDomain": ".As(SqlTypes.Int32)",
            "AlterDomain": '.RenameTo("' + RENAMED + '")',
            "DropDomain": "",
        }[owner]
        return blank + ".WithDomain(" + stable + ")" + end, {
            "CreateDomain": "CreateDomain",
            "DropDomain": "DropDomain",
            "AlterDomain": "RenameDomain",
        }[owner]
    if owner == "CreateDomain":
        if n == "GetDataType":
            return inspect(C + ".As(SqlTypes.Int32).GetDataType() is not null")
        if n == "GetDefault":
            return inspect(
                C + ".As(SqlTypes.Int32).Default(41).GetDefault() is not null"
            )
        if n == "GetConstraints":
            return inspect(C + ".As(SqlTypes.Int32).GetConstraints().IsEmpty")
        if n == "WithDataType":
            return successful(
                ".WithDataType(SqlTypes.Int32.Descriptor)", "CreateDomain"
            )
        if n == "WithDefault":
            return successful(
                ".As(SqlTypes.Int32).WithDefault(Sql.Literal(41))", "DomainDefault"
            )
        if n == "WithConstraints":
            return successful(
                ".As(SqlTypes.Int32).WithConstraints((System.Collections.Generic.IEnumerable<SqlConstraint>)new SqlConstraint[] {"
                + CK
                + "})",
                "DomainCheck",
            )
        if n == "GetIfNotExists":
            return inspect(C + ".WithIfNotExists(true).GetIfNotExists()")
        if n == "WithIfNotExists":
            return successful(
                ".WithIfNotExists(true).As(SqlTypes.Int32)", "CreateDomainIfAbsent"
            )
    if owner == "DropDomain":
        if n == "GetCascade":
            return inspect(D + ".Cascade().GetCascade() is SqlDependencyMode.Cascade")
        if n == "WithCascade":
            return successful(
                ".WithCascade(SqlDependencyMode.Cascade)", "DropDomainCascade"
            )
        if n == "GetIfExists":
            return inspect(D + ".WithIfExists(true).GetIfExists()")
        if n == "WithIfExists":
            return successful(".WithIfExists(true)", "DropDomain")
    if owner == "AlterDomain":
        if n == "GetCascade":
            return inspect(
                A
                + '.DropConstraint("ddl_d03_ck").Cascade().GetCascade() is SqlDependencyMode.Cascade'
            )
        if n == "WithCascade":
            return successful(
                '.DropConstraint("ddl_d03_ck").WithCascade(SqlDependencyMode.Restrict)',
                "DomainDropCheck",
            )
        if n == "GetIfExists":
            return inspect(A + ".WithIfExists(true).GetIfExists()")
        if n == "WithIfExists":
            return successful(
                '.WithIfExists(true).RenameTo("' + RENAMED + '")', "RenameDomain"
            )
        getters = {
            "GetAddConstraint": ".Add(" + CK + ").GetAddConstraint() is not null",
            "GetDropConstraint": '.DropConstraint("ddl_d03_ck").GetDropConstraint() is not null',
            "GetDropConstraintIfExists": '.DropConstraintIfExists("ddl_d03_ck").GetDropConstraintIfExists()',
            "GetRenameConstraint": '.RenameConstraint("ddl_d03_ck").To("ddl_d03_revised_ck").GetRenameConstraint() is not null',
            "GetRenameConstraintTo": '.RenameConstraint("ddl_d03_ck").To("ddl_d03_revised_ck").GetRenameConstraintTo() is not null',
            "GetRenameConstraintIfExists": '.RenameConstraintIfExists("ddl_d03_ck").GetRenameConstraintIfExists()',
            "GetRenameTo": '.RenameTo("' + RENAMED + '").GetRenameTo() is not null',
            "GetDropDefault": ".DropDefault().GetDropDefault()",
            "GetSetDefault": ".SetDefault(41).GetSetDefault() is not null",
            "GetDropNotNull": ".DropNotNull().GetDropNotNull()",
            "GetSetNotNull": ".SetNotNull().GetSetNotNull()",
        }
        if n in getters:
            return inspect(A + getters[n])
        actions = {
            "WithAddConstraint": (".WithAddConstraint(" + CK + ")", "DomainAddCheck"),
            "WithDropConstraint": (
                ".WithDropConstraint(" + REF + ")",
                "DomainDropCheck",
            ),
            "WithDropConstraintIfExists": (
                '.DropConstraint("ddl_d03_ck").WithDropConstraintIfExists(true)',
                "DomainDropCheck",
            ),
            "WithRenameConstraint": (
                ".WithRenameConstraint(" + REF + ').To("ddl_d03_revised_ck")',
                "DomainRenameCheck",
            ),
            "WithRenameConstraintTo": (
                '.RenameConstraint("ddl_d03_ck").WithRenameConstraintTo('
                + NEWREF
                + ")",
                "DomainRenameCheck",
            ),
            "WithRenameConstraintIfExists": (
                '.RenameConstraint("ddl_d03_ck").To("ddl_d03_revised_ck").WithRenameConstraintIfExists(true)',
                "DomainRenameCheckIfExists",
            ),
            "WithRenameTo": (".WithRenameTo(" + name(RENAMED) + ")", "RenameDomain"),
            "WithDropDefault": (".WithDropDefault(true)", "DropDomainDefault"),
            "WithSetDefault": (".WithSetDefault(Sql.Literal(41))", "SetDomainDefault"),
            "WithDropNotNull": (".WithDropNotNull(true)", "DropDomainNotNull"),
            "WithSetNotNull": (".WithSetNotNull(true)", "SetDomainNotNull"),
        }
        if n in actions:
            return successful(*actions[n])
    raise ValueError((owner, n))


def type_models(owner, n):
    src = {"CreateType": T, "AlterType": U, "DropType": V}[owner]
    if n in ("GetNamedType", "WithType"):
        schema = (
            src.replace(ENUM, "ddl_d03_unused")
            + ".WithType("
            + src
            + ".GetNamedType())"
        )
        return (
            (schema + '.AsEnum("hot","cold")', "CreateEnum")
            if owner == "CreateType"
            else (schema + '.RenameTo("' + RENAMED + '")', "RenameEnum")
        )
    if owner == "CreateType":
        if n == "GetAttributes":
            return (
                T
                + ".WithAttributes((System.Collections.Generic.IEnumerable<SqlColumnDefinition>)"
                + T
                + ".As("
                + COLUMN
                + ").GetAttributes())",
                "CreateComposite",
            )
        if n == "GetValues":
            return (
                T
                + ".WithValues((System.Collections.Generic.IEnumerable<Field<string>>)"
                + T
                + '.AsEnum("hot","cold").GetValues())',
                "CreateEnum",
            )
        if n == "WithAttributes":
            return (
                T
                + ".WithAttributes((System.Collections.Generic.IEnumerable<SqlColumnDefinition>)new SqlColumnDefinition[] {"
                + COLUMN
                + "})",
                "CreateComposite",
            )
        if n == "WithValues":
            return (
                T
                + ".WithValues((System.Collections.Generic.IEnumerable<Field<string>>)"
                + ENUM_VALUES
                + ")",
                "CreateEnum",
            )
        if n == "GetIfNotExists":
            return inspect(T + ".WithIfNotExists(true).GetIfNotExists()")
        if n == "WithIfNotExists":
            return (
                T + '.WithIfNotExists(true).AsEnum("hot","cold")',
                "CreateEnumIfAbsent",
            )
    if owner == "DropType":
        if n in ("GetTypes", "WithTypes"):
            return (
                'Sql.DropType("ddl_d03_unused").WithTypes((System.Collections.Generic.IEnumerable<SqlNamedType>)Sql.DropType("'
                + ENUM
                + '","'
                + EXTRA_TYPE
                + '").GetTypes())',
                "DropTypes",
            )
        if n == "GetIfExists":
            return inspect(V + ".WithIfExists(true).GetIfExists()")
        if n == "WithIfExists":
            return V + ".WithIfExists(true)", "DropType"
        if n == "GetCascade":
            return inspect(V + ".Cascade().GetCascade() is SqlDependencyMode.Cascade")
        if n == "WithCascade":
            return V + ".WithCascade(SqlDependencyMode.Cascade)", "DropTypeCascade"
    if owner == "AlterType":
        if n == "GetIfExists":
            return inspect(U + ".WithIfExists(true).GetIfExists()")
        if n == "WithIfExists":
            return U + '.WithIfExists(true).RenameTo("' + RENAMED + '")', "RenameEnum"
        init = {
            "AddValue": ('Sql.Literal("warm")', "EnumAddValue"),
            "RenameTo": (name(RENAMED), "RenameEnum"),
            "SetSchema": (name(SCHEMA), "EnumSetSchema"),
        }
        if n.startswith("With") and n[4:] in init:
            arg, scenario = init[n[4:]]
            return U + "." + n + "(" + arg + ")", scenario
        if n.startswith("Get") and n[3:] in init:
            arg, _ = init[n[3:]]
            return inspect(U + "." + n[3:] + "(" + arg + ")." + n + "() is not null")
        if n in ("GetRenameValue", "GetRenameValueTo"):
            return inspect(
                U + '.RenameValue("cold").To("cool").' + n + "() is not null"
            )
        if n == "WithRenameValue":
            return (
                U + '.WithRenameValue(Sql.Literal("cold")).To("cool")',
                "EnumRenameValue",
            )
        if n == "WithRenameValueTo":
            return (
                U + '.RenameValue("cold").WithRenameValueTo(Sql.Literal("cool"))',
                "EnumRenameValue",
            )
    raise ValueError((owner, n))


def type_operations(owner, b):
    n = b["MethodName"]
    args = [p["Type"] for p in b["Parameters"][1:]]
    if owner in ("CreateDomain", "DropDomain", "AlterDomain"):
        return [domain_models(owner, n)]
    if owner in ("CreateType", "DropType", "AlterType"):
        return [type_models(owner, n)]
    if owner == "DropTypeStep":
        return [(V + "." + n + "()", "DropType" + n)]
    if owner == "DropDomainCascadeStep":
        return [(D + "." + n + "()", "DropDomain" + n)]
    if owner == "CreateDomainAsStep":
        return [(C + (".As(SqlTypes.Int32)" if args else ".As<int>()"), "CreateDomain")]
    if owner == "CreateDomainDefaultStep":
        return [
            (C + ".As(SqlTypes.Int32).Default(" + val(args[0]) + ")", "DomainDefault")
        ]
    if owner == "CreateDomainConstraintStep":
        lst = "new SqlConstraint[] {" + CK + "}"
        if "IEnumerable" in args[0]:
            lst = "(System.Collections.Generic.IEnumerable<SqlConstraint>)" + lst
        return [(C + ".As(SqlTypes.Int32).Constraints(" + lst + ")", "DomainCheck")]
    if owner == "CreateTypeStep":
        if n == "As":
            cols = "new IField[] {" + QUAL + "}"
            cols = (
                "(System.Collections.Generic.IEnumerable<IField>)" + cols
                if "IEnumerable" in args[0]
                else QUAL
            )
            return [(T + ".As(" + cols + ")", "CreateComposite")]
        if args[0] == "Korda.Orm.Field`1<System.String>[]":
            return [(T + '.AsEnum(labels: Sql.Literal("hot"))', "CreateEnumSingle")]
        values = (
            'new string[] {"hot","cold"}'
            if args[0] == "System.String[]"
            else ENUM_VALUES
        )
        if "IEnumerable" in args[0]:
            values = "(System.Collections.Generic.IEnumerable<Field<string>>)" + values
        return [(T + ".AsEnum(" + values + ")", "CreateEnum")]
    if owner == "AlterDomainDropConstraintCascadeStep":
        return [(A + '.DropConstraint("ddl_d03_ck").' + n + "()", "DomainDropCheck")]
    if owner == "AlterDomainRenameConstraintStep":
        return [
            (
                A
                + '.RenameConstraint("ddl_d03_ck").To('
                + operand(args[0], "ddl_d03_revised_ck")
                + ")",
                "DomainRenameCheck",
            )
        ]
    if owner == "AlterDomainStep":
        if n == "Add":
            return [(A + ".Add(" + CK + ")", "DomainAddCheck")]
        if n in ("DropConstraint", "DropConstraintIfExists"):
            return [
                (
                    A + "." + n + "(" + operand(args[0], "ddl_d03_ck") + ")",
                    "DomainDropCheck",
                )
            ]
        if n in ("RenameConstraint", "RenameConstraintIfExists"):
            return [
                (
                    A
                    + "."
                    + n
                    + "("
                    + operand(args[0], "ddl_d03_ck")
                    + ').To("ddl_d03_revised_ck")',
                    "DomainRenameCheck" + ("IfExists" if "IfExists" in n else ""),
                )
            ]
        if n == "RenameTo":
            return [
                (A + ".RenameTo(" + operand(args[0], RENAMED) + ")", "RenameDomain")
            ]
        if n == "SetDefault":
            return [(A + ".SetDefault(" + val(args[0]) + ")", "SetDomainDefault")]
        return [
            (
                A + "." + n + "()",
                {
                    "DropDefault": "DropDomainDefault",
                    "SetNotNull": "SetDomainNotNull",
                    "DropNotNull": "DropDomainNotNull",
                }[n],
            )
        ]
    if owner == "AlterTypeRenameValueToStep":
        return [
            (
                U + '.RenameValue("cold").To(' + operand(args[0], "cool") + ")",
                "EnumRenameValue",
            )
        ]
    if owner == "AlterTypeStep":
        if n == "AddValue":
            return [(U + ".AddValue(" + operand(args[0], "warm") + ")", "EnumAddValue")]
        if n == "RenameValue":
            return [
                (
                    U + ".RenameValue(" + operand(args[0], "cold") + ').To("cool")',
                    "EnumRenameValue",
                )
            ]
        if n == "RenameTo":
            return [(U + ".RenameTo(" + operand(args[0], RENAMED) + ")", "RenameEnum")]
        if n == "SetSchema":
            return [
                (U + ".SetSchema(" + operand(args[0], SCHEMA) + ")", "EnumSetSchema")
            ]
    raise ValueError((owner, n))
