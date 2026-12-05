using System.Globalization;

namespace Korda.Orm;

// SQLite's date/time SQL functions round fractional seconds to milliseconds.
// A document assembled from a bound ORM temporal carries the codec's canonical
// lexical form, allowing SQL/JSON RETURNING to retain all six fractional digits.
internal sealed record SqliteJsonTemporalReturning(string Kind, int Precision)
{
    internal static SqliteJsonTemporalReturning? Target(SqlTypeDescriptor type)
    {
        if (type == SqlTypes.NullableDate.Descriptor || type == SqlTypes.Date.Descriptor) return new("date", 0);
        if (type.Facets.Precision is not int p || p is < 0 or > 6) return null;
        var full = type with { Facets = type.Facets with { Precision = 6 } };
        if (full == SqlTypes.NullableTime.Descriptor || full == SqlTypes.Time.Descriptor) return new("time", p);
        if (full == SqlTypes.NullableTimestamp.Descriptor || full == SqlTypes.Timestamp.Descriptor) return new("timestamp", p);
        if (full == SqlTypes.NullableTimestampTz.Descriptor || full == SqlTypes.TimestampTz.Descriptor) return new("timestamptz", p);
        return null;
    }

    // SQL/JSON type names, booleans and JSON null cannot be temporal input,
    // including when PostgreSQL parses the punctuation around a singleton.
    internal static bool RejectsSequenceItems(IReadOnlyList<SqliteJsonSequenceWriter.Step> steps)
    {
        for (int i = steps.Count - 1; i >= 0; i--)
        {
            var step = steps[i];
            if (step.Kind is 't' or 'b' || step is { Kind: '=', Path: "boolean" or "null" }) return true;
            if (!SqliteJsonFilter.IsFilter(step)) break;
        }
        return false;
    }

    internal bool Proves(SqlNode document, IReadOnlyList<SqliteJsonSequenceWriter.Step> steps, out bool usesChoice, out bool convertsCalendar)
    {
        bool conditional = SqliteJsonFixedInput.IsChoice(document);
        bool converted = false;
        bool proven = SqliteJsonFixedInput.EveryBranch(document, leaf =>
        {
            var item = SqliteJsonFixedInput.Select(leaf, steps, allowScalarFilters: true, allowScalarChoices: true);
            if (item is null) return false;
            conditional |= SqliteJsonFixedInput.IsChoice(item);
            // The codec stores six fractional digits at every declared source precision.
            return AcceptsSource(item, ref converted);
        });
        usesChoice = proven && conditional;
        convertsCalendar = proven && converted;
        return proven;
    }

    // A member/index path may select a container and invoke ON ERROR for JSON_VALUE.
    // For JSON_QUERY, PostgreSQL's temporal input accepts the punctuation
    // around a single scalar. Only a chain of singleton arrays proves that form.
    internal bool ProvesDocument(SqlNode node, bool query, out bool convertsCalendar)
    {
        bool converted = false;
        bool proven = SqliteJsonFixedInput.EveryScalarLeaf(node, leaf => AcceptsSource(leaf, ref converted), singletonArraysOnly: query);
        convertsCalendar = proven && converted;
        return proven;
    }

    private bool AcceptsSource(SqlNode item, ref bool converted)
    {
        if (SqlSemanticBuilder.RelationalFieldType(item) is not { } type || Target(type) is not { } source) return false;
        if (source.Kind == Kind) return true;
        // Only these closed carriers have the SQLite codec's canonical calendar representation.
        if ((source.Kind, Kind) is not (("date", "timestamp") or ("timestamp", "date")) ||
            !SqliteJsonFixedInput.EveryBranch(item, branch =>
                branch is LiteralNode or ParameterNode { ConversionId: null })) return false;
        converted = true;
        return true;
    }

    private const string DaysInMonth = "CASE WHEN m=2 THEN 28+(y%4=0 AND (y%100<>0 OR y%400=0)) " +
        "WHEN m IN (4,6,9,11) THEN 30 ELSE 31 END";

