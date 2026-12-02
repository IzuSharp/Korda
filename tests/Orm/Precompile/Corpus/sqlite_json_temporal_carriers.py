"""Bind SQL/JSON returning options on documents built from canonical temporal values."""
import json


def write(directory):
    directory.mkdir(parents=True, exist_ok=True)
    groups = [('Date', 'DateOnly', 'NullableDate', (6,)),
              ('Time', 'TimeOnly', 'NullableTime', range(7)),
              ('Stamp', 'DateTime', 'NullableTimestamp', range(7))]
    methods, cases = [], []
    for kind, carrier, prop, precisions in groups:
        for p in precisions:
            for mode in ('Value', 'Query', 'Wrapped'):
                target = 'SqlTypes.' + prop + (f'.Precision({p})' if p != 6 else '')
                value = f'Sql.Value(input, SqlTypes.{prop})'
                obj = mode != 'Query'
                document = (f'Sql.JsonObject(Sql.Literal("v"), {value})' if obj else f'Sql.JsonArray({value})') + '.NullOnNull()'
                path = 'Sql.Literal("$.v")' if obj else 'Sql.Literal("$[0]")'
                operation = 'Sql.JsonValue' if mode == 'Value' else 'Sql.JsonQuery'
                result = f'{operation}({document}, {path}).Returning({target})'
                if mode == 'Wrapped':
                    result += '.WithUnconditionalWrapper()'
                result += (f'.NullOnEmpty().DefaultOnError(Sql.Value(fallback, {target}))'
                           if p == 6 else '.NullOnEmpty().NullOnError()')
                name = kind + mode + str(p)
                methods.append(f'    internal static {carrier}? {name}(OrmSession session, {carrier}? input, {carrier}? fallback) => Sql.Select({result}).Single(session);')
                cases.append(dict(name=name, kind=kind, mode=mode, p=p))
    lines = ['#nullable enable', 'using Korda.Orm;', 'using Korda.Orm.Execution;']
    for ordinary in (False, True):
        if ordinary:
            lines.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Check ordinary temporal SQL/JSON against compiled results.")]')
        lines += ['internal static class ' + ('Original' if ordinary else '') + 'TemporalCarriers', '{', *methods, '}']
    lines += ['internal static class TemporalCarrierChecks', '{', '''    internal static void Run(OrmSession session, DatabaseFamily family)
    {
        long RoundTicks(long ticks, int precision)
        {
            long step = TimeSpan.TicksPerSecond;
            for (int i = 0; i < precision; i++) step /= 10;
            bool rounds = family is DatabaseFamily.PostgreSql or DatabaseFamily.Sqlite;
            return (ticks + (rounds ? step / 2 : 0)) / step * step;
        }
        static DateOnly? DateResult(DateOnly? value, int p) => value;
        TimeOnly? TimeResult(TimeOnly? value, int p) => value is null ? null : new TimeOnly(RoundTicks(value.Value.Ticks, p));
        DateTime? StampResult(DateTime? value, int p) => value is null ? null : new DateTime(RoundTicks(value.Value.Ticks, p), DateTimeKind.Unspecified);
        DateOnly?[] dates = [null, new(2000,2,29), new(2024,3,1), new(1900,3,1)];
        TimeOnly?[] times = [null, new(9,10,11,555,555), new(9,10,11,444,444), new(0,0), new(9,10,11,123,499), new(9,10,11,123,500), new(9,59,59,999,999)];
        DateTime?[] stamps = [null, new(2024,2,29,9,10,11,555,555), new(2024,2,29,9,10,11,444,444), new(2000,2,29), new(2024,2,29,23,59,59,999,999), new(2024,12,31,23,59,59,999,999), new(2024,3,1,0,0,0,0,500)];
        void Check<T>(T?[] samples, Func<T?,int,T?> round, int p, bool jsonQuery, params Func<OrmSession,T?,T?,T?>[] readers) where T : struct
        {
            foreach (var read in readers)
            foreach (var input in samples)
            {
                var fallback = samples[^1];
                var expected = round(input ?? (jsonQuery && p == 6 ? fallback : null), p);
                if (jsonQuery && family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
                {
                    try { _ = read(session, input, fallback); }
                    catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" && error.Operation == "document.json-table-path.returning") { continue; }
                    throw new InvalidDataException($"Unexpected {family} JSON_QUERY temporal result.");
                }
                var actual = read(session,input,fallback);
                if (!Nullable.Equals(expected, actual))
                    throw new InvalidDataException($"{typeof(T).Name} p={p} query={jsonQuery} input={input} expected={expected} actual={actual}");
            }
        }
''']
    for c in cases:
        k, name = c['kind'], c['name']
        samples = dict(Date='dates', Time='times', Stamp='stamps')[k]
        lines.append(f'        Check({samples}, {k}Result, {c["p"]}, {str(c["mode"]!="Value").lower()}, TemporalCarriers.{name}, OriginalTemporalCarriers.{name});')
    lines += ['    }', '}']
    (directory/'TemporalCarriers.cs').write_text('\n'.join(lines)+'\n')
    (directory/'temporal-carriers.json').write_text(json.dumps(cases,indent=2)+'\n')
