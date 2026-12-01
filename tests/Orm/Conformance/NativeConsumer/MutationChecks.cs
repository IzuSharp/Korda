namespace Korda.Orm.Conformance;

internal static class MutationChecks
{
    private static void Reject(string dimension, Action compare)
    {
        try { compare(); }
        catch (OracleMismatch ex) when (ex.Dimension == dimension) { return; }
        throw new InvalidDataException($"Mutation escaped comparison of {dimension}.");
    }

    internal static void Run(IReadOnlyDictionary<string, OracleCase> cases)
    {
        var bound = cases["ORACLE-PARAM-02"];
        var reversed = bound.Parameters.Reverse().Select((p, i) => p with { Ordinal = i }).ToArray();
        Reject("parameters", () => Comparison.Layout(bound.Parameters, reversed));

        var nullCase = cases["ORACLE-NULL-01"];
        const string pg = "postgres-18";
        var original = nullCase.ExpectedSql[pg]!;
        Reject("SQL", () => Comparison.Sql(original, original.Replace(" IS NULL", " = NULL", StringComparison.Ordinal),
            pg, nullCase.Parameters, nullCase.Parameters));
        int order = original.IndexOf(" ORDER BY ", StringComparison.Ordinal);
        if (order < 0) throw new InvalidDataException("Missing ordered control fixture.");
        Reject("SQL", () => Comparison.Sql(original, original[..order], pg, nullCase.Parameters, nullCase.Parameters));
        var changed = nullCase.Result.Select(c => c with { Alias = c.Alias + "_" }).ToArray();
        Reject("result", () => Comparison.Result(nullCase.Result, changed));

        var duplicates = cases["ORACLE-SET-03"];
        Reject("rows", () => Comparison.Rows(duplicates.ExpectedRows, duplicates.ExpectedRows[..^1], duplicates.RowComparison));
        var nested = cases["ORACLE-NESTED-02"];
        if (nested.ExpectedRows[0][0] is not RowValue { Value: [NullValue] })
            throw new InvalidDataException("Missing present all-NULL child fixture.");
        var absent = nested.ExpectedRows.Select(r => r.ToArray()).ToArray();
        absent[0][0] = new NullValue();
        Reject("rows", () => Comparison.Rows(nested.ExpectedRows, absent, nested.RowComparison));

        ProfileLexicalControls();
        LexicalControls();
        ScalarAndSortingControls();
        var bag = cases["ORACLE-NESTED-04"];
        if (bag.ExpectedRows[0][0] is not ArrayValue members || bag.Result[0].CollectionOrder != "bag" ||
            members.Value.Length < 2) throw new InvalidDataException("Missing nested bag fixture.");
        Comparison.Rows(bag.ExpectedRows, [[new ArrayValue(members.Value.Reverse().ToArray())]],
            bag.RowComparison, bag.FloatTolerance, bag.Result);
        Reject("rows", () => Comparison.Rows(bag.ExpectedRows, [[new ArrayValue(members.Value[..^1])]],
            bag.RowComparison, bag.FloatTolerance, bag.Result));
        var duplicateSource = cases["ORACLE-EXTRA-MERGE-CARDINALITY"];
        Comparison.Diagnostic(duplicateSource.ExpectedDiagnostic, "cardinality-violation", "21000");
        Reject("diagnostic", () => Comparison.Diagnostic(duplicateSource.ExpectedDiagnostic, "cardinality-violation", "23503"));
        Reject("diagnostic", () => Comparison.Diagnostic(duplicateSource.ExpectedDiagnostic, "syntax", "21000"));
    }