    internal static void WriteDateColumn(bool query, ISqlWriter writer)
    {
        // A declared DateOnly column has the SQLite codec's yyyy-MM-dd TEXT storage.
        // Check that physical domain before a malformed value can escape through a comparison.
        writer.Write("CASE WHEN j IS NULL THEN NULL WHEN json_type(j)='null' THEN " + (query ? "1" : "0") +
            " ELSE (SELECT CASE WHEN typeof(v)='text' AND instr(v,char(0))=0 AND length(v)=10 AND " +
            "v GLOB '[0-9][0-9][0-9][0-9]-[0-9][0-9]-[0-9][0-9]' AND substr(v,1,4)<>'0000' " +
            "AND date(v,'+0 days')=v THEN v ELSE abs(-9223372036854775808) END FROM (SELECT j ->> '$' AS v)) END");
    }

    internal void WriteInteger(ISqlWriter writer)
    {
        if (Kind == "time")
        {
            // Four/six digits spell HHMM[SS]. PostgreSQL admits a leap second and
            // the 24:00 endpoint. Preserve the endpoint for the checked TimeOnly reader.
            writer.Write("""
                CASE WHEN j IS NULL THEN NULL ELSE coalesce((WITH item(n) AS (SELECT CAST(j AS INTEGER)),
                  parts(h,m,s) AS (SELECT CASE WHEN n<10000 THEN n/100 ELSE n/10000 END,
                    CASE WHEN n<10000 THEN n%100 ELSE n/100%100 END,CASE WHEN n<10000 THEN 0 ELSE n%100 END
                    FROM item WHERE n BETWEEN 1000 AND 9999 OR n BETWEEN 100000 AND 999999),
                  seconds(v) AS (SELECT h*3600+m*60+s FROM parts WHERE h<=24 AND m<=59 AND s<=60)
                  SELECT printf('%02d:%02d:%02d.000000',v/3600,v/60%60,v%60) FROM seconds WHERE v<=86400),1) END
                """);
            return;
        }
        string midnight = Kind == "timestamp" ? "T00:00:00.000000" : "";
        // size() and integer() produce an unscaled Int32. Six digits use PostgreSQL's
        // two-digit year window. Wider compact dates can exceed the checked CLR carrier.
        writer.Write($$"""
            CASE WHEN j IS NULL THEN NULL ELSE coalesce((WITH item(n) AS (SELECT CAST(j AS INTEGER)),
              calendar(y,m,d) AS (SELECT n/10000 + CASE WHEN n<700000 THEN 2000 WHEN n<1000000 THEN 1900 ELSE 0 END,
                n/100%100,n%100 FROM item WHERE n>=100000)
              SELECT CASE WHEN m BETWEEN 1 AND 12 AND d BETWEEN 1 AND {{DaysInMonth}} THEN
                CASE WHEN y>9999 THEN abs(-9223372036854775808) ELSE printf('%04d-%02d-%02d{{midnight}}',y,m,d) END END
              FROM calendar),1) END
            """);
    }

