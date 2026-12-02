"""Bind each A06 declaration to its scalar, binary or quantified pattern receiver."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from cte_degrees import write_groups
from scalar_operators import documentation_id

FAMILIES = ("PostgreSql", "Sqlite", "MySql", "MariaDb")


def raw(text, binary):
    if binary:
        return "new byte[] { " + ", ".join(str(c) for c in text.encode("ascii")) + " }"
    return json.dumps(text)


def field(text, binary=False, nullable=False):
    witness = "<string?>" if nullable else ""
    return f"Sql.Literal{witness}({raw(text, binary)})"


def compare(expression, result, *, sequence=False):
    check = f"got.SequenceEqual({result})" if sequence else f"got == {result}"
    return f"{{ var got = Sql.Select({expression}).Single(session); return {check} ? 1 : 0; }}", "Scalar"


def truth(expression, expected):
    return compare("Sql.Field(" + expression + ")", "true" if expected else "false")


def pattern_value(name):
    if "StartsWith" in name:
        return "ALp" if "IgnoreCase" in name else "Alp"
    if "EndsWith" in name:
        return "bETA" if "IgnoreCase" in name else "Beta"
    if "Contains" in name:
        return "HaBE" if "IgnoreCase" in name else "haBe"
    if "EqualIgnoreCase" in name:
        return "aLPHAbeta"
    if "Regex" in name:
        return "^Al.+ta$"
    return "a%TA" if "IgnoreCase" in name else "A%ta"


def model_cases(row, binding):
    kind = row["DeclaringType"].split(".")[-1]
    quantified = kind.endswith("Quantified")
    operation = kind.removesuffix("Quantified").replace("RegexpLike", "LikeRegex")
    name = binding["MethodName"]
    negative = operation.startswith("Not")
    binary = "Binary" in operation
    pattern = pattern_value(operation)
    carrier = "SqlTypes.Binary" if binary else "SqlTypes.Text"

    def receiver(subject="AlphaBeta", needle=pattern, escape=False):
        argument = field(needle, binary)
        if quantified:
            argument = "Sql.Any(Sql.Select(" + argument + "))"
        result = f"PatternPredicates.{operation}({field(subject,binary)}, {argument})"
        return result + ".Escape('!')" if escape else result

    if name in ("GetPatternValue", "GetPattern"):
        expected = raw("AlphaBeta" if name == "GetPatternValue" else pattern, binary)
        return [compare(f"{receiver()}.{name}().AsField({carrier})", expected, sequence=binary)]
    if name == "GetQuantifiedPattern":
        query = receiver() + f".GetQuantifiedPattern({carrier})"
        return [compare(f"Sql.Literal((int){query}.GetQuantifier())", "(int)Quantifier.Any")]
    if name == "GetPatternEscape":
        return [compare(f"Sql.Literal({receiver(escape=True)}.GetPatternEscape() is '!')", "true"),
                compare(f"Sql.Literal({receiver()}.GetPatternEscape() is null)", "true")]
    if name == "WithPatternEscape":
        return [truth(receiver("a_b", "a!_b") + ".WithPatternEscape('!')", not negative),
                truth(receiver("a_b", "a!_b", escape=True) + ".WithPatternEscape(null)", negative)]
    changed = field("different", binary)
    if name == "WithQuantifiedPattern":
        changed = f"Sql.All(Sql.Select({changed}))"
    return [truth(f"{receiver()}.{name}({changed})", negative)]


def predicate_cases(binding):
    args = binding["Parameters"]
    name = binding["MethodName"]
    binary = "Binary" in name
    negative = name.startswith("Not")
    nullable = name.endswith("Nullable")
    prefix = binding["DeclaringType"].split(".")[-1]
    if name == "Escape" and prefix == "Sql":
        inner = 'Sql.Escape("a_b!%",\'!\')' if args[0]["Type"] == "System.String" else 'Sql.Escape(Sql.Literal("a_b!%"),\'!\')'
        return [compare("Sql.Literal(" + inner + ",SqlTypes.Text)" if args[0]["Type"] == "System.String" else inner, '"a!_b!!!%"')]
    if name == "Escape":
        return [truth('PatternPredicates.Escape(PatternPredicates.Like(Sql.Literal("a_b"),Sql.Literal("a!_b")),\'!\')', True)]
    inp = args[1]["Type"]
    symbol = prefix + "." + name
    subject = field("AlphaBeta", binary, nullable)
    pattern = pattern_value(name)
    if "Param`" in inp:
        declaration = 'Sql.Param("pattern",SqlTypes.NullableText)' if nullable else 'Sql.Param("pattern",SqlTypes.Text)'
        condition = f"{symbol}({subject}, slot, '!')"
        result = []
        for family in FAMILIES:
            profile = family + "Profile.Create(" + ("0" if family in ("MySql", "MariaDb") else "") + ")"
            query = f"SqlRenderer.Render(Sql.Select(Sql.Field({condition})),{profile}).Bind(ParameterValues.Empty.With(slot,{raw(pattern,False)})).Single(session)"
            wanted = "false" if negative else "true"
            result.append((f"{{ var slot={declaration}; return {query} == {wanted} ? 1 : 0; }}",family))
        return result
    def operand(text):
        if "QuantifiedQuery" in inp:
            return f"Sql.Any(Sql.Select({field(text,binary,nullable)}))"
        if inp.startswith("Korda.Orm.Field"):
            return field(text,binary,nullable)
        return raw(text,binary)
    suffix = ", '!'" if len(args) == 3 else ""
    return [truth(f"{symbol}({subject}, {operand(pattern)}{suffix})", not negative),
            truth(f"{symbol}({subject}, {operand('different')}{suffix})", negative)]


def write(directory, only=None):
    directory.mkdir(parents=True, exist_ok=True)
    path = Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations/A06.json"
    groups = defaultdict(list)
    manifest = []
    for row in json.loads(path.read_bytes())["Signatures"]:
        if row["Disposition"] in ("non-language", "unsupported-mode", "source-unavailable"):
            continue
        for ordinal, binding in enumerate(row["CSharpMethods"]):
            if only is not None and row["Id"] not in only:
                continue
            cases = model_cases(row,binding) if binding["DeclaringType"].endswith(".PatternModel") else predicate_cases(binding)
            for index, (query, scenario) in enumerate(cases):
                group = f"PatternSource{len(manifest) // 20:02}"
                owner = row["DeclaringType"].split(".")[-1]
                name = "Verify" + owner + row["Id"].rsplit(".",1)[-1] + f"m{ordinal}c{index}"
                groups[group].append((name,query,1,False))
                manifest.append(dict(group=group,method=name,source=row["Id"],symbol=documentation_id(binding),scenario=scenario))
    write_groups(directory, groups, "Compare pattern receiver and operand semantics on the installed provider.")
    for group in groups:
        source = directory/(group+".cs")
        source.write_text("using System.Linq;\n" + source.read_text())
    (directory/"pattern-sources.json").write_text(json.dumps(manifest, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
