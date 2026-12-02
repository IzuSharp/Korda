using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Korda.Orm.Compilation;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;

internal static partial class Program
{
    private static readonly List<string> Events = [];

    private static T Read<T>(T value, string name)
    {
        Events.Add(name);
        return value;
    }

    private static void Equal(int number, [CallerArgumentExpression(nameof(number))] string text = "",
        [CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
    {
        if (number != 1 || !text.StartsWith("Sql.Select(Sql.One())", StringComparison.Ordinal) ||
            !text.Contains("OrmSession.Borrow", StringComparison.Ordinal) || line != 111 ||
            !file.EndsWith("Program.cs", StringComparison.Ordinal))
            throw new InvalidOperationException($"{number} at {file}({line}): {text}");
    }

    private static int StaticCall(SqliteConnection connection, SqliteServices services, int limit, long input) =>
        QueryExecutionExtensions.First<int>(
            session: OrmSession.Borrow(Read(connection, "connection"), SqliteProfile.Create(Read(limit, "profile")), Read(services, "services")),
            query: Sql.Select(field: Sql.Value(value: checked((int)Read(input, "value")), type: SqlTypes.Int32)));

    private static int Cardinality(int endpoint, SqliteConnection connection, SqliteServices services, int limit, long input) =>
        endpoint switch
        {
            0 => Sql.Select(Sql.Value(checked((int)Read(input, "value")), SqlTypes.Int32))
                .FirstOrDefault(OrmSession.Borrow(connection, SqliteProfile.Create(Read(limit, "profile")), services)),
            1 => Sql.Select(Sql.Value(checked((int)Read(input, "value")), SqlTypes.Int32))
                .Single(OrmSession.Borrow(connection, SqliteProfile.Create(Read(limit, "profile")), services)),
            2 => Sql.Select(Sql.Value(checked((int)Read(input, "value")), SqlTypes.Int32))
                .SingleOrDefault(OrmSession.Borrow(connection, SqliteProfile.Create(Read(limit, "profile")), services)),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint))
        };

    private static int LocalBorrow(SqliteConnection connection, SqliteServices services, int limit, long input)
    {
        var @event = SqliteProfile.Create(Read(limit, "factory"));
        var session = OrmSession.Borrow(Read(connection, "connection"), @event, Read(services, "services"));
        return Sql.Select(Sql.Value(checked((int)Read(input, "value")), SqlTypes.Int32)).First(session);
    }

    private static int LocalOwn(SqliteConnection connection, SqliteServices services, int limit, int input)
    {
        var profile = SqliteProfile.Create(Read(limit, "factory"));
        var owner = OrmSession.Own(Read(connection, "connection"), profile, Read(services, "services"));
        int result = Sql.Select(Sql.Value(Read(input, "value"), SqlTypes.Int32)).Single(owner);
        owner.DisposeAsync().GetAwaiter().GetResult();
        return result;
    }

    private static string? ReplacedJsonPredicate(OrmSession session, string source, string? text) =>
        Sql.Select(Sql.Literal<string>("row")).Where(Sql.Value(Read(source, "original"), SqlTypes.Text)
            .IsNotJson().WithIsJsonField(Sql.Value<string?>(Read(text, "replacement"))))
            .FirstOrDefault(Read(session, "session"));

    private static string? WideScalarComparison(OrmSession session, long left, long right) =>
        Sql.Select(Sql.Literal<string>("row")).Where(FieldOperations.Lt<long>(
            right: Sql.Value(Read(right, "B")), left: Sql.Value(Read(left, "A")))).FirstOrDefault(Read(session, "session"));

    private static string? NullableRawComparison(OrmSession session, string? left, string? right) =>
        Sql.Select(Sql.Literal<string>("row")).Where(FieldOperations.IsNotDistinctFrom<string>(
            right: Read(right, "B")!, left: Sql.Value<string>(Read(left, "A")!))).FirstOrDefault(Read(session, "session"));

    private static string? NullableFieldComparison(OrmSession session, string? left, string? right) =>
        Sql.Select(Sql.Literal<string>("row")).Where(Sql.Value<string>(Read(left, "A")!)
            .IsDistinctFrom(Sql.Value<string>(Read(right, "B")!))).FirstOrDefault(Read(session, "session"));

    private static string? RequiredRawComparison(OrmSession session, string left, string? right) =>
        Sql.Select(Sql.Literal<string>("row")).Where(FieldOperations.Eq<string>(
            right: Read(right, "B")!, left: Sql.Value(Read(left, "A"), SqlTypes.Text))).FirstOrDefault(Read(session, "session"));

    private static long CapturePair(CaptureProbe probe) =>
        Sql.Select(Sql.Value<int>(probe.Next()).Add(Sql.Value<int>(probe.Next()))).First(probe.Session);

    private static long CaptureOverflow(CaptureProbe probe, long input) =>
        Sql.Select(Sql.Value(checked((int)probe.Wide(input))).Add(Sql.Value<int>(probe.Next()))).First(probe.Session);

    private static string CaptureConvertedText(CaptureProbe probe, string text) =>
        Sql.Select(Sql.Value<string>(probe.Text(text), SqlTypes.Text)).First(probe.Session);

    private static string InferredNullLiteral(CaptureProbe probe) =>
        Sql.Select(Sql.Literal<string>(null!)).First(probe.Session);

    private static string CaptureInferredText(CaptureProbe probe, string text) =>
        Sql.Select(Sql.Value<string>(probe.Text(text))).First(probe.Session);

    private static int Unknown(OrmSession session, int input) =>
        Sql.Select(Sql.Value(Read(input, "value"), SqlTypes.Int32)).First(Read(session, "session"));

    private static Task<int> UnknownAsync(OrmSession session, int input, CancellationToken token) =>
        Sql.Select(Sql.Value(Read(input, "value"))).SingleAsync(Read(session, "session"), Read(token, "token"));