    internal void WriteBoundMember(bool query, ISqlWriter writer)
    {
        // Bind checked the selected lexical form. SQL distinguishes an invalid
        // calendar day, an input error, a missing member and a JSON null.
        string accepted = Kind == "date" ? query ? "json_type(j) IN ('text','integer','real','array')" :
            "json_type(j) IN ('text','integer','real')" : "json_type(j)='text'";
        writer.Write($"CASE WHEN j IS NULL THEN NULL WHEN json_type(j)='null' THEN {(query ? "1" : "0")} ");
        if (Kind == "timestamp")
        {
            // An admitted JSON number denotes a compact or ordinal calendar at midnight.
            // PostgreSQL TIMESTAMP and DATE have different maximum calendar years.
            writer.Write("WHEN json_type(j) IN ('integer','real') THEN coalesce((WITH leaf(v,k) AS (SELECT j,json_type(j)), ");
            WriteFrozenNumericDate(writer, timestamp: true);
            writer.Write(" SELECT result||'T00:00:00.000000' FROM numeric_result),1) ");
        }
        writer.Write($"WHEN {accepted} THEN ");
        if (Kind == "date")
        {
            WriteFrozenDate(query, writer);
            writer.Write(" ELSE 1 END");
            return;
        }
        string valid = Kind == "time" ? "length(word)>=8 AND substr(word,3,1)=':' AND substr(word,6,1)=':'" :
            "length(word)>=19 AND substr(word,5,1)='-' AND substr(word,8,1)='-' AND m BETWEEN 1 AND 12 AND d BETWEEN 1 AND " + DaysInMonth;
        // Keep the calendar and rounding expressions in separate CTEs. Nesting them
        // in derived tables exhausts the SQLite 3.45 parser when a view uses the result.
        writer.Write("(WITH decoded(word) AS (SELECT j ->> '$'), calendar(word,y,m,d) AS (" +
            "SELECT word,CAST(substr(word,1,4) AS INTEGER),CAST(substr(word,6,2) AS INTEGER)," +
            "CAST(substr(word,9,2) AS INTEGER) FROM decoded)");
        if (Kind == "timestamptz")
        {
            writer.Write($", valid_calendar AS (SELECT * FROM calendar WHERE {valid})");
            WriteBoundInstant(writer);
        }
        else
        {
            string canonical = Kind == "timestamp"
                ? "substr(word,1,10)||'T'||substr(word,12,8)||'.'||substr(substr(word,21)||'000000',1,6)"
                : "substr(word,1,8)||'.'||substr(substr(word,10)||'000000',1,6)";
            writer.Write($", clock(v,ok) AS MATERIALIZED (SELECT {canonical},{valid} FROM calendar) " +
                "SELECT CASE WHEN ok THEN ");
            WriteRounded("v", writer);
            writer.Write(" ELSE 1 END FROM clock)");
        }
        writer.Write(" ELSE 1 END");
    }

    private static void WriteFrozenDate(bool query, ISqlWriter writer)
    {
        // Bind proves each selected item. ISO input keeps its original month/day
        // validation. An unscaled six-digit calendar follows PostgreSQL's 1970 pivot.
        string descend = query ? " UNION ALL SELECT v -> 0 FROM date_item WHERE json_type(v)='array' AND json_array_length(v)=1" : "";
        writer.Write($$"""
            coalesce((WITH RECURSIVE date_item(v) AS (SELECT j{{descend}}),
            leaf(v,k) AS (SELECT v,json_type(v) FROM date_item WHERE json_type(v)<>'array'),
            date_word(w) AS (SELECT v ->> '$' FROM leaf WHERE k='text'),
            pieces(w,a,b,y) AS (SELECT w,substr(w,1,instr(w,' ')-1),
              substr(w,instr(w,' ')+1,length(w)-instr(w,' ')-5),substr(w,-4) FROM date_word),
            fields(w,y,mon,day) AS (SELECT w,y,
              CASE WHEN a GLOB '[0-9]*' THEN b ELSE a END,
              CASE WHEN a GLOB '[0-9]*' THEN a ELSE b END FROM pieces),
            """);
        WriteFrozenNumericDate(writer);
        writer.Write($$"""
            ,formatted(word) AS (SELECT CASE WHEN lower(w)='epoch' THEN '1970-01-01'
              WHEN length(w) IN (6,8) AND w NOT GLOB '*[^0-9]*' THEN
                CASE WHEN length(w)=8 THEN '' WHEN substr(w,1,2)<'70' THEN '20' ELSE '19' END ||
                substr(w,1,length(w)-4)||'-'||substr(w,-4,2)||'-'||substr(w,-2)
              WHEN instr(w,' ')>0 AND length(mon)>=3 THEN printf('%s-%02d-%02d',y,
                (instr('janfebmaraprmayjunjulaugsepoctnovdec',lower(substr(mon,1,3)))+2)/3,CAST(day AS INTEGER))
              ELSE w END FROM fields UNION ALL SELECT result FROM numeric_result),
            calendar_parts(word,y,m,d) AS (SELECT word,CAST(substr(word,1,4) AS INTEGER),
              CAST(substr(word,6,2) AS INTEGER),CAST(substr(word,9,2) AS INTEGER) FROM formatted)
            SELECT CASE WHEN length(word)=10 AND substr(word,5,1)='-' AND substr(word,8,1)='-'
              AND y>0 AND m BETWEEN 1 AND 12 AND d BETWEEN 1 AND {{DaysInMonth}} THEN word ELSE 1 END
            FROM calendar_parts),1)
            """);
    }

