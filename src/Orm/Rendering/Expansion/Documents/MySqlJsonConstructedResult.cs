namespace Korda.Orm;

internal static class MySqlJsonConstructedResult
{
    internal static bool TryWrite(JsonConstructionNode node, ISqlWriter writer)
    {
        bool query = node.Operation == FunctionId.JsonQuery;
        if ((!query && node.Operation != FunctionId.JsonValue) || node.Returning is not { } target)
            return false;
        var profile = writer.Profile;
        if (node.Arguments is [JsonConstructionNode constructed, ParameterNode { ConversionId: null,
                Constraint: ParameterValueConstraint.None } selector] && TryCapturedTemporal(node, constructed, selector, target, query, writer))
            return true;
        if (node.Arguments is not [JsonConstructionNode document, LiteralNode { Value: TypedLiteral.TextValue path }] ||
            SingleTargetJsonPath.Normalize(path.Value, writer.Profile.Family) is not { } sqlPath ||
            SqliteJsonSequenceWriter.Parse(path.Value, out _) is not { } steps ||
            SqliteJsonFixedInput.Select(document, steps, allowRowColumns: true, allowScalarChoices: true) is not { } item ||
            SqlSemanticBuilder.RelationalFieldType(item) is not { } source ||
            Resolve(source, target, query, profile) is not { } result)
            return false;
        bool omitNull = document is { Operation: FunctionId.JsonArray, NullPolicy: DocumentNullPolicy.Absent,
            Arguments.Length: 1 } && steps.Count == 1;
        if (sqlPath.Contains('\\') && writer.Profile.Settings.GetValueOrDefault("NO_BACKSLASH_ESCAPES") != "on")
            return false;

        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", result.Availability, result.Lowering, ExpansionPhase.Dialect) ||
            result.Codec is { } codec && !capabilities.Require("document.returning", result.Availability).RequiredCodecIds.Contains(codec))
            throw ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");
        MySqlJsonOutcomePolicy.Validate(node, writer);
        string alias = MySqlJsonScalarScope.Prefix(node, writer, Unsupported, document) + "j";
        string present = alias + ".present";
        string value = alias + ".item";
        // MySQL JSON_TABLE can round a late timestamp to the next date, even
        // returning NULL at 9999-12-31. Both calendar conversions use the
        // date component of the known ISO representation before the final cast.
        string converted = result.CalendarDate ? "LEFT(" + value + ",10)" : value;
        string? invalidRange = null;
        if (result.NarrowPrecision is int precision)
            (converted, invalidRange) = MySqlJsonTemporal.RoundConstructed(value, result.Store, precision, utcInstant: target.Id.Value == "timestamptz");
        writer.Write("(SELECT CAST(CASE WHEN " + present + "=0" + (omitNull ? " OR " + value + " IS NULL" : "") + " THEN ");
        Outcome(node.OnEmpty);
        // PostgreSQL accepts a single wrapped ISO temporal. A wrapped number
        // cannot be read as NUMERIC, and a serialized JSON null selects ON ERROR.
        string invalid = result.Numeric && query && node.Wrapper == JsonWrapper.Unconditional ? "1=1" : value + " IS NULL";
        if (result.CalendarDate) invalid += " OR " + MySqlJsonTemporal.InvalidDate(converted);
        if (invalidRange is not null)
        {
            if (query) invalid += " OR " + invalidRange;
            else
            {
                // JSON_VALUE maps a JSON null to SQL NULL even when ON ERROR has a default.
                writer.Write(" WHEN " + value + " IS NULL THEN NULL");
                invalid = invalidRange;
            }
        }
        writer.Write(" WHEN " + invalid + " THEN ");
        if (query || invalidRange is not null) Outcome(node.OnError);
        else writer.Write("NULL");
        writer.Write(" ELSE " + converted + " END AS " + result.Store + ") FROM JSON_TABLE(");
        writer.Visit(omitNull ? document with { NullPolicy = DocumentNullPolicy.Null } : document, 0);
        string literal = "'" + sqlPath.Replace("'", "''", StringComparison.Ordinal) + "'";
        // MySQL 8.4 JSON_TABLE converts a JSON unsigned integer through Int64
        // when the column is DECIMAL. Read the proven integral digits, including
        // the optional sign, before the outer exact DECIMAL(65,0) cast.
        string itemStore = result.Numeric ? "VARCHAR(66)" : result.CalendarDate || result.NarrowPrecision is not null ? "VARCHAR(26)" : result.Store;
        writer.Write(", '$' COLUMNS(present INT EXISTS PATH " + literal + ", item " + itemStore + " PATH " + literal +
            " NULL ON EMPTY NULL ON ERROR)) AS " + alias + ")");
        return true;