    private static long Expression(int kind, SqliteConnection db, SqliteServices services, int limit, long left, long right) =>
        kind switch
        {
            0 => Sql.Select(Sql.Zero()).First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            1 => Sql.Select(Sql.Two()).First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            2 => Sql.Select(Sql.Literal(int.MinValue)).First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            3 => Sql.Select(Sql.Literal<int>(int.MaxValue)).First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            4 => Sql.Select(Sql.Literal(type: SqlTypes.Int32, value: -23)).First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            5 => Sql.Select(Sql.Value(checked((int)Read(left, "left"))).Add(Sql.Value<int>(checked((int)Read(right, "right")))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            6 => QueryExecutionExtensions.First(query: Sql.Select(field: checked(NumericFields.Subtract(
                right: (int)Read(right, "right"), left: Sql.Value((int)Read(left, "left"))))),
                session: OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            7 => Sql.Select(Sql.Value((int)Read(left, "left")).Multiply(Sql.Value((int)Read(right, "right"))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            8 => Sql.Select(Sql.Value((int)Read(left, "left")).Add((int)Read(right, "right")))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            9 => Sql.Select(NumericFields.Subtract(right: Sql.Value((int)Read(right, "right")), left: Sql.Value((int)Read(left, "left"))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            10 => Sql.Select(Sql.Value((int)Read(left, "left")).Multiply((int)Read(right, "right")))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            11 => Sql.Select(Sql.BitAnd(Sql.BitOr(Sql.Value((int)Read(left, "left")), Sql.Literal(9)),
                Sql.BitNot(Sql.Value<int>((int)Read(right, "right")))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            12 => Sql.Select(Sql.BitXor(right: Sql.Value((int)Read(right, "right")), left: Sql.Value((int)Read(left, "left"))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            13 => Sql.Select(Sql.BitNand(Sql.Value(Read(13, "left")), Sql.Value(Read(2, "right"))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            14 => Sql.Select(Sql.BitNor(Sql.Value(Read(13, "left")), Sql.Value(Read(2, "right"))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            15 => Sql.Select(Sql.BitXNor(Sql.Value(Read(13, "left")), Sql.Value(Read(2, "right"))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            16 => Sql.Select(Sql.BitCount(Sql.Value(Read(13, "left"))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            17 => Sql.Select(Sql.BitGet(Sql.Value(Read(13, "left")), Sql.Value(Read(2, "right"))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            18 => Sql.Select(Sql.Shl(Sql.Value(Read(13, "left")), Sql.Value(Read(2, "right"))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            19 => Sql.Select(Sql.Shr(Sql.Value(Read(13, "left")), Sql.Value(Read(2, "right"))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

    private static void CheckExpressions(SqliteConnection db, SqliteServices services, int limit)
    {
        const int left = 2_000_000_000, right = 1_500_000_001;
        (long Row, string Trace, int Slots)[] expected = [
            (0, "profile", 0), (2, "profile", 0), (int.MinValue, "profile", 0), (int.MaxValue, "profile", 0), (-23, "profile", 0),
            ((long)left + right, "left,right,profile", 2), ((long)left - right, "right,left,profile", 2),
            ((long)left * right, "left,right,profile", 2), ((long)left + right, "left,right,profile", 2),
            ((long)left - right, "right,left,profile", 2), ((long)left * right, "left,right,profile", 2),
            ((left | 9) & ~right, "left,right,profile", 2), (left ^ right, "right,left,profile", 2),
            (~(13 & 2), "left,right,profile", 2),
            (~(13 | 2), "left,right,profile", 2),
            (~(13 ^ 2), "left,right,profile", 2),
            (3, "left,profile", 1),
            (1, "left,right,profile", 2),
            (52, "left,right,profile", 2),
            (3, "left,right,profile", 2)
        ];
        for (int kind = 0; kind < expected.Length; kind++)
        {
            Events.Clear();
            long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            long result = Expression(kind, db, services, limit, left, right);
            long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
            if (result != expected[kind].Row || string.Join(",", Events) != expected[kind].Trace ||
                slots != (limit == 32766 ? 0 : expected[kind].Slots))
                throw new Exception($"Scalar expression {kind}, limit {limit} gave {result}, {string.Join(",", Events)}, slots={slots}.");
        }
        Events.Clear();
        try { Expression(6, db, services, limit, left, long.MaxValue); throw new Exception("Lost checked scope."); }
        catch (OverflowException) { }
        if (string.Join(",", Events) != "right") throw new Exception("A named failing right operand evaluated the left or session.");
    }

    private static Task<long> AsyncCardinality(int endpoint, SqliteConnection db, SqliteServices services, int limit,
        long input, CancellationToken token, bool throwOnToken = false)
    {
        CancellationToken GetToken()
        {
            Read(token, "token");
            return throwOnToken ? throw new FormatException("token getter") : token;
        }

        return endpoint switch
        {
            0 => Sql.Select(Sql.Value(checked((int)Read(input, "value"))).Add(Sql.One())).FirstAsync(
                OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services), GetToken()),
            1 => Sql.Select(Sql.Value(checked((int)Read(input, "value"))).Add(Sql.One())).FirstOrDefaultAsync(
                OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            2 => QueryExecutionExtensions.SingleAsync(cancellationToken: GetToken(),
                query: Sql.Select(Sql.Value(checked((int)Read(input, "value"))).Add(Sql.One())),
                session: OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            3 => Sql.Select(Sql.Value(checked((int)Read(input, "value"))).Add(Sql.One())).SingleOrDefaultAsync(
                cancellationToken: GetToken(), session: OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint))
        };
    }

    private static void CheckAsync(SqliteConnection db, SqliteServices services, int limit, bool original)
    {
        string[] traces = ["value,profile,token", "value,profile", "token,value,profile", "value,token,profile"];
        Task<long> Run(int endpoint, long input, CancellationToken token, bool throwOnToken = false) => original
            ? OriginalAsyncCardinality(endpoint, db, services, limit, input, token, throwOnToken)
            : AsyncCardinality(endpoint, db, services, limit, input, token, throwOnToken);
        bool compiled = !original && limit == 32766;
        var canceled = new CancellationToken(canceled: true);
        for (int endpoint = 0; endpoint < traces.Length; endpoint++)
        {
            if (endpoint != 1)
            {
                Events.Clear();
                try
                {
                    _ = Run(endpoint, 31, canceled);
                    throw new Exception("An already-canceled call returned a task.");
                }
                catch (OperationCanceledException e) when (e.CancellationToken == canceled) { }
                if (string.Join(",", Events) != traces[endpoint]) throw new Exception("Cancellation moved across source inputs.");
            }

            Events.Clear();
            long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            long result = Run(endpoint, int.MaxValue, default).GetAwaiter().GetResult();
            long allocated = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
            if (result != (long)int.MaxValue + 1 || allocated != (compiled ? 0 : 1) ||
                string.Join(",", Events) != traces[endpoint])
                throw new Exception($"Async endpoint {endpoint}: row {result}, slots {allocated}, trace {string.Join(",", Events)}.");
        }
        Events.Clear();
        try { _ = Run(2, 7, default, throwOnToken: true); throw new Exception("Expected throwing getter."); }
        catch (FormatException error) when (error.Message == "token getter") { }
        if (string.Join(",", Events) != "token") throw new Exception("The throwing token getter ran later inputs.");
        Events.Clear();
        try { _ = Run(2, long.MaxValue, default); throw new Exception("Expected checked overflow."); }
        catch (OverflowException) { }
        if (string.Join(",", Events) != "token,value") throw new Exception("Session ran after an overflowing capture.");
    }

    private static int Filtered(SqliteConnection db, SqliteServices services, int limit, long right) =>
        QueryOperations.Where(condition: FieldOperations.Gt(right: checked((int)Read(right, "right")),
                left: Sql.Value(Read(3, "left"))), query: Sql.Select(Sql.Value(Read(42, "projection"))))
            .SingleOrDefault(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services));

    private static int Replaced(SqliteConnection db, SqliteServices services, int limit) =>
        Sql.Select(Sql.Two()).Where(Sql.One().Eq(Read(0, "unused"))).Where(Sql.True())
            .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services));

    private static Task<long> NoRows(SqliteConnection db, SqliteServices services, int limit) =>
        Sql.Select(Sql.Two().Add(Sql.One())).Where(Sql.False().Or(Sql.Unknown()).Not().And(Sql.True()))
            .FirstAsync(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));

    private static void CheckFilters(SqliteConnection db, SqliteServices services, int limit, bool original)
    {
        int Run(long right) => original ? OriginalFiltered(db, services, limit, right) : Filtered(db, services, limit, right);
        bool hit = !original && limit == 32766;
        foreach (int right in new[] { 2, 4 })
        {
            Events.Clear();
            long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            int result = Run(right);
            if (result != (right == 2 ? 42 : 0) || Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1 != (hit ? 0 : 3) ||
                string.Join(",", Events) != "right,left,projection,profile") throw new Exception("Filtered row, route or effects changed.");
        }
        Events.Clear();
        try { Run(long.MaxValue); throw new Exception("Expected checked conversion."); }
        catch (OverflowException) { }
        if (string.Join(",", Events) != "right") throw new Exception("Throwing predicate evaluated later source arguments.");
        Events.Clear();
        long first = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        int retained = original ? OriginalReplaced(db, services, limit) : Replaced(db, services, limit);
        if (retained != 2 || string.Join(",", Events) != "unused,profile" ||
            Sql.Param("probe", SqlTypes.Int32).Id.Value - first - 1 != (hit ? 0 : 1))
            throw new Exception("A replaced WHERE must retain its original effects and disappear from the SQL.");
        try
        {
            (original ? OriginalNoRows(db, services, limit) : NoRows(db, services, limit)).GetAwaiter().GetResult();
            throw new Exception("SQL UNKNOWN passed the filter.");
        }
        catch (InvalidOperationException) { }
    }

    private static void CheckStructuralLiterals(SqliteConnection db, SqliteServices services, int limit)
    {
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        long wide = Sql.Select(Sql.Literal(-9_000_000_001L)).Where(Sql.Value(1).Eq(1))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        bool flag = Sql.Select(Sql.Literal<bool>(true)).Single(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        string text = Sql.Select(Sql.Literal(type: SqlTypes.Text, value: "a'λ\n\""))
            .Single(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        double number = Sql.Select(Sql.Literal<double>(-451.125d, SqlTypes.Float64))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        decimal exact = Sql.Select(Sql.Literal(99.1250m)).Single(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        long runtimeSlots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (exact != 99.1250m || wide != -9_000_000_001L || !flag || text != "a'λ\n\"" || number != -451.125d ||
            runtimeSlots != (limit == 32766 ? 0 : 2))
            throw new InvalidOperationException("Structural constant changed during dispatch or frozen replay.");
    }

    private static void Between(ref long input, bool fail)
    {
        Events.Add("between");
        input++;
        if (fail) throw new FormatException("between");
    }

    private static int LocalCapture(SqliteConnection db, SqliteServices services, int limit, long input, bool fail)
    {
        var @event = Sql.Select(
            field: Sql.Value(checked((int)Read(input, "capture")))
        );
        Between(ref input, fail);
        return QueryExecutionExtensions.First(session: OrmSession.Borrow(db,
            SqliteProfile.Create(Read(limit, "profile")), services), query: @event);
    }

    private static Task<long> FilteredLocal(SqliteConnection db, SqliteServices services, int limit, long input)
    {
        Query<
            long> query = Sql.Select(Sql.Two().Add(checked((int)Read(input, "capture")))).Where(Sql.True());
        Between(ref input, false);
        return query.SingleAsync(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services));
    }

    private static string LocalText(SqliteConnection db, SqliteServices services, int limit, string input)
    {
        Query<string> query = Sql.Select(Sql.Upper(Sql.Value(Read(input, "capture"))));
        input = Read("later", "changed");
        return query.First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services));
    }

    private static void CheckLocalQueries(SqliteConnection db, SqliteServices services, int limit, bool original)
    {
        int Call(long input, bool fail) => original ? OriginalLocalCapture(db, services, limit, input, fail) :
            LocalCapture(db, services, limit, input, fail);
        long slots = !original && limit == 32766 ? 0 : 1;
        Events.Clear();
        long start = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        if (Call(13, false) != 13 || string.Join(",", Events) != "capture,between,profile" ||
            Sql.Param("probe", SqlTypes.Int32).Id.Value - start - 1 != slots)
            throw new Exception("A named terminal moved the local capture past a mutation or selected the wrong route.");
        Events.Clear();
        start = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        if ((original ? OriginalFilteredLocal(db, services, limit, 13) : FilteredLocal(db, services, limit, 13))
            .GetAwaiter().GetResult() != 15 || string.Join(",", Events) != "capture,between,profile" ||
            Sql.Param("probe", SqlTypes.Int32).Id.Value - start - 1 != slots)
            throw new Exception("A filtered explicit query local lost its capture or result.");
        string Text(string value) => original ? OriginalLocalText(db, services, limit, value) : LocalText(db, services, limit, value);
        Events.Clear();
        start = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        if (Text("abc") != "ABC" || string.Join(",", Events) != "capture,changed,profile" ||
            Sql.Param("probe", SqlTypes.Int32).Id.Value - start - 1 != slots)
            throw new Exception("A typed local lost its definition-time text value.");
        Events.Clear();
        try { Text(null!); throw new Exception("Missing non-null capture guard."); }
        catch (KordaOrmException e) when (e.Code == "KORM-BIND-004") { }
        if (string.Join(",", Events) != "capture") throw new Exception("A local non-null guard moved past the definition.");
        Events.Clear();
        try { Call(13, true); throw new Exception("Expected an intervening exception."); }
        catch (FormatException e) when (e.Message == "between") { }
        if (string.Join(",", Events) != "capture,between") throw new Exception("The terminal evaluated after an intervening exception.");
        Events.Clear();
        try { Call(long.MaxValue, false); throw new Exception("Expected capture overflow."); }
        catch (OverflowException) { }
        if (string.Join(",", Events) != "capture") throw new Exception("The definition did not throw before later statements.");
    }

    private static string RawReplace(SqliteConnection db, SqliteServices services, int limit, string text, string search) =>
        Sql.Select(Sql.Replace(replacement: Read("λ", "replacement"), search: Sql.Lower(Read(search, "search")),
            text: Read(text, "text"))).First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services));

    private static string ThrowingText() => throw new FormatException("text");

    private static string RawThrow(SqliteConnection db, SqliteServices services, int limit) =>
        Sql.Select(Sql.Replace(replacement: Read<string>(null!, "null"), search: Read("a", "search"), text: ThrowingText()))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services));

    private static T ConditionalInput<T>(T value, string tag, bool fail)
    {
        Events.Add(tag);
        if (fail) throw new FormatException(tag);
        return value;
    }

    private static int ConditionalField(SqliteConnection db, SqliteServices services, int limit, bool flag, bool fail) =>
        QueryExecutionExtensions.First(session: OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services),
            query: Sql.Select(ConditionalInput(flag, "selector", fail) ? Sql.One() : Sql.Two()));

    private static int ConditionalValue(SqliteConnection db, SqliteServices services, int limit, bool flag, bool failFirst, bool failSecond) =>
        Sql.Select(Sql.Value(Read(flag, "selector") ? ConditionalInput(17, "first", failFirst) : ConditionalInput(29, "second", failSecond)))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services));

    private static void CheckConditional(SqliteConnection db, SqliteServices services, int limit, bool original)
    {
        int Field(bool choose, bool fail) => original ? OriginalConditionalField(db, services, limit, choose, fail) :
            ConditionalField(db, services, limit, choose, fail);
        int Value(bool choose, bool first, bool second) => original ? OriginalConditionalValue(db, services, limit, choose, first, second) :
            ConditionalValue(db, services, limit, choose, first, second);
        foreach (bool choose in new[] { true, false })
        {
            Events.Clear();
            if (Field(choose, false) != (choose ? 1 : 2) || string.Join(",", Events) != "profile,selector")
                throw new Exception("A structural selector, terminal input or variant changed.");
            Events.Clear();
            long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            int value = Value(choose, !choose, choose);
            long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
            if (value != (choose ? 17 : 29) || slots != (!original && limit == 32766 ? 0 : 1) ||
                string.Join(",", Events) != (choose ? "selector,first,profile" : "selector,second,profile"))
                throw new Exception("A conditional capture evaluated an unselected arm or used the wrong route.");
        }
        Events.Clear();
        try { Value(false, false, true); throw new Exception("Expected selected value failure."); }
        catch (FormatException e) when (e.Message == "second") { }
        if (string.Join(",", Events) != "selector,second") throw new Exception("The terminal moved before a throwing selected value.");
        Events.Clear();
        try { Field(true, true); throw new Exception("Expected selector failure."); }
        catch (FormatException e) when (e.Message == "selector") { }
        if (string.Join(",", Events) != "profile,selector") throw new Exception("A throwing structural selector moved past the session.");
    }

    private static void CheckRawText(SqliteConnection db, SqliteServices services, int limit, bool original)
    {
        string Replace(string text, string search) => original ? OriginalRawReplace(db, services, limit, text, search) :
            RawReplace(db, services, limit, text, search);
        Events.Clear();
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        string result = Replace("a-a", "A");
        long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (result != "λ-λ" || slots != (!original && limit == 32766 ? 0 : 3) ||
            string.Join(",", Events) != "replacement,search,text,profile")
            throw new Exception("Named raw and Field arguments changed order, value, or route.");
        Events.Clear();
        try { Replace("a", null!); throw new Exception("Expected nested text capture to reject null."); }
        catch (KordaOrmException e) when (e.Code == "KORM-BIND-004") { }
        if (string.Join(",", Events) != "replacement,search") throw new Exception("A nested guard moved after a later argument.");
        Events.Clear();
        try { Replace(null!, "a"); throw new Exception("Expected outer text capture to reject null."); }
        catch (KordaOrmException e) when (e.Code == "KORM-BIND-004") { }
        if (string.Join(",", Events) != "replacement,search,text") throw new Exception("The terminal ran after a failed raw text capture.");
        Events.Clear();
        try
        {
            _ = original ? OriginalRawThrow(db, services, limit) : RawThrow(db, services, limit);
            throw new Exception("Expected final text getter to throw.");
        }
        catch (FormatException e) when (e.Message == "text") { }
        if (string.Join(",", Events) != "null,search") throw new Exception("An outer null guard ran before all its operands.");
    }

    private static long MeasureText(SqliteConnection db, SqliteServices services, int limit, int kind, string value, string search) => kind switch
    {
        0 => Sql.Select(Sql.CharLength(Read(value, "value"))).First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
        1 => Sql.Select(Sql.Length(Sql.Upper(Read(value, "value")))).First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
        2 => Sql.Select(Sql.OctetLength(Sql.Value(Read(value, "value")))).First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
        3 => Sql.Select(Sql.BitLength(Read(value, "value"))).First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
        4 => Sql.Select(Sql.Ascii(Read(value, "value"))).First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
        5 => Sql.Select(Sql.Position(search: Read(search, "search"), source: Sql.Value(Read(value, "value"))))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
        _ => Sql.Select(Sql.CharLength(Read(value, "value")).Add(Sql.One())).Where(Sql.BitLength(Sql.Literal("A")).Eq(Sql.Literal(8)))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services))
    };

    private static void CheckTextMeasures(SqliteConnection db, SqliteServices services, int limit, bool original)
    {
        long Measure(int kind, string value, string search) => original ? OriginalMeasureText(db, services, limit, kind, value, search) :
            MeasureText(db, services, limit, kind, value, search);
        (int Kind, string Value, string Search, long Expected)[] cases = [
            (0, "Aλ", "", 2), (1, "aλ", "", 2), (2, "Aλ", "", 3), (3, "Aλ", "", 24), (4, "abc", "", 97),
            (5, "aλb", "λ", 2), (5, "aλb", "?", 0), (6, "Aλ", "", 3)
        ];
        foreach (var sample in cases)
        {
            Events.Clear();
            long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            long result = Measure(sample.Kind, sample.Value, sample.Search);
            long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
            long expectedSlots = !original && limit == 32766 ? 0 : sample.Kind == 5 ? 2 : 1;
            if (result != sample.Expected || slots != expectedSlots ||
                string.Join(",", Events) != (sample.Kind == 5 ? "search,value,profile" : "value,profile"))
                throw new Exception($"Wrong text measure, evaluation order or route: {sample.Kind}/{result}.");
        }
        Events.Clear();
        try { Measure(5, null!, "x"); throw new Exception("A required text capture accepted null."); }
        catch (KordaOrmException e) when (e.Code == "KORM-BIND-004") { }
        if (string.Join(",", Events) != "search,value") throw new Exception("Session ran despite a failed text capture.");
    }

    private static void CheckTextFunctions(SqliteConnection db, SqliteServices services, int limit)
    {
        (string Value, string Trace)[] expected = [
            ("AB", "a,profile"),
            ("ab", "a,profile"),
            ("Ab  ", "a,profile"),
            ("  Ab", "a,profile"),
            ("Ab", "a,profile"),
            ("abxx", "a,b,profile"),
            ("xxab", "a,b,profile"),
            ("ab", "a,b,profile"),
            ("bλa", "a,profile"),
            ("O'Brien λ", "a,b,profile"),
            ("brcdbr", "a,b,profile"),
            ("λλ-bb", "a,b,c,profile")
        ];
        for (int i = 0; i < expected.Length; i++)
        {
            Events.Clear();
            long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            string row = i switch
            {
                0 => Sql.Select(Sql.Upper(Sql.Value(Read("aB", "a"))))
                    .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
                1 => Sql.Select(Sql.Lower(Sql.Value(Read("aB", "a"))))
                    .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
                2 => Sql.Select(Sql.Ltrim(Sql.Value(Read("  Ab  ", "a"))))
                    .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
                3 => Sql.Select(Sql.Rtrim(Sql.Value(Read("  Ab  ", "a"))))
                    .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
                4 => Sql.Select(Sql.Trim(Sql.Value(Read("  Ab  ", "a"))))
                    .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
                5 => Sql.Select(Sql.Ltrim(Sql.Value(Read("xxabxx", "a")), Sql.Value(Read("x", "b"))))
                    .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
                6 => Sql.Select(Sql.Rtrim(Sql.Value(Read("xxabxx", "a")), Sql.Value(Read("x", "b"))))
                    .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
                7 => Sql.Select(Sql.Trim(Sql.Value(Read("xxabxx", "a")), Sql.Value(Read("x", "b"))))
                    .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
                8 => Sql.Select(Sql.Reverse(Sql.Value(Read("aλb", "a"))))
                    .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
                9 => Sql.Select(Sql.Concat(Sql.Value(Read("O'Brien ", "a")), Sql.Value(Read("λ", "b"))))
                    .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
                10 => Sql.Select(Sql.Replace(Sql.Value(Read("abracadabra", "a")), Sql.Value(Read("a", "b"))))
                    .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
                11 => Sql.Select(Sql.Replace(Sql.Value(Read("aa-bb", "a")), Sql.Value(Read("a", "b")), Sql.Value(Read("λ", "c"))))
                    .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)),
                _ => throw new ArgumentOutOfRangeException(nameof(i))
            };
            long after = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            if (row != expected[i].Value || string.Join(",", Events) != expected[i].Trace || (after - before == 1) != (limit == 32766))
                throw new InvalidOperationException($"Text function {i} returned '{row}' with trace {string.Join(",", Events)}.");
        }
    }

    private static void CheckTypedValues(SqliteConnection db, SqliteServices services, int limit)
    {
        Events.Clear();
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        long wide = Sql.Select(Sql.Value(Read(7_000_000_031L, "long"))).First(
            OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services));
        bool flag = Sql.Select(Sql.Value(Read(true, "bool"))).Single(
            OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services));
        string? text = Sql.Select(Sql.Value<string>(Read("O'Brien λ", "text"), SqlTypes.Text))
            .Where(Sql.Value(Read(41, "number")).Eq(41)).FirstOrDefaultAsync(
                OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services)).GetAwaiter().GetResult();
        double floating = Sql.Select(Sql.Value(Read(21.125d, "double"))).First(
            OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services));
        decimal exact = Sql.Select(Sql.Value(Read(19.125m, "decimal"))).First(
            OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "profile")), services));
        long after = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        if (wide != 7_000_000_031L || !flag || text != "O'Brien λ" || floating != 21.125d || exact != 19.125m ||
            (after - before == 1) != (limit == 32766) ||
            string.Join(",", Events) != "long,profile,bool,profile,text,number,profile,double,profile,decimal,profile")
            throw new InvalidOperationException("Mixed scalar captures did not keep their typed values or evaluation order.");
        Events.Clear();
        try
        {
            Sql.Select(Sql.Value(Read((string)null!, "null"))).First(
                OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "late profile")), services));
            throw new InvalidOperationException("A required text capture accepted null.");
        }
        catch (KordaOrmException e) when (e.Code == "KORM-BIND-004") { }
        if (string.Join(",", Events) != "null") throw new InvalidOperationException("The null guard moved past session creation.");
    }

    private static void CheckSmallIntegers(SqliteConnection db, SqliteServices services, int limit)
    {
        Events.Clear();
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        var signed = Sql.Select(Sql.Value(Read(sbyte.MinValue, "signed"))).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var octet = Sql.Select(Sql.Literal(byte.MaxValue)).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var small = Sql.Select(Sql.Literal(short.MinValue)).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var unsigned = Sql.Select(Sql.Value(Read(ushort.MaxValue, "unsigned"), SqlTypes.UInt16)).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var wide = Sql.Select(Sql.Literal(uint.MaxValue)).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var empty = Sql.Select(Sql.Literal((short?)null)).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var nullArgument = Sql.Select(Sql.Value(Read((byte?)null, "null"))).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var lifted = Sql.Select(Sql.Value(Read((uint?)uint.MaxValue, "lifted"))).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (empty.HasValue || nullArgument.HasValue || lifted != uint.MaxValue || signed != sbyte.MinValue || octet != byte.MaxValue || small != short.MinValue ||
            unsigned != ushort.MaxValue || wide != uint.MaxValue || string.Join(",", Events) != "signed,unsigned,null,lifted" ||
            slots != (limit == 32766 ? 0 : 4))
            throw new Exception("Integer width, capture order or frozen replay differs at parameter limit " + limit);
    }

    private static void CheckBigIntegers(SqliteConnection db, SqliteServices services, int limit)
    {
        Events.Clear();
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        var constructed = Sql.Select(Sql.Literal(new BigInteger(long.MinValue))).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var parsed = Sql.Select(Sql.Literal(BigInteger.Parse("+0009223372036854775807", NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture))).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var captured = Sql.Select(Sql.Value(Read(new BigInteger(-987654), "integer"))).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var missing = Sql.Select(Sql.Literal((BigInteger?)null)).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var nullable = Sql.Select(Sql.Value(Read((BigInteger?)null, "nullable"))).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (constructed != long.MinValue || parsed != long.MaxValue || captured != -987654 || missing.HasValue ||
            nullable.HasValue || string.Join(",", Events) != "integer,nullable" || slots != (limit == 32766 ? 0 : 2))
            throw new Exception("BigInteger compiled values or replay differ at parameter limit " + limit);
    }

    private static bool? BooleanRow(int operation, bool? left, bool? right, SqliteConnection db, SqliteServices services, int limit) =>
        operation switch
        {
            0 => Sql.Select(Sql.Field(Sql.Condition(Read(left, "left")).And(Sql.Value(Read(right, "right")))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services)),
            1 => Sql.Select(Sql.Field(Sql.Condition(Read(left, "left")).AndNot(Sql.Value(Read(right, "right")))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services)),
            2 => Sql.Select(Sql.Field(Sql.Condition(Read(left, "left")).Or(Sql.Value(Read(right, "right")))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services)),
            3 => Sql.Select(Sql.Field(Sql.Condition(Read(left, "left")).OrNot(Sql.Value(Read(right, "right")))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services)),
            4 => Sql.Select(Sql.Field(Sql.Condition(Read(left, "left")).Xor(Sql.Value(Read(right, "right")))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services)),
            5 => Sql.Select(Sql.Field(Sql.Condition(Read(left, "left")).XorNot(Sql.Value(Read(right, "right")))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services)),
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };

    private static void CheckBooleanRows(SqliteConnection db, SqliteServices services, int limit)
    {
        bool?[] truth = [false, true, null];
        foreach (bool? left in truth)
        foreach (bool? right in truth)
        {
            bool?[] expected = [left & right, left & !right, left | right, left | !right, left ^ right, left ^ !right];
            for (int operation = 0; operation < expected.Length; operation++)
            {
                Events.Clear();
                long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
                bool? result = BooleanRow(operation, left, right, db, services, limit);
                long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
                if (result != expected[operation] || string.Join(",", Events) != "left,right" || slots != (limit == 32766 ? 0 : 2))
                    throw new Exception($"Wrong Boolean result, input order or frozen slot count for {operation}({left},{right}) on {limit}.");
            }
        }
    }

    private static void CheckConditionFold(SqliteConnection db, SqliteServices services, int limit)
    {
        Events.Clear();
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        bool? empty = Sql.Select(Sql.Field(Sql.And())).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        bool? unknown = Sql.Select(Sql.Field(Sql.Xor(Sql.Condition(Read((bool?)true, "first")), Sql.Unknown(),
            Sql.Condition(Read((bool?)false, "last"))))).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        bool? folded = Sql.Select(Sql.Field(Sql.Condition(ConditionOperator.Or, Sql.NoCondition(),
            Sql.Condition(Read((bool?)null, "null")), Sql.Condition(Read((bool?)true, "true")))))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (empty != true || unknown.HasValue || folded != true || slots != (limit == 32766 ? 0 : 4) ||
            string.Join(",", Events) != "first,last,null,true")
            throw new Exception("Condition fold changed SQL truth, element order or capture ownership.");
        Events.Clear();
        before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        bool? emptyList = Sql.Select(Sql.Field(Sql.Or(conditions: new Condition[] {})))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        bool? single = Sql.Select(Sql.Field(Sql.And(new[] { Sql.Condition(Read((bool?)null, "only")) })))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        bool? sequence = Sql.Select(Sql.Field(Sql.Condition(conditions: (IEnumerable<Condition>)new[] {
            Sql.Condition(Read((bool?)true, "one")), Sql.False(), Sql.Condition(Read((bool?)false, "two")),
            Sql.False(), Sql.False(), Sql.False(), Sql.False(), Sql.Condition(Read((bool?)true, "eight")) },
            operation: ConditionOperator.Xor))).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (emptyList != false || single.HasValue || sequence != false || slots != (limit == 32766 ? 0 : 4) ||
            string.Join(",", Events) != "only,one,two,eight")
            throw new Exception("The proved array or built-in enumerable changed its contents or evaluation order.");
        Events.Clear();
        try
        {
            _ = Sql.Select(Sql.Field(Sql.Or(Sql.Condition(Read((bool?)true, "start")), Sql.Condition(FailFoldElement()),
                Sql.Condition(Read((bool?)false, "unreached"))))).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
            throw new Exception("The second fold element should throw.");
        }
        catch (ArithmeticException) when (string.Join(",", Events) == "start,failure") { }

        static bool? FailFoldElement()
        {
            Events.Add("failure");
            throw new ArithmeticException();
        }
    }

    private static void CheckConditionModel(SqliteConnection db, SqliteServices services, int limit)
    {
        Events.Clear();
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        var row = Sql.Select(Sql.Field(Sql.Condition(Read((bool?)true, "original")).Not()
            .WithNotField(Sql.Value(Read((bool?)null, "replacement"))).GetNotCondition()))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var changed = Sql.Select(Sql.Value(Read((bool?)false, "old")).WithCondition(Sql.Condition(Read((bool?)true, "new"))))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (row.HasValue || changed != true || slots != (limit == 32766 ? 0 : 4) ||
            string.Join(",", Events) != "original,replacement,old,new")
            throw new Exception("Replacing a condition must evaluate discarded operands and preserve the replacement's SQL NULL.");
    }

    private static void CheckAppendedConditions(SqliteConnection db, SqliteServices services, int limit)
    {
        Events.Clear();
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        var empty = Sql.Select(Sql.Field(Sql.Condition(Read((bool?)null, "left")).AddConditions()))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var ordered = Sql.Select(Sql.Field(ConditionOperations.AddConditions(
            added: (IEnumerable<Condition>)new[] { Sql.Condition(Read((bool?)false, "first")), Sql.Condition(Read((bool?)true, "second")) },
            op: ConditionOperator.Or, left: Sql.Condition(Read((bool?)false, "last")))))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var reduced = Sql.Select(Sql.Field(Sql.True().AddConditions(ConditionOperator.Xor,
            Sql.Condition(Read((bool?)true, "third")), Sql.False(), Sql.True())))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (empty.HasValue || ordered != true || reduced != true || slots != (limit == 32766 ? 0 : 5) ||
            string.Join(",", Events) != "left,first,second,last,third")
            throw new Exception("An immutable condition append changed its receiver, source ordering or SQL fold.");
    }

    private static void CheckSubqueryPredicates(SqliteConnection db, SqliteServices services, int limit)
    {
        Events.Clear();
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        var empty = Sql.Select(Sql.Field(ConditionOperations.OrNotExists(
            query: Sql.Select(Sql.Value(Read(17, "project"))).Where(Sql.Condition(Read((bool?)false, "filter"))),
            left: Sql.Condition(Read((bool?)null, "left")))))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        bool? identity = Sql.Select(Sql.Field(ConditionOperator.And.Identity().Xor(OperatorMetadata.Identity(op: ConditionOperator.Or))))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var extracted = Sql.Select(Sql.Condition(Sql.Value(Read((bool?)null, "nullable"))).Not()
            .GetNotField().AsField(type: SqlTypes.NullableBoolean))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        short signed = Sql.Select(SqlFieldOperand.From(Sql.Value(Read((short)-211, "short"))).AsField(SqlTypes.Int16))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        string plain = Sql.Select(Sql.Literal(ConditionOperator.Or.ToSql(), SqlTypes.Text))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        string token = Sql.Select(Sql.Literal<string>(OperatorMetadata.ToKeyword(op: ConditionOperator.Xor).Text))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var present = Sql.Select(Sql.Field(Sql.Exists(Sql.Select(Sql.Value(Read("payload", "text"))))))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var unique = Sql.Select(Sql.Field(Sql.Unique(Sql.Select(Sql.Value(Read((int)7, "unique"))))))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var duplicates = Sql.Select(Sql.Field(Sql.NotUnique(Sql.Select(Sql.Literal((uint?)null)))))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (empty != true || present != true || unique != true || duplicates != false || identity != true || extracted.HasValue || signed != -211 || plain != "or" || token != "xor" ||
            slots != (limit == 32766 ? 0 : 7) || string.Join(",", Events) != "project,filter,left,nullable,short,text,unique")
            throw new Exception("Subquery predicates must preserve SQL cardinality, nullable truth and C# capture order.");
    }

    private static void CheckFragmentPredicate(SqliteConnection db, SqliteServices services, int limit)
    {
        Events.Clear();
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        try
        {
            bool? row = Sql.Select(Sql.Field(ConditionOperations.Or(
                children: new SqlTemplatePart[] { SqlTemplatePart.From(Sql.Value(Read(5, "first"))),
                    SqlTemplatePart.From(Sql.Value(Read(8, "second"))) },
                profile: SqliteProfile.Create(), sql: "{1} > {0} AND {1} > 0",
                left: Sql.Condition(Read((bool?)null, "left")))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
            bool? empty = Sql.Select(Sql.Field(Sql.Fragment(SqliteProfile.Create(), "1=0").AsCondition()))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
            if (limit != 32766 || row != true || empty != false)
                throw new Exception("Declared predicate returned an incorrect Boolean or accepted a different session profile.");
        }
        catch (KordaOrmException error) when (limit != 32766 && error.Code == "KORM-DIALECT-001" && error.Operation == "Sql.Fragment") { }
        long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (slots != (limit == 32766 ? 0 : 3) || string.Join(",", Events) != "first,second,left")
            throw new Exception("Declared typed holes must retain original source order independently of their physical occurrences.");
    }

    private static void CheckConditionMap(SqliteConnection db, SqliteServices services, int limit)
    {
        Events.Clear();
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        bool? match = Sql.Select(Sql.Field(Sql.Condition(new KeyValuePair<Field<int>, int>[] {
            new(value: Read(3, "first-value"), key: Sql.Value(Read(3, "first-key"))),
            KeyValuePair.Create(Sql.Value(Read(4, "second-key")), Read(4, "second-value")) })))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        bool? nullable = Sql.Select(Sql.Field(Sql.Condition(new[] {
            KeyValuePair.Create(Sql.Value<string>(Read("present", "text-key")), Read((string)null!, "text-value")) })))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        bool? different = Sql.Select(Sql.Field(Sql.Condition(new[] { KeyValuePair.Create(Sql.Literal((short)5), (short)-5) })))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (match != true || nullable.HasValue || different != false || slots != (limit == 32766 ? 0 : 7) ||
            string.Join(",", Events) != "first-value,first-key,second-key,second-value,text-key,text-value")
            throw new Exception("The condition map must preserve field descriptors, enumeration order and SQL equality results.");
        Events.Clear();
        try
        {
            _ = Sql.Select(Sql.Field(Sql.Condition(new KeyValuePair<Field<int>, int>[] {
                new(Sql.Value(Read(1, "first-key")), Read(1, "first-value")),
                new(value: FailingValue(), key: Sql.Value(Read(2, "unreached-key"))) })))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
            throw new Exception("The second map value should throw before its key.");
        }
        catch (ArithmeticException) when (string.Join(",", Events) == "first-key,first-value,failure") { }

        static int FailingValue()
        {
            Events.Add("failure");
            throw new ArithmeticException();
        }

    }

    private static void CheckRecordPredicate(SqliteConnection db, SqliteServices services, int limit)
    {
        var row = PredicateRow(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        Events.Clear();
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        bool? equal = Sql.Select(Sql.Field(Sql.Condition(fields: new IField[] {
            Sql.Value(Read(3, "first")), Sql.Literal((short)4) }, record: Read(row, "row"))))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        bool? different = Sql.Select(Sql.Field(Sql.Condition(Read(row, "row"), Sql.Literal(4), Sql.Literal((short)4))))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (equal != true || different != false || slots != (limit == 32766 ? 0 : 5) ||
            string.Join(",", Events) != "first,row,row")
            throw new Exception("The record guard, typed values or source order differ from the ordinary query.");

        Events.Clear();
        try
        {
            _ = Sql.Select(Sql.Field(Sql.Condition(Read(row, "record"), Sql.Value(Read(3, "field")))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "session")), services));
            throw new Exception("A record of degree two must reject one field.");
        }
        catch (KordaOrmException e) when (e.Code == "KORM-TYPE-003" && e.ExpressionPath == "Condition.RecordDegree" &&
            string.Join(",", Events) == "record,field") { }
        try
        {
            _ = Sql.Select(Sql.Field(Sql.Condition(row, Sql.Literal(3), Sql.Literal(4))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
            throw new Exception("The second record cell must retain its Int16 declaration.");
        }
        catch (KordaOrmException e) when (e.Code == "KORM-TYPE-003" && e.ExpressionPath == "Condition.RecordColumn") { }
        try
        {
            _ = Sql.Select(Sql.Field(Sql.Condition(record: null!, fields: new IField[] { Sql.Value(Read(0, "last")) })))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
            throw new Exception("A null record must fail after field evaluation.");
        }
        catch (ArgumentNullException e) when (e.ParamName == "record" && Events[^1] == "last") { }
    }

    private static void CheckScalarConversions(SqliteConnection db, SqliteServices services, int limit)
    {
        Events.Clear();
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        long converted = Sql.Select(Sql.Cast(target: SqlTypes.Int64, value: Sql.Value(Read(3, "cast"))))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        int? lifted = Sql.Select(Sql.Coerce<int?>(Sql.Value(Read(4, "nullable")).Nullable()))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        string? text = Sql.Select(Sql.Value(Read("text", "reference"), SqlTypes.Text).NullableReference())
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (converted != 3 || lifted != 4 || text != "text" || slots != (limit == 32766 ? 0 : 3) ||
            string.Join(",", Events) != "cast,nullable,reference")
            throw new Exception("Scalar conversion changed the source values, descriptors or runtime replay.");
    }

    private static void CheckConversionOperands(SqliteConnection db, SqliteServices services, int limit)
    {
        Events.Clear();
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        long cast = Sql.Select(Sql.Cast(target: Sql.Value(Read(5L, "cast-witness")), value: Read(7, "cast-value")))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        long coerce = Sql.Select(Sql.Coerce(value: Read(8L, "coerce-value"), target: Sql.Value(Read(9L, "coerce-witness"))))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        int? lifted = Sql.Select(Sql.Coerce<int,int?>(Read(10, "implicit"))).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (cast != 7 || coerce != 8 || lifted != 10 || slots != (limit == 32766 ? 0 : 5) ||
            string.Join(",", Events) != "cast-witness,cast-value,coerce-value,coerce-witness,implicit")
            throw new Exception("Cast source capture or unused type-witness evaluation changed.");
        Events.Clear();
        try
        {
            _ = Sql.Select(Sql.Cast(target: Sql.Value(FailWitness()), value: Read(0, "unreached")))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
            throw new Exception("The type witness must throw before the raw input runs.");
        }
        catch (ArithmeticException) when (string.Join(",", Events) == "witness") { }
        static long FailWitness()
        {
            Events.Add("witness");
            throw new ArithmeticException();
        }
    }

    private static void CheckStagedCases(SqliteConnection db, SqliteServices services, int limit)
    {
        Events.Clear();
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        var simple = Sql.Select(Sql.Case().Value(Read(5, "input"), SqlTypes.Int32).When(result: Read(21L, "result"),
            match: Read(5, "match"), type: SqlTypes.Int64).When(7, Sql.Value(Read(8L, "later"))).Else(Read(13L, "else")))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var searched = Sql.Select(Sql.Case().When(Sql.Unknown(), Sql.Value(Read(14, "ignored")))
            .When(Sql.True(), Read(19, "chosen")).End()).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var empty = Sql.Select(Sql.Case().When(Sql.True(), Sql.Select(Sql.Value(Read(9, "empty"))).Where(Sql.False())).End())
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (simple != 21L || searched != 19 || empty is not null || slots != (limit == 32766 ? 0 : 9) ||
            string.Join(",", Events) != "input,result,match,later,else,ignored,chosen,empty")
            throw new Exception("Staged CASE changed value/result pairing, NULL subquery results, capture count or C# source order.");
    }

    private static int ReadNestedCte(OrmSession session)
    {
        var definition = Sql.Name("outer_cte").Fields("one", "two").As(
            Sql.WithRecursive("prior", "seed").As(Sql.Select(Sql.Literal(9))).SelectDistinct(Sql.Literal(7), Sql.Literal(-41)));
        var rows = definition.As("output");
        return Sql.Select(rows.Column("two", SqlTypes.Int32)).From(rows).With(definition).Single(session);
    }

    private static int ReadRetainedAsterisk(OrmSession session)
    {
        long before = Table.Define(Sql.Name("before")).Id.Value;
        var table = Table.Define(Sql.Name("items"));
        var first = table.Column("first", SqlTypes.Int32);
        var second = table.Column("second", SqlTypes.Int32);
        var star = table.Asterisk(first, second);
        int count = Sql.Select(Sql.Literal(star.Except("first").Fields.Length)).Single(session);
        long after = Table.Define(Sql.Name("after")).Id.Value;
        if (after - before != 2) throw new InvalidOperationException("The retained table initializer did not allocate its original relation ID.");
        return count;
    }

    private static int ReadCoercedCte(OrmSession session)
    {
        var definition = Sql.Name("coerced").Fields("first", "second").As(
            Sql.Select(Sql.Literal(98), Sql.Literal(16))
                .Coerce(Sql.Literal(9).As("logicalFirst"), Sql.Literal(18).As("logicalSecond")));
        var rows = definition.As("result");
        return Sql.Select(rows.Column("second", SqlTypes.Int32)).From(rows).With(definition).Single(session);
    }

    private static int ReadCte(OrmSession session)
    {
        var definition = Sql.Name("read_cte").Fields("one", "two").AsMaterialized(Sql.Select(Sql.Literal(11), Sql.Literal(39)));
        var rows = definition.As("r");
        return Sql.Select(rows.Column("two", SqlTypes.Int32)).From(rows).With(definition).Single(session);
    }

    private static void CheckInspectedTypes(SqliteConnection db, SqliteServices services, int limit)
    {
        Events.Clear();
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        var length = Sql.Select(Sql.Literal(SqlTypes.Text.Length(19).Length()))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "length")), services));
        var scale = Sql.Select(Sql.Literal(SqlTypes.Decimal.Precision(scale: 4, precision: 10).Scale(3).Scale(2).Scale()))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "scale")), services));
        var nullable = Sql.Select(Sql.Literal(SqlTypes.NullableInt32.Nullable()))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(Read(limit, "nullable")), services));
        long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (length != 19 || scale != 2 || !nullable || slots != 0 || string.Join(",", Events) != "length,scale,nullable")
            throw new Exception("Known SQL type inspections changed the literal, facets or session evaluation.");
    }

    private static void CheckConditionalFunctions(SqliteConnection db, SqliteServices services, int limit)
    {
        Events.Clear();
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        var choice = Sql.Select(Sql.If(ifFalse: Read(5, "else"), ifTrue: Sql.Value(Read(7, "then")), condition: Sql.Unknown()))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var present = Sql.Select(Sql.Nvl2(ifNull: Read(6, "missing"), value: Sql.Value(Read((int?)null, "subject")),
            ifPresent: Sql.Value(Read(8, "present")))).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var coalesced = Sql.Select(Sql.IsNull(type: SqlTypes.NullableInt32, fallback: Read((int?)9, "second"), value: Read((int?)null, "first")))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var equal = Sql.Select(Sql.NullIf(Read(3, "compare"), Sql.Value(Read(3, "other"))))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (choice != 5 || present != 6 || coalesced != 9 || equal is not null || slots != (limit == 32766 ? 0 : 9) ||
            string.Join(",", Events) != "else,then,missing,subject,present,second,first,compare,other")
            throw new Exception("Conditional or null-function capture changed the branch value, null result or source ordering.");
    }

    private static void CheckQuantifiedPatterns(SqliteConnection db, SqliteServices services, int limit)
    {
        Events.Clear();
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        var any = Sql.Select(Sql.Field(Sql.Value(Read("abc", "value"), SqlTypes.Text).Like(
            Sql.Any(Sql.Select(Sql.Value(Read("a%", "query"), SqlTypes.Text))))))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var empty = Sql.Select(Sql.Field(Sql.Value(Read("abc", "left"), SqlTypes.Text).NotLike(
            Sql.All(Sql.Select(Sql.Value(Read("a%", "empty"), SqlTypes.Text)).Where(Sql.False())))))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var replaced = Sql.Select(Sql.Field(Sql.Value(Read("a_b", "subject"), SqlTypes.Text).Like(Read("wrong", "discarded"))
            .WithPattern(Sql.Escape(Sql.Value(Read("a_b", "exact"), SqlTypes.Text), '!')).WithPatternEscape('!')))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var literal = Sql.Select(Sql.Literal(Sql.Escape("a_b%!", '!'), SqlTypes.Text))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (any != true || empty != true || replaced != true || literal != "a!_b!%!!" || slots != (limit == 32766 ? 0 : 7) ||
            string.Join(",", Events) != "value,query,left,empty,subject,discarded,exact")
            throw new Exception("Quantified pattern, erased field, structural escaping or source capture changed.");
    }

    private static void CheckTextPatterns(SqliteConnection db, SqliteServices services, int limit)
    {
        Events.Clear();
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        var escaped = Sql.Select(Sql.Field(TextFields.Like(escape: '!', right: Read("A!_%", "pattern"),
            value: Sql.Value(Read("A_bc", "text"), SqlTypes.Text)))).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var negated = Sql.Select(Sql.Field(Sql.Value(Read("abc", "left"), SqlTypes.Text).NotContains(
            Sql.Value(Read("bc", "right"), SqlTypes.Text)))).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var unknown = Sql.Select(Sql.Field(TextFields.LikeNullable(Sql.Value<string?>(Read<string?>(null, "null")),
            Read("%", "any"), '!'))).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (escaped != true || negated != false || unknown is not null || slots != (limit == 32766 ? 0 : 6) ||
            string.Join(",", Events) != "pattern,text,left,right,null,any")
            throw new Exception("Pattern evaluation changed the escape, null result, source evaluation or raw capture.");
    }

    private static void CheckCastModel(SqliteConnection db, SqliteServices services, int limit)
    {
        Events.Clear();
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        var changed = Sql.Select(CastModel.WithCastField(replacement: Sql.Value(Read(11, "replacement")),
            expression: Sql.Value(Read(7, "original")).Cast(SqlTypes.Int64)))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var source = Sql.Select(Sql.Value(Read(3, "field")).Cast(SqlTypes.Int64).GetCastField().AsField(SqlTypes.Int32))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var retargeted = Sql.Select(Sql.Value(Read(5, "type")).Cast(SqlTypes.Int64).WithCastType(SqlTypes.Int16))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        var descriptor = Sql.Select(Sql.Cast(target: Sql.Value(Read(2, "descriptor")).Cast(SqlTypes.Int64).GetCastType(),
            value: Sql.Value(Read(13, "value")))).First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (changed != 11 || source != 3 || retargeted != 5 || descriptor != 13 ||
            slots != (limit == 32766 ? 0 : 6) || string.Join(",", Events) != "replacement,original,field,type,descriptor,value")
            throw new Exception("A cast model operation changed the captured source, result descriptor or evaluation order.");
    }

    private static void CheckConvertedRecord(SqliteConnection db, SqliteServices services, int limit)
    {
        var row = ConvertedPredicateRow(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        Events.Clear();
        long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
        var match = Sql.Select(Sql.Field(Sql.Condition(Read(row, "record"),
            Sql.Value(Read(3L, "a")).Cast(SqlTypes.Int32), Sql.Value(Read(4L, "b")).Cast(SqlTypes.Int16))))
            .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
        long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
        if (match != true || slots != (limit == 32766 ? 0 : 4) || string.Join(",", Events) != "record,a,b")
            throw new Exception("The compiled record predicate did not preserve the two checked cast representations.");
        try
        {
            _ = Sql.Select(Sql.Field(Sql.Condition(row, Sql.Literal(3), Sql.Literal(4L).Cast(SqlTypes.Int16))))
                .First(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
            throw new Exception("A required checked record representation must reject an unconverted source field.");
        }
        catch (KordaOrmException e) when (e.Code == "KORM-TYPE-003" && e.ExpressionPath == "Condition.RecordColumn") { }
    }

    private static int FrozenInsertNamed(OrmSession session, long key)
    {
        var table = Table.Define(Sql.Name("frozen_writes"));
        var id = table.Column("id", SqlTypes.Int32);
        var tag = table.Column("tag", SqlTypes.Text);
        return Sql.InsertInto(table).Columns(id, tag)
            .Values(v2: Read("first", "tag"), v1: checked((int)Read(key, "key")))
            .Execute(Read(session, "session"));
    }

    private static int FrozenInsertRecords(OrmSession session)
    {
        var table = Table.Define(Sql.Name("frozen_writes"));
        var id = table.Column("id", SqlTypes.Int32);
        var tag = table.Column("tag", SqlTypes.Text);
        return Sql.InsertInto(table).Columns(id, tag)
            .ValuesOfRecords((IEnumerable<Row<int,string>>)new[]
            {
                new Row<int,string>(Read(2,"key2"),Read("second","tag2")),
                new Row<int,string>(Read(3,"key3"),Read("third","tag3"))
            }).Execute(Read(session, "session"));
    }

    private static string? ConditionalFieldList(OrmSession session, long index) =>
        Sql.Select(Sql.ChooseReference(Sql.Value(checked((int)Read(index, "index"))),
            Sql.Coalesce(rest: new[] { Sql.Value<string?>(Read("tail", "tail")) },
                second: Sql.Value<string?>(Read("second", "second")), first: Sql.Value<string?>(Read<string?>(null, "first"))),
            Sql.DecodeReference(Sql.Value(2), Sql.One(), Sql.Value("one", SqlTypes.Text),
                new IField[] { Sql.Two(), Sql.Value(Read("two", "other"), SqlTypes.Text) }))).First(Read(session, "session"));

    private static int? EmptyChoices(OrmSession session, long index) =>
        Sql.Select(Sql.Choose<int, int?>(Sql.Value(checked((int)Read(index, "index"))), SqlTypes.NullableInt32)).First(Read(session, "session"));

    private static IAsyncEnumerable<int> StreamRows(OrmSession session, int value, CancellationToken token) =>
        Sql.Select(Sql.Value(Read(value, "value"), SqlTypes.Int32))
            .StreamAsync(Read(session, "session"), Read(token, "token"));

    private static IAsyncEnumerable<int> BoundStreamRows(OrmSession session, int limit, int value, CancellationToken token)
    {
        var n = Sql.Param("input", SqlTypes.Int32);
        return SqlRenderer.Render(Sql.Select(Sql.Value(n)), SqliteProfile.Create(Read(limit, "profile")))
            .Bind(EntryValues(n, value, false)).StreamAsync(Read(session, "session"), Read(token, "token"));
    }

    private static ExecutionCommand BoundEntryRow(int limit, int value, bool missing, CommandOptions options, CompiledMapping<int> mapping)
    {
        var n = Sql.Param("input", SqlTypes.Int32);
        return SqlRenderer.Render(Sql.Select(Sql.Value(n)), SqliteProfile.Create(Read(limit, "profile")))
            .Bind(EntryValues(n, value, missing)).AsCommand(mapping: Read(mapping, "mapping"), options: Read(options, "options"));
    }

    private static ExecutionCommand CombinedEntryRow(int limit, int value, bool missing, CommandOptions options, CompiledMapping<int> mapping)
    {
        var n = Sql.Param("input", SqlTypes.Int32);
        return SqlRenderer.RenderAndBind(Sql.Select(Sql.Value(n)), SqliteProfile.Create(Read(limit, "profile")),
            EntryValues(n, value, missing)).AsCommand(mapping: Read(mapping, "mapping"), options: Read(options, "options"));
    }

    private static ExecutionCommand BoundEntryMutation(int limit, int value, bool missing, CommandOptions options)
    {
        var table = Table.Define(Sql.Name("entry_transfer"));
        var field = table.Column("v", SqlTypes.Int32);
        var n = Sql.Param("input", SqlTypes.Int32);
        return SqlRenderer.RenderAndBind(Sql.Update(table).Set(field, n).AllRows(), SqliteProfile.Create(Read(limit, "profile")),
            EntryValues(n, value, missing)).AsCommand(Read(options, "options"));
    }

    private static async Task<int> AwaitCapture(OrmSession session, Task<int> gate) =>
        Sql.Select(Sql.Value(await SuspendedValue(gate), SqlTypes.Int32)).Single(Read(session, "session"));

    private static int CustomCapture(OrmSession session, Func<int, int> copy) =>
        Sql.Select(Sql.Value(Read(7, "value"), SqlTypes.Define<int>(SqlTypes.Int32.Descriptor, copy)))
            .Limit(Read(1, "limit")).Single(Read(session, "session"));

    private static string RequiredPolicy(OrmSession session, string value, Func<string, string> copy) =>
        Sql.Select(Sql.Value(Read(value, "value"), SqlTypes.Define<string>(SqlTypes.Text.Descriptor, copy)))
            .Single(Read(session, "session"));

    private static TimeSpan MissingTimePolicy(OrmSession session) =>
        Sql.Select(Sql.Value(Read(TimeSpan.FromSeconds(1), "value"), SqlTypes.Define<TimeSpan>(SqlTypes.DayToSecond.Descriptor)))
            .Single(Read(session, "session"));

    private static byte[] OwnedBinary(OrmSession session, byte[] input, Func<byte[], byte[]> copy) =>
        Sql.Select(Sql.Value(Read(input, "value"), SqlTypes.Define<byte[]>(SqlTypes.Binary.Descriptor, copy)))
            .Single(AfterBinary(input, session));

    private static int DefaultToken(OrmSession session) =>
        Sql.Select(Sql.Value(Read(7, "value"), SqlTypes.Int32)).First(Read(session, "session"));

    private static int CrossedToken(OrmSession session) =>
        Sql.Select(Sql.Value(Read(7, "value"), SqlTypes.Int32)).First(Read(session, "session"));

    private static int WriterFault(OrmSession session)
    {
        var table = Table.Define(Sql.Name("writer_fault"));
        return Sql.InsertInto(table).Columns(table.Column("v", SqlTypes.Int32)).Values(Read(7, "value")).Execute(Read(session, "session"));
    }

    private static int IntegrityQuery(OrmSession session) =>
        Sql.Select(Sql.Value(Read(7, "value"), SqlTypes.Int32)).First(Read(session, "session"));

    private static int IntegrityMutation(OrmSession session)
    {
        var target = Table.Define(Sql.Name("integrity_target"));
        return Sql.InsertInto(target).Columns(target.Column("id", SqlTypes.Int32)).Values(Read(7, "value")).Execute(Read(session, "session"));
    }

    private static void CheckCorruptDispatch(SqliteConnection connection, OrmSession session)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE integrity_target (id INTEGER NOT NULL)";
        command.ExecuteNonQuery();
        foreach (Func<OrmSession, int> execute in new Func<OrmSession, int>[] { IntegrityQuery, IntegrityMutation })
        {
            Events.Clear();
            try
            {
                _ = execute(session);
                throw new InvalidOperationException("A corrupted dispatch executed or replayed an ordinary query.");
            }
            catch (TypeInitializationException error) when (error.InnerException is KordaOrmException
                { Code: "ORMPC022", Operation: "CompiledDispatch" }) { }
            if (string.Join(",", Events) != "value,session")
                throw new InvalidOperationException("Corrupt dispatch changed caller evaluation: " + string.Join(",", Events));
        }
        command.CommandText = "SELECT count(*) FROM integrity_target";
        if ((long)command.ExecuteScalar()! != 0) throw new InvalidOperationException("Corrupt dispatch wrote a row.");
    }

    public static void Main()
    {
        if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Expected Native AOT.");
        CompiledDispatchMetrics.RecordHit();
        CompiledDispatchMetrics.RecordProfileMiss();
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1024; i++)
        {
            CompiledDispatchMetrics.RecordHit();
            CompiledDispatchMetrics.RecordProfileMiss();
        }
        if (GC.GetAllocatedBytesForCurrentThread() != allocated)
            throw new InvalidOperationException("Unobserved dispatch metrics allocated managed memory.");
        CheckStreamLifetime();
        CheckFactoryFaults();
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        foreach (int limit in new[] { 32766, 41 })
        {
            var services = new SqliteServices(SqliteProfile.Create(limit), SqliteServices.DefaultCodecs);
            if (limit == 32766) CheckCorruptDispatch(connection, OrmSession.Borrow(connection, SqliteProfile.Create(limit), services));
            CheckExplicitDispatch(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services), limit);
            CheckBoundEntries(connection, OrmSession.Borrow(connection, SqliteProfile.Create(limit), services), limit);
            CheckExplicitValidation(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services), limit);
            CheckSnapshotPolicies(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services));
            CheckFrozenWrites(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services), connection, limit == 32766);
            CheckCaptureSequencing(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services), limit);
            CheckConditionalFieldList(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services));
            CheckScalarComparisons(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services), limit == 32766);
            foreach (double? value in new double?[] { Math.BitIncrement(1d), null })
            {
                Events.Clear();
                if (ExplicitNullableDouble(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services), limit, value) != value ||
                    string.Join(",", Events) != "profile,snapshot,session") throw new Exception("Explicit nullable double lost its value or binding order.");
            }
            CheckLiftedNumbers(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services), limit == 32766);
            CheckReplacedSearch(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services), limit == 32766);
            CheckNumericAggregates(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services), limit == 32766);
            CheckTemporalScalars(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services), limit == 32766);
            CheckBinarySnapshots(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services), limit == 32766);
            CheckBoundRows(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services), limit);
            CheckExplicitTypes(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services), limit);
            CheckBinding(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services), limit);
            CheckLocalQueries(connection, services, limit, original: true);
            CheckLocalQueries(connection, services, limit, original: false);
            CheckTypedValues(connection, services, limit);
            CheckTextFunctions(connection, services, limit);
            CheckTextMeasures(connection, services, limit, original: true);
            CheckTextMeasures(connection, services, limit, original: false);
            CheckRawText(connection, services, limit, original: true);
            CheckRawText(connection, services, limit, original: false);
            CheckConditional(connection, services, limit, original: true);
            CheckConditional(connection, services, limit, original: false);
            CheckStructuralLiterals(connection, services, limit);
            CheckExpressions(connection, services, limit);
            CheckSmallIntegers(connection, services, limit);
            CheckBigIntegers(connection, services, limit);
            CheckBooleanRows(connection, services, limit);
            CheckConditionFold(connection, services, limit);
            CheckConditionModel(connection, services, limit);
            CheckSubqueryPredicates(connection, services, limit);
            CheckFragmentPredicate(connection, services, limit);
            CheckConditionMap(connection, services, limit);
            CheckRecordPredicate(connection, services, limit);
            CheckScalarConversions(connection, services, limit);
            CheckConversionOperands(connection, services, limit);
            CheckStagedCases(connection, services, limit);
            CheckInspectedTypes(connection, services, limit);
            if (ReadRetainedAsterisk(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services)) != 1)
                throw new InvalidOperationException("The declared asterisk lost its physical exclusion.");
            if (ReadCoercedCte(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services)) != 16)
                throw new Exception("Result coercion replaced the source column expression with its logical target.");
            if (ReadNestedCte(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services)) != -41)
                throw new Exception("A nested WITH changed its result on a compiled hit or ordinary replay.");
            if (ReadCte(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services)) != 39)
                throw new Exception("The second declared CTE column did not come from the original SELECT.");
            var quoted = Sql.Select(Sql.Literal((int)Sql.Name("abc").Append(Sql.UnquotedName("def")).Quoted()))
                .Single(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services));
            var segment = Sql.Select(Sql.Literal(Sql.Name("a.b", "表", "tail").Qualifier()!.Last(), SqlTypes.Text))
                .Single(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services));
            var declared = Sql.Select(Sql.Literal(Sql.Catalog("a").WithSchemas(Sql.Schema("b")).GetSchema("b")!
                .GetCatalog()!.GetName(), SqlTypes.Text)).Single(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services));
            if (declared != "a") throw new Exception("The registered schema lost its enclosing catalog.");
            if (quoted != (int)SqlNameQuoting.Mixed || segment != "表") throw new Exception("SQL identifier metadata changed.");
            CheckConditionalFunctions(connection, services, limit);
            CheckQuantifiedPatterns(connection, services, limit);
            CheckTextPatterns(connection, services, limit);
            CheckCastModel(connection, services, limit);
            CheckConvertedRecord(connection, services, limit);
            CheckAppendedConditions(connection, services, limit);
            CheckFilters(connection, services, limit, original: true);
            CheckFilters(connection, services, limit, original: false);
            CheckAsync(connection, services, limit, original: true);
            CheckAsync(connection, services, limit, original: false);
            Events.Clear();