    private static void WriteFrozenNumericDate(ISqlWriter writer, bool timestamp = false)
    {
        string lastYear = timestamp ? "294276" : "5874897";
        // The frozen input classifier has identified the numeric grammar. A SQL/JSON
        // error and an exact PostgreSQL date outside the CLR range have different outcomes.
        writer.Write($$"""
            tokens(t) AS (SELECT lower(trim(v,char(9,10,13,32))) FROM leaf WHERE k IN ('integer','real')),
              parts(t,m,e) AS (SELECT t,CASE WHEN instr(t,'e')>0 THEN substr(t,1,instr(t,'e')-1) ELSE t END,
                CASE WHEN instr(t,'e')>0 THEN CAST(substr(t,instr(t,'e')+1) AS INTEGER) ELSE 0 END FROM tokens),
              numeric_date(x,dscale) AS (SELECT CAST(t AS REAL),max(0,
                CASE WHEN instr(m,'.')=0 THEN 0 ELSE length(m)-instr(m,'.') END-e) FROM parts),
              source(x,n,dscale) AS (SELECT x,CAST(x AS INTEGER),dscale FROM numeric_date),
              calendar(y,m,d,ordinal,dscale) AS (SELECT
                CASE WHEN dscale=0 THEN n/10000 + CASE WHEN n BETWEEN 100000 AND 699999 THEN 2000
                  WHEN n BETWEEN 700000 AND 999999 THEN 1900 ELSE 0 END ELSE n END,
                n/100%100,n%100,CASE WHEN dscale=3 THEN CAST(round((x-n)*1000) AS INTEGER) END,dscale
                FROM source WHERE x>=0 AND (dscale=0 AND n BETWEEN 100000 AND {{lastYear}}1231
                  OR dscale=3 AND n BETWEEN 100 AND {{lastYear}})),
              checked AS (SELECT *,y%4=0 AND (y%100<>0 OR y%400=0) AS leap FROM calendar),
              anchored AS (SELECT *,CASE WHEN leap THEN '2000-01-01' ELSE '2001-01-01' END AS reference,
                printf('+%d days',ordinal-1) AS day_offset FROM checked),
              numeric_result(result) AS (SELECT CASE
              WHEN dscale=0 AND m BETWEEN 1 AND 12 AND d BETWEEN 1 AND {{DaysInMonth}} THEN
                CASE WHEN y>9999 THEN abs(-9223372036854775808) ELSE printf('%04d-%02d-%02d',y,m,d) END
              WHEN dscale=3 AND ordinal BETWEEN 1 AND 366 AND (y<{{lastYear}} OR leap OR ordinal<=365) THEN
                CASE WHEN y>9999 OR y=9999 AND ordinal=366 THEN abs(-9223372036854775808)
                  ELSE printf('%04d',y+(ordinal=366 AND NOT leap))||substr(date(reference,day_offset),5) END
              END FROM anchored)
            """);
    }

