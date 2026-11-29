"""Offline evaluation of the JSON Schema keywords used by conformance.schema.json."""

import json
import re


def read(path):
    def unique(pairs):
        value = {}
        for key, item in pairs:
            if key in value:
                raise ValueError(f"Duplicate property in {path.name}")
            value[key] = item
        return value
    return json.loads(path.read_text(encoding="utf-8"), object_pairs_hook=unique,
                      parse_constant=lambda _: disallow("non-JSON number"))


def disallow(reason):
    raise ValueError(reason)


def validate(schema, value, root, location="$"):
    def reject():
        raise ValueError(f"Schema mismatch at {location}")

    types = {"object": dict, "array": list, "integer": int, "number": (int, float),
             "string": str, "boolean": bool, "null": type(None)}
    for name, spec in schema.items():
        if name in {"$schema", "$defs", "title", "description"}:
            continue
        if name == "$ref":
            if not spec.startswith("#/$defs/"):
                disallow("Only local schema definitions are supported")
            validate(root["$defs"][spec.removeprefix("#/$defs/")], value, root, location)
        elif name == "type":
            if not isinstance(value, types[spec]) or (spec in ("integer", "number") and isinstance(value, bool)):
                reject()
        elif name == "const":
            if type(value) is not type(spec) or value != spec:
                reject()
        elif name == "enum":
            if not any(type(value) is type(x) and value == x for x in spec):
                reject()
        elif name == "oneOf":
            matches = 0
            for option in spec:
                try:
                    validate(option, value, root, location)
                except ValueError:
                    continue
                matches += 1
            if matches != 1:
                reject()
        elif name == "properties":
            if isinstance(value, dict):
                for key in value.keys() & spec.keys():
                    validate(spec[key], value[key], root, f"{location}.{key}")
        elif name == "required":
            if isinstance(value, dict) and not set(spec).issubset(value):
                reject()
        elif name == "additionalProperties":
            if spec is not False:
                disallow("Unsupported additionalProperties form")
            if isinstance(value, dict) and value.keys() - schema["properties"].keys():
                reject()
        elif name == "items":
            if isinstance(value, list):
                for i, item in enumerate(value):
                    validate(spec, item, root, f"{location}[{i}]")
        elif name == "uniqueItems":
            if spec and isinstance(value, list) and len(set(map(json.dumps, value))) != len(value):
                reject()
        elif name in ("minItems", "minLength"):
            if isinstance(value, (list, str)) and len(value) < spec:
                reject()
        elif name == "minimum":
            if isinstance(value, (int, float)) and value < spec:
                reject()
        elif name == "pattern":
            if isinstance(value, str) and not re.search(spec, value):
                reject()
        else:
            raise RuntimeError(f"Unsupported schema keyword {name}")