#line 111 "Program.cs"
            Equal(Sql.Select(Sql.One())
                .First(OrmSession.Borrow(services: Read(services, "services"),
                    connection: Read(connection, "connection"), profile: SqliteProfile.Create(Read(limit, "profile")))));
#line default
            if (string.Join(",", Events) != "services,connection,profile")
                throw new InvalidOperationException("Changed session construction order.");
            Events.Clear();
            int expected = limit + 7;
            int captured = Sql.Select(Sql.Value(type: SqlTypes.Int32, value: checked((int)Read((long)expected, "value"))))
                .First(OrmSession.Borrow(connection: Read(connection, "connection"),
                    profile: SqliteProfile.Create(Read(limit, "profile")), services: Read(services, "services")));
            if (captured != expected || string.Join(",", Events) != "value,connection,profile,services")
                throw new InvalidOperationException("Changed parameter value or capture/session evaluation order.");
            Events.Clear();
            long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            int reversed = StaticCall(connection, services, limit, expected);
            long after = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            if ((after - before == 1) != (limit == 32766) || reversed != expected || string.Join(",", Events) != "connection,profile,services,value")
                throw new InvalidOperationException("A named static terminal moved its session after query capture.");
            Events.Clear();
            try { StaticCall(connection, services, limit, long.MaxValue); throw new Exception("Lost checked overflow."); }
            catch (OverflowException) { }
            if (string.Join(",", Events) != "connection,profile,services,value")
                throw new InvalidOperationException("Overflow changed the ordering of already-evaluated session arguments.");
            Events.Clear();
            try { StaticCall(connection, services, 0, expected); throw new Exception("Invalid profile accepted."); }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-003") { }
            if (string.Join(",", Events) != "connection,profile")
                throw new InvalidOperationException("A throwing static session evaluated the capture or later inputs.");
            Events.Clear();
            int one = QueryExecutionExtensions.First(Sql.Select(Sql.One()), OrmSession.Borrow(
                Read(connection, "connection"), SqliteProfile.Create(limit), services));
            if (one != 1 || string.Join(",", Events) != "connection")
                throw new InvalidOperationException("The positional static terminal changed its inputs.");
            foreach (bool owned in new[] { false, true })
            {
                using var db = new SqliteConnection("Data Source=:memory:");
                db.Open();
                Events.Clear();
                before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
                int actual = owned ? LocalOwn(db, services, limit, expected) : LocalBorrow(db, services, limit, expected);
                after = Sql.Param("probe", SqlTypes.Int32).Id.Value;
                if (actual != expected || (after - before == 1) != (limit == 32766) ||
                    string.Join(",", Events) != "factory,connection,services,value" ||
                    (db.State == System.Data.ConnectionState.Closed) != owned)
                    throw new Exception("A local session changed construction effects, ownership, route or row.");
            }
            Events.Clear();
            before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            int expectedSlots = HasCallerSessionGuard && limit == 32766 ? 1 : 2;
            if (Unknown(OrmSession.Borrow(connection, SqliteProfile.Create(limit), services), expected) != expected ||
                Sql.Param("probe", SqlTypes.Int32).Id.Value - before != expectedSlots || string.Join(",", Events) != "value,session")
                throw new Exception("Caller session dispatch changed the route or the evaluation order.");
            var incoming = OrmSession.Borrow(connection, SqliteProfile.Create(limit), services);
            var canceled = new CancellationToken(canceled: true);
            Events.Clear();
            try { _ = UnknownAsync(incoming, expected, canceled); throw new Exception("Missing cancellation on caller session."); }
            catch (OperationCanceledException e) when (e.CancellationToken == canceled) { }
            before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            if (UnknownAsync(incoming, expected, default).GetAwaiter().GetResult() != expected ||
                Sql.Param("probe", SqlTypes.Int32).Id.Value - before != expectedSlots ||
                string.Join(",", Events) != "value,session,token,value,session,token")
                throw new Exception("A caller-owned session changed its route or could not be reused after cancellation.");
            // Both terminal routes validate null and disposal before cancellation.
            var disposed = OrmSession.Borrow(connection, SqliteProfile.Create(limit), services);
            disposed.DisposeAsync().GetAwaiter().GetResult();
            try { _ = UnknownAsync(disposed, expected, canceled); throw new Exception("Disposed session accepted."); }
            catch (ObjectDisposedException) { }
            try { _ = UnknownAsync(null!, expected, canceled); throw new Exception("Null session accepted."); }
            catch (ArgumentNullException e) when (e.ParamName == "session") { }
            var actualProfile = SqliteProfile.Create(limit);
            var metadata = new SqlProfile(actualProfile.Family, actualProfile.MinimumVersion, actualProfile.MaximumExclusive,
                actualProfile.Placeholders, actualProfile.Settings);
            var noRules = OrmSession.Borrow(connection, metadata, services);
            try { _ = Unknown(noRules, expected); throw new Exception("A metadata-only session used a compiled template."); }
            catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001") { }
            for (int endpoint = 0; endpoint < 3; endpoint++)
            {
                Events.Clear();
                before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
                int result = Cardinality(endpoint, connection, services, limit, expected);
                after = Sql.Param("probe", SqlTypes.Int32).Id.Value;
                if (result != expected || (after - before == 1) != (limit == 32766) || string.Join(",", Events) != "value,profile")
                    throw new InvalidOperationException($"Wrong result, route or argument order for scalar cardinality {endpoint}.");
                Events.Clear();
                try { Cardinality(endpoint, connection, services, limit, long.MaxValue); throw new Exception("Lost conversion."); }
                catch (OverflowException) { }
                if (string.Join(",", Events) != "value") throw new Exception("The session ran after capture overflow.");
            }
        }
        Console.WriteLine("Native compiled hit and runtime profile miss returned 1 with original caller information.");
    }
    private static ParameterValues BindInput(Param<int> slot, int mode)
    {
        Events.Add("values");
        return mode switch { 0 => ParameterValues.Empty.With(slot, Read(37, "snapshot")),
            1 => ParameterValues.Empty, _ => null! };
    }

    private static long ExplicitInt64(OrmSession session, int limit, long input)
    {
        var handle = Sql.Param("input", SqlTypes.Int64);
        return SqlRenderer.Render(Sql.Select(Sql.Value(handle)), SqliteProfile.Create(Read(limit, "profile")))
            .Bind(ParameterValues.Empty.With(handle, Read(input, "snapshot"))).First(Read(session, "session"));
    }

    private static string ExplicitText(OrmSession session, int limit, string input)
    {
        var handle = Sql.Param("input", SqlTypes.Text);
        return SqlRenderer.Render(Sql.Select(Sql.Value(handle)), SqliteProfile.Create(Read(limit, "profile")))
            .Bind(ParameterValues.Empty.With(handle, Read(input, "snapshot"))).First(Read(session, "session"));
    }

    private static bool ExplicitBoolean(OrmSession session, int limit, bool input)
    {
        var handle = Sql.Param("input", SqlTypes.Boolean);
        return SqlRenderer.Render(Sql.Select(Sql.Value(handle)), SqliteProfile.Create(Read(limit, "profile")))
            .Bind(ParameterValues.Empty.With(handle, Read(input, "snapshot"))).First(Read(session, "session"));
    }

    private static decimal ExplicitDecimal(OrmSession session, int limit, decimal input)
    {
        var handle = Sql.Param("input", SqlTypes.Decimal);
        return SqlRenderer.Render(Sql.Select(Sql.Value(handle)), SqliteProfile.Create(Read(limit, "profile")))
            .Bind(ParameterValues.Empty.With(handle, Read(input, "snapshot"))).First(Read(session, "session"));
    }

    private static double ExplicitFloat64(OrmSession session, int limit, double input)
    {
        var handle = Sql.Param("input", SqlTypes.Float64);
        return SqlRenderer.Render(Sql.Select(Sql.Value(handle)), SqliteProfile.Create(Read(limit, "profile")))
            .Bind(ParameterValues.Empty.With(handle, Read(input, "snapshot"))).First(Read(session, "session"));
    }

    private static double? ExplicitNullableDouble(OrmSession session, int limit, double? input)
    {
        var handle = Sql.Param("input", SqlTypes.NullableFloat64);
        return SqlRenderer.Render(Sql.Select(Sql.Value(handle)), SqliteProfile.Create(Read(limit, "profile")))
            .Bind(ParameterValues.Empty.With(handle, Read(input, "snapshot"))).First(Read(session, "session"));
    }

    private static int BoundRows(OrmSession session, int limit, int kind)
    {
        var slot = Sql.Param("bound", SqlTypes.Int32);
        return kind switch
        {
            0 => SqlRenderer.Render(Sql.Select(Sql.Value(slot)), SqliteProfile.Create(Read(limit, "profile")))
                .Bind(ParameterValues.Empty.With(slot, Read(17, "snapshot"))).First(Read(session, "session")),
            1 => SqlRenderer.Render(Sql.Select(Sql.Value(slot)), SqliteProfile.Create(Read(limit, "profile")))
                .Bind(ParameterValues.Empty.With(slot, Read(17, "snapshot"))).FirstOrDefault(Read(session, "session")),
            2 => SqlRenderer.Render(Sql.Select(Sql.Value(slot)), SqliteProfile.Create(Read(limit, "profile")))
                .Bind(ParameterValues.Empty.With(slot, Read(17, "snapshot"))).Single(Read(session, "session")),
            3 => SqlRenderer.Render(Sql.Select(Sql.Value(slot)), SqliteProfile.Create(Read(limit, "profile")))
                .Bind(ParameterValues.Empty.With(slot, Read(17, "snapshot"))).SingleOrDefault(Read(session, "session")),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }

    private static Task<int> BoundAsyncRows(OrmSession session, int limit, int kind, CancellationToken token)
    {
        var slot = Sql.Param("bound", SqlTypes.Int32);
        return kind switch
        {
            0 => SqlRenderer.Render(Sql.Select(Sql.Value(slot)), SqliteProfile.Create(Read(limit, "profile")))
                .Bind(ParameterValues.Empty.With(slot, Read(17, "snapshot"))).FirstAsync(Read(session, "session"), Read(token, "token")),
            1 => SqlRenderer.Render(Sql.Select(Sql.Value(slot)), SqliteProfile.Create(Read(limit, "profile")))
                .Bind(ParameterValues.Empty.With(slot, Read(17, "snapshot"))).FirstOrDefaultAsync(Read(session, "session"), Read(token, "token")),
            2 => SqlRenderer.Render(Sql.Select(Sql.Value(slot)), SqliteProfile.Create(Read(limit, "profile")))
                .Bind(ParameterValues.Empty.With(slot, Read(17, "snapshot"))).SingleAsync(Read(session, "session"), Read(token, "token")),
            3 => SqlRenderer.Render(Sql.Select(Sql.Value(slot)), SqliteProfile.Create(Read(limit, "profile")))
                .Bind(ParameterValues.Empty.With(slot, Read(17, "snapshot"))).SingleOrDefaultAsync(Read(session, "session"), Read(token, "token")),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }

    private static string? BoundDefaultText(OrmSession session, int limit)
    {
        var slot = Sql.Param("text", SqlTypes.Text);
        return SqlRenderer.Render(Sql.Select(Sql.Value(slot)), SqliteProfile.Create(limit))
            .Bind(ParameterValues.Empty.With(slot, "hello")).SingleOrDefault(session);
    }

    private static Task<string?> BoundDefaultTextAsync(OrmSession session, int limit)
    {
        var slot = Sql.Param("text", SqlTypes.Text);
        return SqlRenderer.Render(Sql.Select(Sql.Value(slot)), SqliteProfile.Create(limit))
            .Bind(ParameterValues.Empty.With(slot, "optional")).SingleOrDefaultAsync(session);
    }

    private static void CheckBoundRows(OrmSession session, int limit)
    {
        for (int kind = 0; kind < 4; kind++)
        {
            foreach (bool original in new[] { true, false })
            {
                Events.Clear();
                int row = original ? OriginalBoundRows(session, limit, kind) : BoundRows(session, limit, kind);
                if (row != 17 || string.Join(',', Events) != "profile,snapshot,session")
                    throw new Exception("The synchronous bound terminal changed its result or argument order.");
                Events.Clear();
                var result = original ? OriginalBoundAsyncRows(session, limit, kind, default) : BoundAsyncRows(session, limit, kind, default);
                if (result.GetAwaiter().GetResult() != 17 || string.Join(',', Events) != "profile,snapshot,session,token")
                    throw new Exception("The asynchronous bound terminal changed its result or argument order.");
                Events.Clear();
                var canceled = new CancellationToken(canceled: true);
                try
                {
                    _ = original ? OriginalBoundAsyncRows(session, limit, kind, canceled) : BoundAsyncRows(session, limit, kind, canceled);
                    throw new Exception("The pre-canceled bound call returned a task.");
                }
                catch (OperationCanceledException error) when (error.CancellationToken == canceled) { }
                if (string.Join(',', Events) != "profile,snapshot,session,token")
                    throw new Exception("The canceled bound call reordered its inputs.");
            }
        }
        if (BoundDefaultText(session, limit) != "hello" || BoundDefaultTextAsync(session, limit).GetAwaiter().GetResult() != "optional")
            throw new Exception("Nullable reference result or optional cancellation token changed.");
    }

    private static void CheckExplicitDispatch(OrmSession session, int limit)
    {
        var dispositions = new List<string>();
        using var listener = new System.Diagnostics.Metrics.MeterListener();
        listener.InstrumentPublished = (instrument, observer) =>
        {
            if (instrument.Meter.Name == "Korda.Orm" && instrument.Name == "korda.orm.precompile.dispatches")
                observer.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<long>((_, amount, tags, _) =>
        {
            foreach (var tag in tags)
                if (tag.Key == "korda.orm.precompile.disposition" && tag.Value is string disposition && amount == 1)
                    dispositions.Add(disposition);
        });
        listener.Start();
        string expected = limit == 32766 ? "CompiledHit" : "RuntimeProfileMiss";
        if (ExplicitInt64(session, limit, 37) != 37 || dispositions.Count != 1 || dispositions[0] != expected)
            throw new Exception("Explicit scalar dispatch changed its value or decision count: " + string.Join(",", dispositions));
        dispositions.Clear();
        if (FrozenExplicitList(session, limit, x => x, list => ParameterValues.Empty.WithList(list, new[] { 1, 7 })) != true ||
            dispositions.Count != 1 || dispositions[0] != expected)
            throw new Exception("Explicit list dispatch changed its membership result or decision count: " + string.Join(",", dispositions));
    }

    private static void CheckExplicitTypes(OrmSession session, int limit)
    {
        void Check<T>(Func<T> read, T expected)
        {
            Events.Clear();
            T value = read();
            if (!EqualityComparer<T>.Default.Equals(value, expected) || string.Join(",", Events) != "profile,snapshot,session")
                throw new Exception("Explicit parameter changed value or evaluation order: " + typeof(T));
        }
        Check(() => ExplicitInt64(session, limit, 4_294_967_307L), 4_294_967_307L);
        Check(() => ExplicitText(session, limit, "éß"), "éß");
        Check(() => ExplicitBoolean(session, limit, true), true);
        Check(() => ExplicitDecimal(session, limit, 19.625m), 19.625m);
        Check(() => ExplicitFloat64(session, limit, -19.625d), -19.625d);
    }

    private static bool? ReplayFrozenChoice(OrmSession session, bool missing) =>
        Sql.Select(Sql.Field(CompiledSqlValues.NotIn(Sql.One(), Read(missing, "choice")
            ? default(ImmutableArray<CapturedParameter<int>>) : ImmutableArray<CapturedParameter<int>>.Empty))).Single(Read(session, "session"));

    private static bool? ReplayFrozenItem(OrmSession session, bool missing, Func<CapturedParameter<int>> token) =>
        Sql.Select(Sql.Field(CompiledSqlValues.In(Sql.One(), Read(!missing, "choice")
            ? [token()] : default(ImmutableArray<CapturedParameter<int>>)))).Single(Read(session, "session"));

    private static int DistinctExplicitScalars(OrmSession session, int limit, Func<int,int> copyLeft, Func<int,int> copyRight,
        Func<Param<int>, Param<int>, ParameterValues> values)
    {
        var left = Sql.Param("same", SqlTypes.Define<int>(SqlTypes.Int32.Descriptor, copyLeft));
        var right = Sql.Param("same", SqlTypes.Define<int>(SqlTypes.Int32.Descriptor, copyRight));
        return SqlRenderer.Render(Sql.Select(Sql.BitXor(Sql.Value(left), Sql.Value(right))), SqliteProfile.Create(limit))
            .Bind(values(left, right)).First(Read(session, "session"));
    }

    private static int FrozenExplicitScalar(OrmSession session, int limit, Func<int, int> copy, Func<Param<int>, ParameterValues> values)
    {
        var slot = Sql.Param("explicit_scalar", SqlTypes.Define<int>(SqlTypes.Int32.Descriptor, copy));
        return SqlRenderer.Render(Sql.Select(Sql.Value(slot)), SqliteProfile.Create(limit)).Bind(values(slot)).First(Read(session, "session"));
    }

    private static bool? FrozenExplicitList(OrmSession session, int limit, Func<int, int> copy, Func<ListParam<int>, ParameterValues> values)
    {
        var list = Sql.ListParam("explicit_list", SqlTypes.Define<int>(SqlTypes.Int32.Descriptor, copy));
        return SqlRenderer.Render(Sql.Select(Sql.Field(Sql.One().In(list))), SqliteProfile.Create(limit), RenderShape.Empty.WithList(list, 2))
            .Bind(values(list)).First(Read(session, "session"));
    }

    private static bool? EmptyMembership(OrmSession session, int limit, Func<ListParam<int>, ParameterValues> values)
    {
        var list = Sql.ListParam("items", SqlTypes.Int32);
        return SqlRenderer.Render(Sql.Select(Sql.Field(Sql.One().NotIn(list))), SqliteProfile.Create(limit), RenderShape.Empty.WithList(list, 0))
            .Bind(values(list)).First(Read(session, "session"));
    }

    private static bool? InvalidEmptyMembership(OrmSession session)
    {
        var list = Sql.ListParam("items", SqlTypes.Int32);
        return SqlRenderer.Render(Sql.Select(Sql.Field(Sql.One().NotIn(list))), SqliteProfile.Create(), RenderShape.Empty.WithList(list, 0))
            .Bind(ParameterValues.Empty.WithList(list, Array.Empty<int>())).First(Read(session, "session"));
    }

    private static Task<int> ExplicitPrecedence(OrmSession session, int limit, Func<Param<int>, ParameterValues> values, CancellationToken token)
    {
        var slot = Sql.Param("precedence", SqlTypes.Int32);
        return SqlRenderer.Render(Sql.Select(Sql.Value(slot)), SqliteProfile.Create(limit))
            .Bind(values(slot)).FirstAsync(Read(session, "session"), Read(token, "token"));
    }

    private static int ExplicitParameter(OrmSession session, int limit, int mode, bool repeated)
    {
        var slot = Sql.Param("customer", SqlTypes.Int32);
        if (repeated)
            return SqlRenderer.Render(Sql.Select(Sql.BitXor(Sql.Value(slot), Sql.Value(slot))),
                SqliteProfile.Create(Read(limit, "profile"))).Bind(BindInput(slot, mode)).First(Read(session, "session"));
        return SqlRenderer.Render(Sql.Select(Sql.Value(slot)), SqliteProfile.Create(Read(limit, "profile")))
            .Bind(BindInput(slot, mode)).First(Read(session, "session"));
    }

    private static void CheckBinding(OrmSession session, int limit)
    {
        foreach (bool repeated in new[] { false, true })
        foreach (int mode in new[] { 0, 1, 2 })
        {
            string Observe(Func<OrmSession,int,int,bool,int> run, int parameters)
            {
                Events.Clear();
                string outcome;
                try { outcome = run(session, parameters, mode, repeated).ToString(); }
                catch (KordaOrmException e) { outcome = e.Code; }
                catch (ArgumentNullException e) { outcome = "null " + e.ParamName; }
                return outcome + "|" + string.Join(",", Events);
            }
            string expected = Observe(OriginalExplicitParameter, limit);
            string actual = Observe(ExplicitParameter, limit);
            if (actual != expected || (mode == 0 ? actual != (repeated ? "0" : "37") + "|profile,values,snapshot,session"
                : actual.EndsWith("session", StringComparison.Ordinal)))
                throw new Exception("Explicit bind changed the result, parameter identity or boundary: " + actual + " vs " + expected);
            if (repeated)
            {
                // The four SQLite XOR occurrences exceed this render limit. Values and session must not execute.
                string renderError = Observe(ExplicitParameter, 1);
                if (renderError != Observe(OriginalExplicitParameter, 1) || !renderError.EndsWith("|profile", StringComparison.Ordinal))
                    throw new Exception("A failed explicit render evaluated later binding inputs: " + renderError);
            }
        }
    }
    private static int? LiftedBits(OrmSession session, int? left, long? right) =>
        Sql.Select(Sql.BitAndNullable(right: checked((int?)Read(right, "right")),
            left: Sql.Value(Read(left, "left")))).Single(Read(session, "session"));

    private static double? LiftedRound(OrmSession session, double? value) =>
        Sql.Select(Sql.RoundNullable(places: Read((int?)1, "places"),
            value: Sql.AbsNullable(Sql.Value(Read(value, "value"))))).Single(Read(session, "session"));

    private static string? LiftedText(OrmSession session, string? value) =>
        Sql.Select(Sql.SubstringNullable(length: Read((int?)2, "length"),
            text: Sql.ReplaceNullable(replacement: Read("ç", "replacement"), search: Read("c", "search"),
                text: Sql.Value<string?>(Read(value, "text"))),
            start: Read((int?)2, "start"))).Single(Read(session, "session"));

    private static long? SignedDivision(OrmSession session, short numerator, long? denominator) =>
        Sql.Select(NumericFields.IntegerDivide(right: checked((short?)Read(denominator, "divisor")),
            left: Sql.Value(Read(numerator, "numerator")))).Single(Read(session, "session"));

    private static long? SignedRemainder(OrmSession session, long? left, long right) =>
        Sql.Select(Sql.Value(Read(left, "dividend")).Modulo(Sql.Value(Read(right, "divisor"))))
            .Single(Read(session, "session"));

    private static double? ApproximateDivision(OrmSession session, float? value) =>
        Sql.Select(NumericFields.Divide(right: Sql.Literal(0.25f), left: Sql.Value(Read(value, "float"))))
            .Single(Read(session, "session"));

    private static void CheckLiftedNumbers(OrmSession session, bool matched)
    {
        foreach (bool ordinary in new[] { true, false })
        {
            int? Bits(int? left, long? right) => ordinary
                ? OriginalLiftedBits(session, left, right) : LiftedBits(session, left, right);

            void Check<T>(Func<T> query, T expected, string order, int expectedSlots = 2)
            {
                Events.Clear();
                long first = Sql.Param("probe", SqlTypes.Int32).Id.Value;
                T actual = query();
                long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - first - 1;
                if (!EqualityComparer<T>.Default.Equals(expected, actual) || string.Join(",", Events) != order ||
                    slots != (ordinary || !matched ? expectedSlots : 0))
                    throw new Exception($"Lifted scalar result {actual}, trace {string.Join(",", Events)}, slots {slots}.");
            }

            foreach (var (input, expected) in new (string?, string?)[] { ("abcd", "bç"), (null, null) })
                Check(() => ordinary ? OriginalLiftedText(session, input) : LiftedText(session, input),
                    expected, "length,replacement,search,text,start,session", 5);
            long? Divide(long? divisor) => ordinary
                ? OriginalSignedDivision(session, -17, divisor) : SignedDivision(session, -17, divisor);
            Check(() => Divide(5), (long?)-3, "divisor,numerator,session");
            Check(() => Divide(null), (long?)null, "divisor,numerator,session");
            Check(() => ordinary ? OriginalSignedRemainder(session, -17, 5) : SignedRemainder(session, -17, 5),
                (long?)-2, "dividend,divisor,session");
            foreach (float? value in new float?[] { 1.25f, null })
                Check(() => ordinary ? OriginalApproximateDivision(session, value) : ApproximateDivision(session, value),
                    value.HasValue ? 5d : (double?)null, "float,session", 1);
            Events.Clear();
            try { Divide(long.MaxValue); throw new Exception("Missing checked divisor overflow."); }
            catch (OverflowException) when (string.Join(",", Events) == "divisor") { }
            Check<int?>(() => Bits(13, 6), 4, "right,left,session");
            Check<int?>(() => Bits(13, null), null, "right,left,session");
            foreach (double? value in new double?[] { -12.25, null })
                Check(() => ordinary ? OriginalLiftedRound(session, value) : LiftedRound(session, value),
                    value.HasValue ? 12.3 : (double?)null, "places,value,session");
            Events.Clear();
            try { Bits(13, long.MaxValue); throw new Exception("Missing checked conversion overflow."); }
            catch (OverflowException) when (string.Join(",", Events) == "right") { }
        }
    }

    private static byte[]? WriteByte(byte[]? buffer, byte value, string label)
    {
        Events.Add(label);
        if (buffer is not null) buffer[0] = value;
        return buffer;
    }

    private static OrmSession AfterBinary(byte[]? buffer, OrmSession session)
    {
        WriteByte(buffer, 3, "session");
        return session;
    }

    private static byte[]? NestedBinary(OrmSession session, byte[]? buffer) =>
        Sql.Select(Sql.BinaryConcatNullable(right: Sql.Value<byte[]?>(WriteByte(buffer, 1, "right")),
            left: WriteByte(buffer, 2, "left"))).Single(AfterBinary(buffer, session));

    private static byte[]? RawBinary(OrmSession session, byte[]? buffer) =>
        Sql.Select(Sql.BinaryConcatNullable(right: WriteByte(buffer, 1, "right"),
            left: WriteByte(buffer, 2, "left"))).Single(AfterBinary(buffer, session));

    private static void CheckBinarySnapshots(OrmSession session, bool matched)
    {
        foreach (bool original in new[] { true, false })
        foreach (bool nested in new[] { true, false })
        foreach (bool missing in new[] { true, false })
        {
            byte[]? input = missing ? null : [0, 255];
            Events.Clear();
            long first = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            byte[]? actual = (original, nested) switch
            {
                (true, true) => OriginalNestedBinary(session, input),
                (true, false) => OriginalRawBinary(session, input),
                (false, true) => NestedBinary(session, input),
                (false, false) => RawBinary(session, input)
            };
            long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - first - 1;
            if (missing ? actual is not null : actual is null || input![0] != 3 ||
                !actual.AsSpan().SequenceEqual(new byte[] { 2, 255, (byte)(nested ? 1 : 2), 255 }))
                throw new Exception("The byte array was frozen at the wrong expression.");
            if (string.Join(",", Events) != "right,left,session" || slots != (original || !matched ? 2 : 0))
                throw new Exception("The binary query changed its capture or evaluation order.");
        }
    }

    private static string ReplacedSearch(OrmSession session, bool fail) =>
        Sql.Select(ScalarModelOperations.WithReplaceSearch(
            value: Sql.Value(Read("b", "new")),
            model: Sql.Replace(Sql.Value(Read("abc", "input")), Sql.Value(DiscardedSearch(fail)), Sql.Value(Read("!", "suffix")))))
            .Single(Read(session, "session"));

    private static string ReadModelOperand(OrmSession session, bool fail) =>
        Sql.Select(Sql.Replace(Sql.Value(Read("abc", "input")), Sql.Value(DiscardedSearch(fail)), Sql.Value(Read("!", "replacement")))
            .GetReplaceString().AsField(SqlTypes.Text)).Single(Read(session, "session"));

    private static string DiscardedSearch(bool fail)
    {
        Read(0, "discarded");
        return fail ? throw new FormatException("discarded getter") : "x";
    }

    private static void CheckReplacedSearch(OrmSession session, bool matched)
    {
        foreach (bool ordinary in new[] { true, false })
        {
            Events.Clear();
            long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            string text = ordinary ? OriginalReplacedSearch(session, false) : ReplacedSearch(session, false);
            long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
            if (text != "a!c" || slots != (ordinary || !matched ? 4 : 0) ||
                string.Join(",", Events) != "new,input,discarded,suffix,session")
                throw new Exception("Replacing an operand changed the surviving value, capture count or evaluation order.");
            Events.Clear();
            before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            text = ordinary ? OriginalReadModelOperand(session, false) : ReadModelOperand(session, false);
            slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
            if (text != "abc" || slots != (ordinary || !matched ? 3 : 0) ||
                string.Join(",", Events) != "input,discarded,replacement,session")
                throw new Exception("Reading an operand changed the returned SQL value or skipped a sibling expression.");
            Events.Clear();
            try
            {
                _ = ordinary ? OriginalReplacedSearch(session, true) : ReplacedSearch(session, true);
                throw new Exception("A discarded operand's throwing getter was skipped.");
            }
            catch (FormatException error) when (error.Message == "discarded getter") { }
            if (string.Join(",", Events) != "new,input,discarded") throw new Exception("Evaluation continued past the failing getter.");
        }
    }

    private static long CountPresent(OrmSession session, int? value) =>
        Sql.Select(Sql.CountDistinct(Sql.Value(Read(value, "input")))).Single(Read(session, "count"));

    private static double? DistinctMean(OrmSession session, double? value) =>
        Sql.Select(Sql.AvgDistinct(Sql.Value(Read(value, "input")))).Single(Read(session, "avg"));

    private static void CheckNumericAggregates(OrmSession session, bool matched)
    {
        foreach (bool ordinary in new[] { true, false })
        foreach (int? value in new int?[] { -17, null })
        {
            Events.Clear();
            long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            long count = ordinary ? OriginalCountPresent(session, value) : CountPresent(session, value);
            double? mean = ordinary ? OriginalDistinctMean(session, value) : DistinctMean(session, value);
            long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
            if (count != (value.HasValue ? 1 : 0) || mean != value || slots != (ordinary || !matched ? 2 : 0) ||
                string.Join(",", Events) != "input,count,input,avg")
                throw new Exception($"Distinct aggregates changed their row, NULL, or evaluation trace: {count}, {mean}, {slots} slots.");
        }
    }

    private static DateOnly? ShiftDay(OrmSession s, DateOnly? date, int? days) =>
        Sql.Select(Sql.DateAddNullable(days: Read(days, "days"), date: Sql.Value(Read(date, "date"))))
            .Single(Read(s, "session"));

    private static DateOnly? ShiftCalendarMonth(OrmSession s, DateOnly? date, int? months) =>
        Sql.Select(Sql.DateAddNullable(amount: Read(months, "months"), part: SqlDatePart.Month,
            value: Sql.Value(Read(date, "date")))).Single(Read(s, "session"));

    private static string? CurrentSqlCatalog(OrmSession s) =>
        Sql.Select(Sql.CurrentCatalog()).Single(Read(s, "session"));

    private static void CheckTemporalScalars(OrmSession session, bool matched)
    {
        foreach (bool ordinary in new[] { true, false })
        foreach (DateOnly? date in new DateOnly?[] { new(2024, 2, 28), null })
        {
            Events.Clear();
            long before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            var actual = ordinary ? OriginalShiftDay(session, date, 1) : ShiftDay(session, date, 1);
            long slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
            if (actual != date?.AddDays(1) || slots != (ordinary || !matched ? 2 : 0) ||
                string.Join(",", Events) != "days,date,session")
                throw new Exception("Temporal dispatch lost the leap day, SQL NULL or source order.");
            Events.Clear();
            before = Sql.Param("probe", SqlTypes.Int32).Id.Value;
            DateOnly? monthEnd = date.HasValue ? new DateOnly(2024, 1, 31) : null;
            actual = ordinary ? OriginalShiftCalendarMonth(session, monthEnd, 1) : ShiftCalendarMonth(session, monthEnd, 1);
            slots = Sql.Param("probe", SqlTypes.Int32).Id.Value - before - 1;
            if (actual != monthEnd?.AddMonths(1) || slots != (ordinary || !matched ? 2 : 0) ||
                string.Join(",", Events) != "months,date,session")
                throw new Exception("Calendar month shifting lost its structural unit, source order or NULL.");
            Events.Clear();
            if ((ordinary ? OriginalCurrentSqlCatalog(session) : CurrentSqlCatalog(session)) != "" ||
                string.Join(",", Events) != "session") throw new Exception("The SQLite current-catalog expression changed.");
        }
    }

}
