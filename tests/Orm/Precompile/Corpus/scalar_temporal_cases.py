"""Independent calendar and duration cases for raw, typed and nullable temporal overloads."""
from datetime import date, datetime, time, timedelta
import json

DAY = date(2000, 2, 28)
STAMP = datetime(2000, 2, 28, 23, 58, 41)
CLOCK = STAMP.time()
TYPES = {"DateOnly": ("DateOnly", "Date"), "DateTime": ("DateTime", "Timestamp"),
         "TimeOnly": ("TimeOnly", "Time"), "Int32": ("int", "Int32"), "String": ("string", "Text")}
SHIFTS = {"DateAdd", "DateSub", "LocalDateAdd", "LocalDateSub", "TimestampAdd", "TimestampSub",
          "LocalDateTimeAdd", "LocalDateTimeSub"}
DIFFERENCES = {"DateDiff", "LocalDateDiff", "TimestampDiff", "LocalDateTimeDiff"}
IDENTITY = {"Date": DAY, "LocalDate": DAY, "LocalDateTime": STAMP, "Timestamp": STAMP,
            "Time": CLOCK, "LocalTime": CLOCK}


def typed(metadata):
    field = metadata.startswith("Korda.Orm.Field`1<")
    if field:
        metadata = metadata[len("Korda.Orm.Field`1<"):-1]
    lifted = metadata.startswith("System.Nullable`1<")
    if lifted:
        metadata = metadata[len("System.Nullable`1<"):-1]
    return metadata.removeprefix("System."), field, lifted


def token(value):
    if isinstance(value, datetime):
        return f"new DateTime({value.year}, {value.month}, {value.day}, {value.hour}, {value.minute}, {value.second})"
    if isinstance(value, date):
        return f"new DateOnly({value.year}, {value.month}, {value.day})"
    if isinstance(value, time):
        return f"new TimeOnly({value.hour}, {value.minute}, {value.second})"
    return json.dumps(value, ensure_ascii=True)


def temporal_case(method, operation):
    if method["DeclaringType"] != "Korda.Orm.Sql":
        return None
    name = method["MethodName"].removesuffix("Nullable")
    if name not in SHIFTS | DIFFERENCES | IDENTITY.keys() | {"Second", "Minute", "Hour", "Epoch", "EpochLarge", "Extract", "ExtractLarge"}:
        return None
    parameters = method["Parameters"]
    input_types = [typed(p["Type"])[0] for p in parameters]
    if any(t not in TYPES and t not in ("Korda.Orm.SqlDatePart", "Korda.Orm.SqlType`1<!!0>") for t in input_types):
        return None
    # The signed differences use opposite public argument conventions. Both cross leap day.
    ordered = name in DIFFERENCES
    timed = "DateTime" in input_types
    calendar = STAMP if timed else DAY
    step = timedelta(days=3)
    unit = "Day" if name in SHIFTS | DIFFERENCES else "Minute" if timed or "TimeOnly" in input_types else "Day"
    if name in SHIFTS:
        # The explicit selector and its implicit form both operate in whole days for these cases.
        expected = calendar + (step if name.endswith("Add") else -step)
    elif ordered:
        expected = timedelta(days=-3) if operation.startswith("duration.") else (3 if "Korda.Orm.SqlDatePart" in input_types else -3)
    elif name in IDENTITY:
        expected = IDENTITY[name]
    elif name in ("Extract", "ExtractLarge"):
        expected = CLOCK.minute if unit == "Minute" else DAY.day
    elif name in ("Epoch", "EpochLarge"):
        expected = (DAY - date(1970, 1, 1)).days * 86400
    else:
        expected = {"Second": CLOCK.second, "Minute": CLOCK.minute, "Hour": CLOCK.hour}[name]

    args, missing, temporal_count = [], [], 0
    for index, p in enumerate(parameters):
        typ, field, lifted = typed(p["Type"])
        if typ == "Korda.Orm.SqlDatePart":
            args.append("SqlDatePart." + unit)
            continue
        if typ == "Korda.Orm.SqlType`1<!!0>":
            args.append("SqlTypes.NullableInt32" if method["MethodName"].endswith("Nullable") else "SqlTypes.Int32")
            continue
        if typ == "String":
            if name not in IDENTITY:
                return None
            value = expected.isoformat(sep=" ") if isinstance(expected, datetime) else expected.isoformat()
        elif typ == "Int32":
            value = 3
        else:
            value = {"DateTime": STAMP, "DateOnly": DAY, "TimeOnly": CLOCK}.get(typ)
            if value is None:
                return None
            if ordered and temporal_count:
                value += step
            temporal_count += 1
        carrier, descriptor = TYPES[typ]
        if lifted:
            carrier += "?"
            descriptor = "Nullable" + descriptor
        def operand(raw):
            literal = f"({carrier})({raw})"
            return f"Sql.Literal({literal}, SqlTypes.{descriptor})" if field else literal
        args.append(operand(token(value)))
        if lifted:
            missing.append((index, operand("null")))

    def call(values):
        return "Sql." + method["MethodName"] + "(" + ", ".join(values) + ")"

    null_expression = None
    if missing:
        index, null = missing[0]
        other = args.copy()
        other[index] = null
        null_expression = call(other)
    return call(args), expected, null_expression