    // SQLite's built-in datetime modifiers lose microseconds and the 3.45
    // calendar disagrees on proleptic Gregorian centuries. A PostgreSQL offset
    // shifts a valid local date by at most one day in either direction.
    private void WriteBoundInstant(ISqlWriter writer)
    {
        writer.Write("""
            , suffix(tail) AS (SELECT substr(word,20) FROM valid_calendar), zone(pos,tail) AS (
              SELECT max(instr(tail,'+'),instr(tail,'-'),instr(lower(tail),'z')),tail FROM suffix
            ), offset_parts(parts,compact,sign,frac) AS (
              SELECT replace(substr(tail,pos+1),':',''),instr(substr(tail,pos+1),':')=0,
                CASE substr(tail,pos,1) WHEN '-' THEN -1 ELSE 1 END,
                CASE WHEN substr(tail,1,1)='.' THEN substr(substr(tail,2,pos-2)||'000000',1,6) ELSE '000000' END FROM zone
            ), offset_clock(h,mn,s,sign,frac) AS (
              SELECT CAST(CASE WHEN compact AND length(parts)>2 THEN substr(parts,1,length(parts)-2) ELSE substr(parts,1,2) END AS INTEGER),
                CAST(CASE WHEN compact AND length(parts)>2 THEN substr(parts,-2) ELSE substr(parts,3,2) END AS INTEGER),
                CASE WHEN compact THEN 0 ELSE CAST(substr(parts,5,2) AS INTEGER) END,sign,frac FROM offset_parts
            ), utc_clock(word,y,m,d,n,frac) AS (
              SELECT word,y,m,d,CAST(substr(word,12,2) AS INTEGER)*3600+CAST(substr(word,15,2) AS INTEGER)*60+
                CAST(substr(word,18,2) AS INTEGER)-sign*(h*3600+mn*60+s),frac
              FROM offset_clock CROSS JOIN valid_calendar WHERE h<=15 AND mn<=59 AND s<=59
            ), utc_day(stamp,sec,frac) AS (
              SELECT CASE WHEN n<0 THEN CASE
                WHEN d>1 THEN printf('%04d-%02d-%02d',y,m,d-1)
                WHEN m>1 THEN printf('%04d-%02d-%02d',y,m-1,CASE
                  WHEN m=3 THEN 28+(y%4=0 AND (y%100<>0 OR y%400=0))
                  WHEN m IN (5,7,10,12) THEN 30 ELSE 31 END)
                WHEN y>1 THEN printf('%04d-12-31',y-1) ELSE abs(-9223372036854775808) END
              WHEN n>=86400 THEN CASE WHEN d<
            """ + DaysInMonth + """
                 THEN printf('%04d-%02d-%02d',y,m,d+1) WHEN m<12 THEN printf('%04d-%02d-01',y,m+1)
                WHEN y<9999 THEN printf('%04d-01-01',y+1) ELSE abs(-9223372036854775808) END
              ELSE substr(word,1,10) END,(n+86400)%86400,frac FROM utc_clock
            ), utc_value(v) AS MATERIALIZED (
              SELECT stamp||printf('T%02d:%02d:%02d.',sec/3600,sec/60%60,sec%60)||frac||'Z'
              FROM utc_day
            ), rounded_utc(result) AS MATERIALIZED (SELECT
            """ + " ");
        WriteRounded("v", writer);
        // There is at most one instant. An empty conversion selects the SQL/JSON error policy.
        writer.Write(" FROM utc_value) SELECT coalesce(max(result),1) FROM rounded_utc)");
    }

    internal void WriteValue(bool query, bool maySelectArray, bool normalizedLiteral, bool convertsCalendar, ISqlWriter writer)
    {
        // A wrapper leaves a single ISO temporal input unchanged in PostgreSQL.
        // Selected JSON null uses ON ERROR for QUERY, and returns SQL NULL for VALUE.
        if (query && maySelectArray)
        {
            writer.Write("CASE WHEN j IS NULL THEN NULL ELSE (WITH RECURSIVE temporal_item(v) AS (" +
                "SELECT j UNION ALL SELECT v -> 0 FROM temporal_item WHERE json_type(v)='array' AND json_array_length(v)=1) " +
                "SELECT CASE WHEN json_type(v)='text' THEN ");
            WriteResult("(v ->> '$')");
            writer.Write(" ELSE 1 END FROM temporal_item WHERE json_type(v)<>'array' OR json_array_length(v)<>1) END");
            return;
        }
        writer.Write("CASE WHEN j IS NULL THEN NULL WHEN json_type(j)='null' THEN " + (query ? "1" : "0") +
            " WHEN json_type(j)='text' THEN ");
        WriteResult("(j ->> '$')");
        writer.Write(" ELSE 1 END");

        void WriteResult(string value)
        {
            if (convertsCalendar)
            {
                if (Kind == "date") writer.Write("substr(" + value + ",1,10)");
                else WriteRounded("(CASE WHEN length(" + value + ")=10 THEN " + value + "||'T00:00:00.000000' ELSE " + value + " END)", writer);
                return;
            }
            if (Kind != "timestamptz" || !normalizedLiteral) { WriteRounded(value, writer); return; }
            // Unlike an ordinary SQL/JSON input error, a proved out-of-range
            // instant is a checked conversion failure, including inside WHERE.
            writer.Write($"CASE WHEN {value} GLOB '0000-*' OR {value} GLOB '10000-*' THEN abs(-9223372036854775808) ELSE ");
            WriteRounded(value, writer);
            writer.Write(" END");
        }
    }