        void Outcome(DocumentOutcome outcome)
        {
            if (outcome.Policy is DocumentOnOutcome.Error or DocumentOnOutcome.EmptyObject or DocumentOnOutcome.EmptyArray)
                writer.Write("(SELECT n FROM (SELECT 1 AS n UNION ALL SELECT 2) AS e WHERE " + present + " IS NOT NULL)");
            else if (outcome.DefaultValue is LiteralNode { Value: TypedLiteral.BigIntegerValue or TypedLiteral.InstantValue })
                writer.Visit(outcome.DefaultValue, 0);
            else
                MySqlJsonOutcome.WriteOutcome(writer, MySqlJsonOutcome.Fallback(outcome, result.Store, Unsupported), outcome, result.Store);
        }
    }

    private static bool TryCapturedTemporal(JsonConstructionNode node, JsonConstructionNode document,
        ParameterNode selector, SqlTypeDescriptor target, bool query, ISqlWriter writer)
    {
        string? store = MySqlJsonTemporal.Store(MySqlJsonTemporal.Optional(target) ?? target);
        bool wrapped = query && node.Wrapper is JsonWrapper.Conditional or JsonWrapper.Unconditional;
        if (store is null ||
            document.Returning is not null || !wrapped && node.Wrapper is not (JsonWrapper.Default or JsonWrapper.Without) ||
            node.OnEmpty.Policy is DocumentOnOutcome.EmptyArray or DocumentOnOutcome.EmptyObject ||
            node.OnError.Policy is DocumentOnOutcome.EmptyArray or DocumentOnOutcome.EmptyObject) return false;
        // For QUERY, serializing an entire object can make its key part of PostgreSQL date input.
        // Spaces and ASCII punctuation other than signs and decimal points add no date or time token.
        SqlNode? input = document switch
        {
            { Operation: FunctionId.JsonArray, Arguments: [var element] } => element,
            { Operation: FunctionId.JsonObject, Members: [{ Key: LiteralNode { Value: TypedLiteral.TextValue key }, Value: var element }] }
                when !key.Value.Contains('\0') && (!query || key.Value.All(ch =>
                    ch is >= ' ' and <= '~' and not ('+' or '-' or '.') && !char.IsAsciiLetterOrDigit(ch))) => element,
            _ => null
        };
        var sourceType = input switch
        {
            ColumnNode { ConversionId: null } column => column.Type,
            ParameterNode { ConversionId: null, Constraint: ParameterValueConstraint.None } parameter => parameter.Type,
            _ => null
        };
        if (selector.Type != SqlTypes.Text.Descriptor || sourceType is null) return false;
        string? sourceStore = MySqlJsonTemporal.Store(MySqlJsonTemporal.Optional(sourceType) ?? sourceType);
        if (sourceStore is null) return false;
        bool clock = MySqlJsonTemporal.IsTime(sourceStore);
        var capabilities = writer is RenderContext context ? context.Capabilities :
            writer.Profile.Rules?.DescribeCapabilities(writer.Profile) ?? ExpansionCatalog.Describe(writer.Profile);
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", "json-query.constructed-temporal",
                "document.mysql-family.constructed-temporal", ExpansionPhase.Dialect))
            throw ExpansionSelect.Unsupported(writer.Profile, "document.returning.unimplemented-or-invalid-rule");
        MySqlJsonOutcomePolicy.Validate(node, writer);
        string prefix = MySqlJsonScalarScope.Prefix(node, writer, Unsupported, document);
        string alias = prefix + "j";
        string present = alias + ".present", value = alias + ".v";
        string item = query ? "CASE WHEN JSON_TYPE(" + value + ")='ARRAY' AND JSON_LENGTH(" + value +
            ")=1 THEN JSON_EXTRACT(" + value + ",'$[0]') ELSE " + value + " END" : value;
        string binding = prefix + "f";
        string source = input is ColumnNode stored ? MySqlStoredJsonPath.Column(stored, writer) : binding + ".v";
        var (converted, invalid) = CapturedTemporalValue(source, sourceStore, store,
            sourceType.Facets.Precision, target.Facets.Precision);
        // Preserve the server's serialized width for the declared precision.
        // Only a source scalar can yield a string beginning with a digit.
        string sample = clock ? "'12:34:56'" : "'2000-01-01 00:00:00'";
        sample = sourceStore == "DATE" ? "'2000-01-01'" :
            "JSON_UNQUOTE(JSON_EXTRACT(JSON_ARRAY(CAST(" + sample + " AS " + sourceStore + ")),'$[0]'))";
        // Walk the two possible shapes independently so the recursive CTE never has to
        // see the outer row. MariaDB cannot correlate through that derived table.
        bool countSizeItems = wrapped && !MySqlJsonTemporal.IsTime(store);
        writer.Write("(");
        if (input is ParameterNode captured)
        {
            // Give one prepared placeholder its stock temporal type before walking either JSON shape.
            writer.Write("WITH " + binding + " AS (SELECT CAST(");
            writer.Visit(captured, 0);
            writer.Write(" AS " + sourceStore + ") AS v) SELECT ");
        }
        writer.Write("CASE WHEN " + source + " IS NULL THEN ");
        WriteSelected(false);
        writer.Write(" ELSE ");
        WriteSelected(true);
        writer.Write(input is ParameterNode ? " END FROM " + binding + ")" : " END)");
        return true;

        void WriteSelected(bool hasValue)
        {
            writer.Write("(SELECT CAST(CASE WHEN " + present + "=0 THEN ");
            MySqlJsonQueryTemporalWriter.WriteOutcome(node.OnEmpty, true, present, store, writer);
            // A singleton constructor can yield repetitions of only one item. Of these
            // sequences, PostgreSQL accepts three size() results of 1 as January 1, 2001.
            if (countSizeItems)
                writer.Write(" WHEN " + present + "=3 AND " + alias + ".unit_items=3 THEN '2001-01-01'");
            if (!query && !hasValue)
                writer.Write(" WHEN " + present + "=1 AND (JSON_TYPE(" + value + ")='NULL' OR " + value + " IS NULL) THEN NULL");
            if (hasValue && converted is not null)
            {
                string selected = "JSON_TYPE(" + item + ")='STRING' AND LEFT(JSON_UNQUOTE(" + item + "),1) BETWEEN '0' AND '9'";
                if (query && document.Operation == FunctionId.JsonObject)
                    selected += " OR JSON_TYPE(" + item + ")='OBJECT'";
                writer.Write(" WHEN " + present + "=1 AND (" + selected + ") AND NOT (" + invalid + ") THEN " + converted);
            }
            writer.Write(" ELSE ");
            MySqlJsonQueryTemporalWriter.WriteOutcome(node.OnError, false, present, store, writer);
            writer.Write(" END AS " + store + ") FROM ");
            MySqlBoundJsonPath.Write(document, selector, false, writer, writeInput: () =>
            {
                bool array = document.Operation == FunctionId.JsonArray;
                if (!hasValue && document.NullPolicy == DocumentNullPolicy.Absent)
                {
                    writer.Write(array ? "'[]'" : "'{}'");
                    return;
                }
                writer.Write(array ? "JSON_ARRAY(" : "JSON_OBJECT(");
                if (!array)
                {
                    writer.Visit(document.Members[0].Key, 0);
                    writer.Write(",");
                }
                writer.Write(hasValue ? sample : "NULL");
                writer.Write(")");
            }, countUnitItems: countSizeItems);
            writer.Write(" AS " + alias + ")");
        }
    }

    private static (string? Value, string? Invalid) CapturedTemporalValue(string source, string sourceStore,
        string store, int? sourcePrecision, int? resultPrecision)
    {
        if (store == "DATE")
        {
            // The JSON representation of a time supplies no calendar day.
            if (MySqlJsonTemporal.IsTime(sourceStore)) return (null, null);
            string day = sourceStore == "DATE" ? source : "DATE(" + source + ")";
            return (day, MySqlJsonTemporal.InvalidDate(day));
        }
        // PostgreSQL TIMESTAMP input needs a calendar day. Its TIME input
        // rejects the full ISO date and T separator of a JSON local timestamp.
        if (MySqlJsonTemporal.IsTime(sourceStore) != MySqlJsonTemporal.IsTime(store)) return (null, null);
        if (resultPrecision is int precision && sourcePrecision > precision)
            return MySqlJsonTemporal.RoundConstructed(source, store, precision, utcInstant: false);
        return (source, MySqlJsonTemporal.InvalidResult(source, store));
    }

    private sealed record Result(string Store, string Availability, string Lowering, string? Codec = null,
        bool Numeric = false, bool CalendarDate = false, int? NarrowPrecision = null);

    private static Result? Resolve(SqlTypeDescriptor source, SqlTypeDescriptor target, bool query, SqlProfile profile)
    {
        if (target == SqlTypes.DecimalInteger.Descriptor || target == SqlTypes.NullableDecimalInteger.Descriptor)
        {
            if (!ExactInteger(source) && DeclaredDecimal(source) is not { Scale: 0 }) return null;
            string codec = profile.Family == DatabaseFamily.MySql ? "mysql.decimal-integer.exact.v1" : "mariadb.decimal-integer.exact.v1";
            return new("DECIMAL(65,0)", "json-path.constructed-integer", "document.mysql-family.constructed-integer", codec, true);
        }
        if (target == SqlTypes.Decimal.Descriptor || target == SqlTypes.NullableDecimal.Descriptor)
        {
            // DECIMAL(65,28) holds every System.Decimal and every fixed-width integer.
            // A BigInteger source may have more integral digits than this wire allows.
            bool knownDecimal = source == SqlTypes.Decimal.Descriptor || source == SqlTypes.NullableDecimal.Descriptor ||
                DeclaredDecimal(source).HasValue;
            if (!knownDecimal && (source.Id.Value == "decimal-integer" || !ExactInteger(source))) return null;
            return new("DECIMAL(65,28)", "json-path.constructed-decimal", "document.mysql-family.constructed-decimal", Numeric: true);
        }
        if (UtcPrecision(target) is int output)
        {
            if (UtcPrecision(source) is not int input || profile.Settings.GetValueOrDefault("time_zone") != "+00:00")
                return null;
            return new(FormattableString.Invariant($"DATETIME({output})"), "json-path.constructed-utc",
                "document.mysql-family.constructed-utc", "clock.utc-datetime", NarrowPrecision: input > output ? output : null);
        }
        var optional = MySqlJsonTemporal.Optional(target) ?? target;
        if (!query || MySqlJsonTemporal.Store(optional) is not { } store) return null;
        string? inputStore = MySqlJsonTemporal.Store(MySqlJsonTemporal.Optional(source) ?? source);
        bool calendarDate = inputStore == "DATE" && store.StartsWith("DATETIME(", StringComparison.Ordinal) ||
            store == "DATE" && inputStore?.StartsWith("DATETIME(", StringComparison.Ordinal) == true;
        var sourceType = MySqlJsonTemporal.Optional(source) ?? source;
        int? narrowPrecision = null;
        if (!calendarDate && sourceType != optional)
        {
            if (sourceType.Facets.Precision is not (>= 0 and <= 6) ||
                optional.Facets.Precision is not int precision ||
                (sourceType with { Facets = sourceType.Facets with { Precision = precision } }) != optional)
                return null;
            if (sourceType.Facets.Precision > precision) narrowPrecision = precision;
        }
        return new(store, "json-query.constructed-temporal", "document.mysql-family.constructed-temporal",
            CalendarDate: calendarDate, NarrowPrecision: narrowPrecision);
    }

    private static JsonNumberTarget? DeclaredDecimal(SqlTypeDescriptor source)
    {
        var optional = source.Nullability == SqlNullability.NonNull ? JsonNumberTarget.OptionalNumber(source) : source;
        return JsonNumberTarget.FacetedDecimal(optional);
    }

    internal static int? UtcPrecision(SqlTypeDescriptor type)
    {
        if (type.Facets.Precision is not int precision || precision is < 0 or > 6) return null;
        var full = type with { Facets = type.Facets with { Precision = 6 } };
        return full == SqlTypes.TimestampTz.Descriptor || full == SqlTypes.NullableTimestampTz.Descriptor ? precision : null;
    }

    private static bool ExactInteger(SqlTypeDescriptor source) => FixedWidthInteger(source) ||
        source == SqlTypes.DecimalInteger.Descriptor || source == SqlTypes.NullableDecimalInteger.Descriptor;

    internal static bool FixedWidthInteger(SqlTypeDescriptor source) =>
        source == SqlTypes.Int8.Descriptor || source == SqlTypes.NullableInt8.Descriptor ||
        source == SqlTypes.UInt8.Descriptor || source == SqlTypes.NullableUInt8.Descriptor ||
        source == SqlTypes.Int16.Descriptor || source == SqlTypes.NullableInt16.Descriptor ||
        source == SqlTypes.UInt16.Descriptor || source == SqlTypes.NullableUInt16.Descriptor ||
        source == SqlTypes.Int32.Descriptor || source == SqlTypes.NullableInt32.Descriptor ||
        source == SqlTypes.UInt32.Descriptor || source == SqlTypes.NullableUInt32.Descriptor ||
        source == SqlTypes.Int64.Descriptor || source == SqlTypes.NullableInt64.Descriptor ||
        source == SqlTypes.UInt64.Descriptor || source == SqlTypes.NullableUInt64.Descriptor;

    private static KordaOrmException Unsupported() => new("KORM-DIALECT-001", "document.json-table-path.default-scope",
        "A constructed SQL/JSON fallback requires a typed literal, parameter or visible column.");
}
