"""Independent values for text and binary field, value and nullable overloads."""
import json

# Each entry gives operands in declaration order and the result read by a consumer.
TEXT = {
    ("Ascii", 1): (["Q"], 81),
    ("BitLength", 1): (["abc"], 24),
    ("CharLength", 1): (["abc"], 3),
    ("Length", 1): (["abc"], 3),
    ("Concat", 2): (["ab", "XY"], "abXY"),
    ("Digits", 1): ([37], "0000000037"),
    ("Left", 2): (["abcd", 2], "ab"),
    ("Lower", 1): (["AbC"], "abc"),
    ("Lpad", 2): (["ab", 5], "   ab"),
    ("Lpad", 3): (["ab", 5, "xy"], "xyxab"),
    ("Ltrim", 1): (["  ab  "], "ab  "),
    ("Ltrim", 2): (["xxabxx", "x"], "abxx"),
    ("Mid", 2): (["abcde", 2], "bcde"),
    ("Mid", 3): (["abcde", 2, 2], "bc"),
    ("OctetLength", 1): (["abc"], 3),
    ("Overlay", 3): (["abcdef", "XY", 2], "aXYdef"),
    ("Overlay", 4): (["abcdef", "XY", 3, 1], "abXYdef"),
    ("Position", 2): (["ababa", "ba"], 2),
    ("Position", 3): (["ababa", "ba", 3], 4),
    ("Repeat", 2): (["ab", 3], "ababab"),
    ("Replace", 2): (["abcabc", "bc"], "aa"),
    ("Replace", 3): (["abcabc", "bc", "X"], "aXaX"),
    ("Reverse", 1): (["ab12"], "21ba"),
    ("Right", 2): (["abcd", 2], "cd"),
    ("Rpad", 2): (["ab", 5], "ab   "),
    ("Rpad", 3): (["ab", 5, "xy"], "abxyx"),
    ("Rtrim", 1): (["  ab  "], "  ab"),
    ("Rtrim", 2): (["xxabxx", "x"], "xxab"),
    ("Space", 1): ([3], "   "),
    ("SplitPart", 3): (["red::blue::green", "::", 2], "blue"),
    ("Substring", 2): (["abcde", 2], "bcde"),
    ("Substring", 3): (["abcde", 2, 2], "bc"),
    ("SubstringIndex", 3): (["red::blue::green", "::", -2], "blue::green"),
    ("ToHex", 1): ([18], "12"),
    ("Translate", 3): (["abca", "ac", "XY"], "XbYX"),
    ("Trim", 1): (["  ab  "], "ab"),
    ("Trim", 2): (["xxabxx", "x"], "ab"),
    ("Upper", 1): (["aBc"], "ABC"),
}

BINARY = {
    ("BinaryBitLength", 1): ([b"\x00\xfe\x10"], 24),
    ("BinaryConcat", 2): ([b"\x00\xff", b"\x10\x01"], b"\x00\xff\x10\x01"),
    ("BinaryLength", 1): ([b"\x00\xfe\x10"], 3),
    ("BinaryLtrim", 2): ([b"\xff\x00\x01\x02\x00", b"\x00\xff"], b"\x01\x02\x00"),
    ("BinaryOctetLength", 1): ([b"\x00\xfe\x10"], 3),
    ("BinaryOverlay", 3): ([b"\x00\x01\x02\x03", b"\xfe\xff", 2], b"\x00\xfe\xff\x03"),
    ("BinaryOverlay", 4): ([b"\x00\x01\x02\x03", b"\xfe\xff", 2, 1], b"\x00\xfe\xff\x02\x03"),
    ("BinaryPosition", 2): ([b"\x00\xff\x01\xff", b"\xff"], 2),
    ("BinaryPosition", 3): ([b"\x00\xff\x01\xff", b"\xff", 3], 4),
    ("BinaryRtrim", 2): ([b"\xff\x01\x02\x00\xff", b"\x00\xff"], b"\xff\x01\x02"),
    ("BinarySubstring", 2): ([b"\x00\xff\xfe\x01", 2], b"\xff\xfe\x01"),
    ("BinarySubstring", 3): ([b"\x00\xff\xfe\x01", 2, 2], b"\xff\xfe"),
    ("BinaryTrim", 2): ([b"\xff\x00\x01\x02\x00\xff", b"\x00\xff"], b"\x01\x02"),
}


def text_or_binary(method):
    name = method["MethodName"]
    base = name.removesuffix("Nullable")
    params = [p["Type"] for p in method["Parameters"]]
    key = (base, len(params))
    data = TEXT.get(key) or BINARY.get(key)
    if data is None or method["DeclaringType"] not in ("Korda.Orm.Sql", "Korda.Orm.TextFields"):
        return None
    values, expected = data
    owner = method["DeclaringType"].rsplit(".", 1)[-1]
    args, missing = [], []
    for i, (metadata, value) in enumerate(zip(params, values, strict=True)):
        field = metadata.startswith("Korda.Orm.Field`1<")
        if field:
            metadata = metadata[len("Korda.Orm.Field`1<"):-1]
        lifted = metadata.startswith("System.Nullable`1<")
        if lifted:
            metadata = metadata[len("System.Nullable`1<"):-1]
        if isinstance(value, bytes) and metadata == "System.Byte[]":
            carrier, descriptor = "byte[]", "Binary"
            token = "new byte[] { " + ", ".join(map(str, value)) + " }"
        elif isinstance(value, str) and metadata == "System.String":
            carrier, descriptor, token = "string", "Text", json.dumps(value)
        elif isinstance(value, int) and metadata == "System.Int32":
            carrier, descriptor, token = "int", "Int32", str(value)
        else:
            # Variadic collections and character overloads have independent input contracts.
            return None
        nullable = lifted or name.endswith("Nullable") and metadata in ("System.Byte[]", "System.String")
        if nullable:
            carrier += "?"
            descriptor = "Nullable" + descriptor
        def operand(text):
            cast = f"({carrier})({text})"
            return f"Sql.Literal({cast}, SqlTypes.{descriptor})" if field else cast
        args.append(operand(token))
        if nullable:
            missing.append((i, operand("null")))
    def call(operands):
        return f"{owner}.{name}({', '.join(operands)})"
    null_case = None
    if missing:
        index, absent = missing[0]
        changed = args.copy()
        changed[index] = absent
        null_case = call(changed)
    return call(args), expected, null_case
