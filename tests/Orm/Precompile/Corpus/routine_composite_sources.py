"""Original E12/E15 and N04 declarations with fixed routine, sequence and composite identities."""

from collections import defaultdict
import json
from pathlib import Path
import sys

from cte_degrees import write_groups
from scalar_operators import documentation_id

ROOT = Path(__file__).resolve().parents[4]
MEMBER = 'Sql.CompositeAttribute("key", SqlTypes.Int32)'
PAIR = f'Sql.Composite<int>(Sql.Name("pg_temp","orm_pair"), static v => v, {MEMBER})'
PARENT = f'Sql.Composite<int>(Sql.Name("pg_temp","orm_parent"), static v => v, true, {MEMBER})'
HIERARCHY = f'Sql.CompositeHierarchy(({PAIR},{PARENT}),({PARENT},null))'
TABLE = 'var t=Table.Define(Sql.Name("routine_input")); '
PATH = f'Sql.CompositePath({PAIR},t,t.Column("record",{PAIR}.Type))'
CHILD = f'{PATH}.Member({PAIR},{MEMBER})'
SEQUENCE = 'Sql.Sequence<long>(Sql.Name("orm_sequence"))'
SCALAR = ('new SqlFunctionSignature<int>(Sql.Name("korda_fixture_pair"),SqlTypes.Int32,"fixture.pair",'
          'RoutineVolatility.Immutable,SqlTypes.Int32.Descriptor,SqlTypes.Int32.Descriptor)')
COUNT = ('new SqlFunctionSignature<long>(Sql.UnquotedName("count"),SqlTypes.Int64,"fixture.count",'
         'RoutineVolatility.Immutable,SqlTypes.Int32.Descriptor)')


def checked(query, expected, prelude="", scenario="Portable"):
    return f"{{ {prelude}var observed={query}.First(session); return observed == {expected} ? 1 : " \
           'throw new System.IO.InvalidDataException("Unexpected declaration result: " + observed); }', scenario


def literal(expr, expected, prelude=""):
    return checked(f"Sql.Select(Sql.Literal({expr}))", expected, prelude)


def routine(method):
    name = method["MethodName"]
    if name == "GetFunctionArguments":
        query = f"Sql.Function({SCALAR},Sql.Two(),Sql.Literal(7)).GetFunctionArguments()[1].AsField(SqlTypes.Int32)"
        return checked(f"Sql.Select({query})", 7)
    first = method["Parameters"][0]["Type"] == "System.String"
    if name == "Function":
        ident = '"korda_fixture_pair"' if first else 'Sql.Name("korda_fixture_pair")'
        values = "Sql.Two(),Sql.Literal(7)"
        if "IEnumerable" in method["Parameters"][-1]["Type"]:
            values = "(System.Collections.Generic.IEnumerable<IField>)new IField[]{" + values + "}"
        return checked(f"Sql.Select(Sql.Function({ident},{SCALAR},{values}))", 27, scenario="ScalarRoutine")
    ident = '"count"' if first else 'Sql.UnquotedName("count")'
    query = f'Sql.Select(Sql.{name}({ident},{COUNT},t.Column("n",SqlTypes.Int32))).From(t)'
    return checked(query, 2 if name == "AggregateDistinct" else 3, TABLE, name)


def lambda_case(method):
    predicate = "Predicate" in method["DeclaringType"] or method["MethodName"] == "Lambda" and method["GenericArity"] == 1
    val = 'Sql.Variable("bound",SqlTypes.Int32)'
    if method["MethodName"] == "get_Argument":
        body = "x.Gt(Sql.One())" if predicate else "x"
        val = f'Sql.Lambda("bound",SqlTypes.Int32,x => {body}).Argument'
    if predicate:
        return checked(f"Sql.Select(Sql.Two()).Where(Sql.Lambda({val},Sql.True()).Result)", 2)
    return checked(f"Sql.Select(Sql.Lambda({val},Sql.Literal(7)).Result)", 7)