    internal void WriteFallback(SqlNode value, ISqlWriter writer)
    {
        if (Kind == "date" || Precision == 6) { writer.Visit(value, 0); return; }
        writer.Write("(WITH temporal_default(v) AS MATERIALIZED (SELECT ");
        writer.Visit(value, 0);
        writer.Write(") SELECT ");
        WriteRounded("v", writer);
        writer.Write(" FROM temporal_default)");
    }

    private void WriteRounded(string value, ISqlWriter writer)
    {
        if (Kind == "date" || Precision == 6) { writer.Write(value); return; }
        int scale = 1;
        for (int p = Precision; p < 6; p++) scale *= 10;
        if (Kind == "time")
        {
            string whole = "substr(" + value + ",1,8)";
            string micros = FormattableString.Invariant($"((CAST(substr({value},10,6) AS INTEGER)+{scale / 2})/{scale}*{scale})");
            writer.Write($"(CASE WHEN {value} IS NULL THEN NULL WHEN {micros}=1000000 THEN " +
                $"(CASE WHEN {whole}='23:59:59' THEN '24:00:00' ELSE time({whole},'+1 second') END)||'.000000' " +
                $"ELSE {whole}||'.'||printf('%06d',{micros}) END)");
            return;
        }

        // Materialize the input once. Separate calendar fields also keep wrapped
        // JSON_QUERY projections within the fixed SQLite 3.45 parser stack.
        // PostgreSQL rounds timestamp ties away from its 2000-01-01 epoch.
        string yearOverflow = Kind == "timestamptz" ? "abs(-9223372036854775808)" : "'10000-01-01T00:00:00'";
        string suffix = Kind == "timestamptz" ? "||'Z'" : "";
        writer.Write(FormattableString.Invariant($$"""
            (WITH rounding_input(word) AS MATERIALIZED (SELECT {{value}}),
             rounding_parts(word,y,m,d,clock,micros) AS (
               SELECT word,CAST(substr(word,1,4) AS INTEGER),CAST(substr(word,6,2) AS INTEGER),
                      CAST(substr(word,9,2) AS INTEGER),substr(word,12,8),
                      (CAST(substr(word,21,6) AS INTEGER)+{{scale / 2}}-(word COLLATE BINARY < '2000-01-01'))/{{scale}}*{{scale}}
               FROM rounding_input
             ), rounding_value(stamp,micros) AS (
               SELECT CASE WHEN word IS NULL THEN NULL WHEN micros<1000000 THEN substr(word,1,19)
                 WHEN clock<>'23:59:59' THEN substr(word,1,11)||time(clock,'+1 second')
                 WHEN d<{{DaysInMonth}} THEN printf('%04d-%02d-%02dT00:00:00',y,m,d+1)
                 WHEN m<12 THEN printf('%04d-%02d-01T00:00:00',y,m+1)
                 WHEN y<9999 THEN printf('%04d-01-01T00:00:00',y+1) ELSE {{yearOverflow}} END,micros%1000000
               FROM rounding_parts
             ) SELECT stamp||printf('.%06d',micros){{suffix}} FROM rounding_value)
            """));
    }
}