    private static void ProfileLexicalControls()
    {
        const string maria = "mariadb-11.8", mysql = "mysql-8.4";
        Reject("SQL", () => Comparison.Sql("SELECT 1 /*M! + 1 */", "SELECT 1", maria, [], []));
        foreach (var profile in new[] { maria, mysql })
        {
            const string literal = """SELECT 'prefix\' AS value""";
            if (!SqlTokens.Read(literal, profile, []).Contains("""'prefix\'"""))
                throw new InvalidDataException("SQL mode failed to preserve a final literal backslash.");
            Reject("SQL", () => Comparison.Sql(literal, """SELECT 'prefix' AS value""", profile, [], []));
            Comparison.Sql("SELECT 1-- ignored\n+2", "SELECT 1+2", profile, [], []);
            Reject("SQL", () => Comparison.Sql("SELECT 1--2", "SELECT 1", profile, [], []));
            Reject("SQL", () => Comparison.Sql("SELECT 1 /*!40000 + 1 */", "SELECT 1", profile, [], []));
            Reject("SQL", () => Comparison.Sql("SELECT 1 /*!40000 + 1 */", "SELECT 1 /*!40001 + 1 */", profile, [], []));
        }
        const string continued = "SELECT 'north'\n'west'";
        Comparison.Sql(continued, "SELECT 'north' -- adjoining literal\r\n 'west'", "postgres-18", [], []);
        foreach (var gap in new[] { " ", "\t", "/*\n*/", "\n/* gap */", "/* gap */\n" })
            Reject("SQL", () => Comparison.Sql(continued, "SELECT 'north'" + gap + "'west'", "postgres-18", [], []));
        Comparison.Sql(continued, "SELECT 'north' 'west'", "sqlite-3.45", [], []);
        const string escaped = "SELECT E'north'\n'\\'s'";
        Comparison.Sql(escaped, escaped.Replace("\n", "-- continued\r\n"), "postgres-18", [], []);
        Reject("SQL", () => Comparison.Sql(escaped, escaped.Replace("s'", "x'"), "postgres-18", [], []));
        ParameterSpec[] parameters = [new("a", 0, -1, "int64", false), new("b", 1, -1, "int64", false)];
        Comparison.Sql("SELECT @p0 /*M!110800 + @p1 */", "SELECT @p0/*M!110800 +@p1*/",
            maria, parameters, parameters);
        Comparison.Sql("SELECT 1--\u0001 ignored\n+2", "SELECT 1+2", mysql, [], []);
        Comparison.Sql("SELECT 1 /*M! + 1 */", "SELECT 1", mysql, [], []);
        Comparison.Sql("SELECT 1 /*M!110800 + 1 */", "SELECT 1 /*M!110800 +1*/", maria, [], []);
        Comparison.Sql("SELECT 1--2", "SELECT 1", "postgres-18", [], []);
        Comparison.Sql("SELECT 1 /*!40000 + 1 */", "SELECT 1", "sqlite-3.45", [], []);
        const string dollar = "SELECT $tag$/* one */$tag$";
        var changed = dollar.Replace("one", "two");
        Reject("SQL", () => Comparison.Sql(dollar, changed, "postgres-18", [], []));
        Comparison.Sql(dollar, changed, mysql, [], []);
    }

    private static void LexicalControls()
    {
        const string profile = "postgres-18";
        const string sql = "SELECT \"order\", 'O''Reilly -- $1', $tag$/* $2 */$tag$, x::int >= $1";
        ParameterSpec[] layout = [new("id", 0, -1, "int64", false)];
        Comparison.Sql(sql, "/* margin /* inner */ */ " + sql.Replace(" >= ", ">=/* comment */"), profile, layout, layout);
        foreach (var variant in new[] { sql.Replace("order", "Order"), sql.Replace("O''Reilly", "O''ReillY"),
                     sql.Replace("/* $2 */", "/* $1 */"), sql.Replace(">=", ">"), sql.Replace("::int", "") })
            Reject("SQL", () => Comparison.Sql(sql, variant, profile, layout, layout));
        try { SqlTokens.Read(sql.Replace(">= $1", ">= $2"), profile, layout); }
        catch (InvalidDataException) { return; }
        throw new InvalidDataException("Unknown occurrence ordinal was independently renumbered.");
    }

    private static void ScalarAndSortingControls()
    {
        OracleValue[][] original = [[new IntegerValue("9007199254740993"), new TextValue("a")],
            [new IntegerValue("9007199254740993"), new TextValue("b")], [new IntegerValue("9007199254740994"), new TextValue("c")]];
        OracleValue[][] swap = [original[1], original[0], original[2]];
        Comparison.Rows(original, swap, new("grouped", [0]));
        Reject("rows", () => Comparison.Rows(original, swap, new("ordered", [0, 1])));
        Reject("rows", () => Comparison.Rows(original, [original[2], original[0], original[1]], new("grouped", [0])));
        Comparison.Rows(original, [original[2], original[1], original[0]], null);
        Reject("rows", () => Comparison.Rows(original, [original[0], original[0], original[2]], null));
        Comparison.Rows([[new DecimalValue("9999999999999999999999999999999.010")]],
            [[new DecimalValue("9999999999999999999999999999999.01")]], null);
        Reject("rows", () => Comparison.Rows([[new DecimalValue("9.000000000000000000001")]], [[new DecimalValue("9")]], null, 1));
        Comparison.Rows([[new DoubleValue("3ff0000000000000")]], [[new DoubleValue("3ff0000000000001")]], null, 1e-12);
        Reject("rows", () => Comparison.Rows([[new DoubleValue("0000000000000000")]], [[new DoubleValue("8000000000000000")]], null));
        Reject("rows", () => Comparison.Rows([[new NullValue()]], [[new TextValue("null")]], null));
    }
}