def composite(source, method):
    name = method["MethodName"]
    owner = source["DeclaringType"].split(".")[-1]
    if owner == "Sequence":
        if name == "CurrVal":
            # MariaDB's PREVIOUS VALUE is nullable before a session advances the sequence.
            return checked('Sql.Select(Sql.Sequence(Sql.Name("orm_sequence"),SqlTypes.NullableInt64).CurrVal())',
                           29, scenario=name)
        if name == "NextVal":
            return checked(f"Sql.Select({SEQUENCE}.NextVal())", 29, scenario=name)
        if name == "NextVals":
            query = f"{SEQUENCE}.NextVals(2).ToList(session)"
            return ("{ var values=" + query + "; return System.Linq.Enumerable.SequenceEqual(values,new long[]{29,30}) "
                    '? 1 : throw new System.IO.InvalidDataException(string.Join(",", values)); }', name)
        if name == "get_Cycle":
            return literal(f"{SEQUENCE}.WithOptions(cycle:true).Cycle", "true")
        option = {"get_StartWith": "start", "get_MaxValue": "max", "get_MinValue": "min",
                  "get_IncrementBy": "increment", "get_Cache": "cache"}[name]
        field = SEQUENCE + f".WithOptions({option}:Sql.Literal(17L)).{name.removeprefix('get_')}!"
        return checked(f"Sql.Select({field})", "17L")

    if name in ("get_Table", "Key"):
        prelude = ('var t=Table.Define(Sql.Name("routine_input"),[new TableKeyDefinition(["n"],true,true)]); '
                   'var physical=Table.Define(Sql.Name("routine_record_input")); '
                   'var input=Sql.SelectDynamic(physical.Column("n",SqlTypes.Int32)).From(physical).First(session); '
                   'var row=Sql.TableRow(t,Sql.Select(t.Column("n",SqlTypes.Int32)).Projection); ')
        if name == "get_Table":
            return ('{ '+prelude+'var record=row.Record(input); return Sql.Select(Sql.One()).From(record.Table).ToList(session).Count==3 ? 1 : 0; }', 'Record')
        return ('{ '+prelude+'return Sql.Select(Sql.One()).Where(row.Record(input).Key().ValuesRow.Eq(Sql.Row(new IField[]{Sql.Two()}))).FirstOrDefault(session); }', 'Record')

    if name == "EnumType":
        return literal("(int)Sql.EnumType(new[]{SortDirection.Descending,SortDirection.Ascending},2)!.Value", "(int)SortDirection.Ascending")
    if name == "Construct":
        return checked(f"Sql.Select({PAIR}.Member({PAIR}.Construct(Sql.Literal(11)),{MEMBER}))", 11, scenario="Composite")
    if name == "get_Descriptor":
        return literal(f"{PAIR}.Descriptor.Id.Value", '"pg.composite|7:pg_temp|8:orm_pair"')
    if name == "get_Package":
        return literal(f"{PAIR}.Package is null", "true")
    if name == "get_IsSqlUsable":
        return literal(f"{PAIR}.IsSqlUsable", "true")
    if name == "get_IsSynthetic":
        return literal(f"{PARENT}.IsSynthetic", "true")
    if name == "SubtypesOf":
        return literal(f"{HIERARCHY}.SubtypesOf({PARENT}).Length", 1)
    if name == "ParentOf":
        return literal(f"{HIERARCHY}.ParentOf({PAIR})!.IsSynthetic", "true")
    if name == "IsAssignableFrom":
        return literal(f"{HIERARCHY}.IsAssignableFrom({PARENT},{PAIR})", "true")
    if name == "get_Arguments":
        return literal(f"{PAIR}.Constructor(Sql.Two()).Arguments.Length", 1)
    if name == "get_Declaration" and owner != "UDTField":
        return literal(f"{PARENT}.Constructor(Sql.Two()).Declaration.IsSynthetic", "true")
    if name == "get_Declaration":
        return literal(f"{CHILD}.Declaration.IsSqlUsable", "true", TABLE)
    if name == "get_ParentField":
        return literal(f"{CHILD}.ParentField!.Declaration.IsSqlUsable", "true", TABLE)
    if name == "get_TableField":
        return literal(f"{CHILD}.TableField is null", "false", TABLE)
    if name == "get_Qualifier":
        field = PATH if owner == "UDTPathTableField" else CHILD
        return literal(f"{field}.Qualifier.Path is null", "true" if field == PATH else "false", TABLE)
    if name == "AsQualifier":
        return literal(f"{PATH}.AsQualifier({PAIR}).Table is null", "false", TABLE)
    raise ValueError(source["Id"])


def write(directory, only=None):
    directory.mkdir(parents=True, exist_ok=True)
    records = []
    groups = defaultdict(list)
    for family in ("E12", "E15", "N04"):
        spec = json.loads((ROOT / f"src/Orm/Language/Catalog/operations/{family}.json").read_bytes())
        for source in spec["Signatures"]:
            if source["Disposition"] in ("source-unavailable", "unsupported-mode", "non-language"):
                continue
            if family == "N04" and source["OperationId"].startswith(("value.", "model.n04.decfloat")):
                continue
            if only is not None and source["Id"] not in only:
                continue
            for index, method in enumerate(source["CSharpMethods"]):
                if family == "E12":
                    body, scenario = lambda_case(method)
                elif family == "E15":
                    body, scenario = routine(method)
                else:
                    body, scenario = composite(source, method)
                group = "Declared" + family
                if scenario in ("Record", "Composite"):
                    group += scenario
                elif scenario in ("NextVal", "NextVals", "CurrVal"):
                    group += "Sequence"
                member = "Read" + source["DeclaringType"].split(".")[-1] + source["Id"].rsplit(".",1)[-1] + str(index)
                groups[group].append((member, body, 1, False))
                records.append(dict(group=group, method=member, source=source["Id"], symbol=documentation_id(method),
                                    operation=source["OperationId"], scenario=scenario,
                                    materializedRecordProducers=int(scenario=="Record")))
    if only is None:
        assert len({r["source"] for r in records}) == 51, len(records)
    else:
        assert {r["source"] for r in records} == only
    write_groups(directory, groups, "Observe declared routine, sequence, lambda and composite results through the ordinary API.")
    (directory / "routine-composite-sources.json").write_text(json.dumps(records, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
