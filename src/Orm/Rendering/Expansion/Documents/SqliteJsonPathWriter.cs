namespace Korda.Orm;

// The pinned JSONValue/JSONQuery SQLite visitors extract a JSON1 path but omit explicit
// outcome options. Keep the JSON lexeme until the requested return type is known.
internal static class SqliteJsonPathWriter
{
    internal static void Write(JsonConstructionNode node, ISqlWriter writer)
    {
        if (writer.Profile.MinimumVersion < new Version(3, 45) || writer.Profile.MaximumExclusive > new Version(4, 0, 0, 0)
            || !writer.Profile.Settings.TryGetValue("json", out var json) || json != "required")
            throw Reject("profile", "This lowering requires the SQLite 3.45 JSON1 profile.");
        bool query = node.Operation == FunctionId.JsonQuery;
        // SQL may still yield NULL for a required CLR target. Preserve the declared
        // descriptor so the ordinary result codec enforces that boundary on read.
        bool text = node.ResultType == SqlTypes.NullableText.Descriptor || node.ResultType == SqlTypes.Text.Descriptor;
        int? width = JsonConstructorResult.CharacterLimit(node.ResultType);
        bool binary = JsonConstructorResult.Binary(node.ResultType);
        bool scalarWire = !query && text || width.HasValue || binary;
        bool boolean = node.ResultType == SqlTypes.NullableBoolean.Descriptor || node.ResultType == SqlTypes.Boolean.Descriptor;
        bool bigInteger = node.ResultType == SqlTypes.DecimalInteger.Descriptor || node.ResultType == SqlTypes.NullableDecimalInteger.Descriptor;
        var bounds = SqliteJsonIntegerWriter.Bounds(bigInteger ? SqlTypes.Int64.Descriptor : node.ResultType);
        var defaultPrecision = node.ResultType with { Facets = node.ResultType.Facets with { Precision = 6 } };
        bool interval = (node.ResultType.Facets.Precision ?? 6) is >= 0 and <= 6 &&
            (defaultPrecision == SqlTypes.NullableDayToSecond.Descriptor || defaultPrecision == SqlTypes.DayToSecond.Descriptor);
        bool integral = boolean || bounds.HasValue || interval;
        bool uuid = node.ResultType == SqlTypes.NullableUuid.Descriptor || node.ResultType == SqlTypes.Uuid.Descriptor;
        var temporal = SqliteJsonTemporalReturning.Target(node.ResultType);
        bool single = node.ResultType == SqlTypes.NullableFloat32.Descriptor || node.ResultType == SqlTypes.Float32.Descriptor;
        bool floating = single || node.ResultType == SqlTypes.NullableFloat64.Descriptor || node.ResultType == SqlTypes.Float64.Descriptor;
        var decimalResult = SqliteJsonDecimalResult.For(node.ResultType);
        bool typedScalar = integral || uuid || temporal is not null || floating || decimalResult is not null;
        if (!text && !typedScalar && !scalarWire && node.ResultType != Sql.NullableJsonType.Descriptor && node.ResultType != Sql.JsonType.Descriptor)
            throw Reject("returning", "This returning descriptor is unavailable for the selected SQLite SQL/JSON operation.");
        if (node.Arguments is not [var document, var path] || SqlSemanticBuilder.RelationalFieldType(path) != SqlTypes.Text.Descriptor)
            throw Reject("path", "The SQL/JSON path requires a non-null text operand.");
        var pathNode = path as LiteralNode;
        var boundPath = path as ParameterNode;
        bool rowPath = pathNode is null && boundPath is null && CanEvaluateScalarInput(path);
        bool dynamicPath = boundPath is not null || rowPath;
        bool strict = false;
        IReadOnlyList<SqliteJsonSequenceWriter.Step> steps = [];
        if (pathNode?.Value is TypedLiteral.TextValue literal)
            steps = SqliteJsonSequenceWriter.Parse(literal.Value, out strict) ??
                throw Reject("path", "The SQLite renderer supports fixed members, object wildcards, array indices, ordered index ranges, array wildcards, existence, item-type, null, Boolean, numeric and text filters, and type(), size(), abs(), floor(), ceiling(), string(), boolean(), integer() and bigint() item methods.");
        else if (!dynamicPath)
            throw Reject("path", "The SQLite SQL/JSON path requires a literal, a bound text parameter or a scalar text expression with proven row evaluation.");
        // These selectors and filters keep the chosen stored JSON lexeme intact.
        // A method that synthesizes a new item requires its own conversion rule.
        bool storedChoice = (bigInteger || floating && !query) && SqliteJsonFixedInput.StoredNumericChoice(document);
        bool storedInteger = bigInteger && (storedChoice || document is LiteralNode or ColumnNode or ParameterNode { ConversionId: null }) &&
            (dynamicPath || steps.All(step => step.Kind is '.' or '[' or '*' or 'o' or 'r' || SqliteJsonFilter.IsFilter(step)));
        if (bigInteger && !storedInteger && !SqliteJsonIntegerWriter.FitsSqliteInteger(document, steps, dynamicPath))
            throw Reject("integer-domain", "The SQLite arbitrary integer codec requires an input proven to fit its signed 64-bit storage.");
        bool decimalStrings = decimalResult is not null && !query && (dynamicPath ||
            !SqliteJsonFloatingResult.EndsInNumber(steps) && !SqliteJsonFloatingResult.Proves(document, steps));
        bool temporalChoice = false;
        bool convertsCalendar = false;
        bool temporalDocument = false;
        JsonTemporalMemberConstraint? boundTemporalMember = null;
        bool fromTable = false;
        bool? frozenProjection = (temporal is not null || interval) && document is ParameterNode { ConversionId: null, Constraint: ParameterValueConstraint.None } &&
            writer is RenderContext ctx ? ctx.FrozenProjectionRuns(node, out fromTable) : null;
        // A database table can be empty. A frozen DATE with an absolute member
        // is safe in either case; a possible dependency on session context is not proof
        // that a row will evaluate the projection.
        bool conditionalDate = fromTable && temporal?.Kind == "date" && !dynamicPath && !strict && steps is [{ Kind: '.' }];
        bool rowDate = (fromTable || frozenProjection == false) && temporal?.Kind == "date" && path is ColumnNode { ConversionId: null } &&
            (!query || node.Wrapper is JsonWrapper.Default or JsonWrapper.Without);
        if (rowDate)
            boundTemporalMember = new(null, node.ResultType, query) { UnwrappedQuery = query };
        else if (frozenProjection.HasValue || conditionalDate)
        {
            if (!dynamicPath && !strict && steps is [{ Kind: '.', Path: var memberPath }])
                boundTemporalMember = new(SqliteJsonFixedInput.MemberName(memberPath), node.ResultType, query);
            else if (pathNode?.Value is TypedLiteral.TextValue fixedPath && SqliteMemberIndexPath.Accepts(fixedPath.Value, allowArrayWildcard: true))
                boundTemporalMember = new(null, node.ResultType, query) { LiteralPath = fixedPath.Value };
            else if (boundPath is { ConversionId: null, Constraint: ParameterValueConstraint.None })
                boundTemporalMember = new(null, node.ResultType, query) { PathSlot = boundPath.Slot };
            if (boundTemporalMember is not null && query && node.Wrapper is JsonWrapper.Default or JsonWrapper.Without)
                boundTemporalMember = boundTemporalMember with { UnwrappedQuery = true };
        }
        bool literalTemporal = false;
        bool absoluteDate = false;
        bool serializedDateWhitespace = false;
        bool invalidTemporal = false;
        SqlNode? normalizedTemporal = null;
        // Wrapping multiple numbers changes the text consumed by a temporal parser.
        // Strict member/index steps never implicitly unwrap an array.
        bool boundedIntegerItem = !dynamicPath && SqliteJsonIntegerWriter.EndsInInteger(steps, includeInt64: false);
        bool integerTemporal = temporal?.Kind is ("date" or "timestamp" or "time") && boundedIntegerItem &&
            (!query || node.Wrapper is JsonWrapper.Default or JsonWrapper.Without || steps is [{ Kind: 's' }] ||
             strict && steps.All(step => step.Kind is '.' or '[' or 's' or 'i' || SqliteJsonFilter.IsFilter(step)));
        bool storedDate = temporal?.Kind == "date" && !dynamicPath &&
            SqliteJsonFixedInput.Select(document, steps, allowRowColumns: true) is ColumnNode { ConversionId: null } column &&
            SqliteJsonTemporalReturning.Target(column.Type)?.Kind == "date";
        bool wideInterval = interval && !boundedIntegerItem && !dynamicPath && SqliteJsonIntegerWriter.EndsInInteger(steps, includeInt64: true);
        bool nontemporalItem = (temporal is not null || interval) && !dynamicPath && SqliteJsonTemporalReturning.RejectsSequenceItems(steps);
        var fixedInterval = interval && !dynamicPath ? SqlJsonIntervalLiteral.Select(document, steps, strict, query,
            node.ResultType.Facets.Precision ?? 6) : null;
        bool constructedInterval = interval && (query
            ? !dynamicPath && SqliteJsonIntegerWriter.SelectsIntegralScalar(document, steps)
            : SqliteJsonIntegerWriter.IntegralConstructor(document, steps, dynamicPath));
        bool intervalArrays = query && interval && !constructedInterval && SqliteJsonIntegerWriter.IntegerArraySequence(document, steps, dynamicPath);
        if (interval && boundTemporalMember is null && !boundedIntegerItem && !wideInterval && !nontemporalItem && fixedInterval is null && !constructedInterval && !intervalArrays)
            throw Reject("returning", "The selected item does not establish an elapsed-time result.");
        if (temporal is not null && boundTemporalMember is null && !integerTemporal && !storedDate && !nontemporalItem && (dynamicPath || !temporal.Proves(document, steps, out temporalChoice, out convertsCalendar)))
        {
            // A literal root, container or missing member has the same outcome
            // as the identical bound selector. Methods may change the item type.
            if (dynamicPath || steps.All(step => step.Kind is '.' or '['))
            {
                temporalDocument = temporal.ProvesDocument(document, query, out convertsCalendar);
                literalTemporal = !temporalDocument && SqliteJsonLiteralInput.Proves(document, steps, dynamicPath,
                    item => SqliteJsonLiteralInput.Temporal(item, temporal.Kind), singletonArraysOnly: query);
                absoluteDate = !temporalDocument && !literalTemporal && temporal.Kind == "date" &&
                    SqliteJsonAbsoluteDate.Proves(document, steps, dynamicPath, query, out serializedDateWhitespace);
                if (!temporalDocument && !literalTemporal && !absoluteDate)
                    normalizedTemporal = SqliteJsonTemporalLiteral.Normalize(document, steps, dynamicPath, query, temporal);
            }
            if (!temporalDocument && !literalTemporal && !absoluteDate && normalizedTemporal is null)
            {
                var context = dynamicPath ? null : SqliteJsonTemporalLiteral.ConversionRestriction(document, steps, query, temporal.Kind);
                invalidTemporal = context == "invalid-temporal-literal";
                if (context is not null && !invalidTemporal)
                {
                    var capabilities = writer.Profile.Rules?.DescribeCapabilities(writer.Profile) ?? ExpansionCatalog.Describe(writer.Profile);
                    string receiver = query ? "json-query" : "json-value";
                    string variant = "sqlite." + receiver + "." + context;
                    string reason = "document.sqlite.json-path." + context;
                    if (capabilities.Find("document." + receiver, variant) is { State: SqlCapabilityState.Unsupported } selected &&
                        selected.ReasonId == reason && capabilities.Find("document.returning", variant) is { State: SqlCapabilityState.Unsupported } result &&
                        result.ReasonId == reason)
                        throw Reject(context, "The selected temporal input needs a context setting unavailable in this SQLite profile.");
                }
                if (!invalidTemporal)
                    throw Reject("temporal-domain", "This temporal conversion needs a JSON member or element constructed from a typed date, time, local timestamp or UTC timestamp.");
            }
        }
        // JSON_QUERY converts the serialized item. A selected JSON string still
        // has its quotes, including "NaN". Only a JSON number reaches the binary converter.
        bool numericPath = floating && SqliteJsonFloatingResult.EndsInNumber(steps);
        bool usesOriginalNumber = floating && (query || numericPath);
        bool chosenFloat = usesOriginalNumber && SqliteJsonFloatingResult.StoredChoice(document);
        bool storedFloat = chosenFloat || usesOriginalNumber && document is (LiteralNode or ParameterNode or ColumnNode or NamedFunctionNode);
        bool storedValueFloat = floating && !query && !numericPath && (storedChoice || document is ParameterNode { ConversionId: null } or ColumnNode) &&
            (dynamicPath || steps.All(step => step.Kind is '.' or '['));
        storedFloat |= storedValueFloat;
        bool filteredQueryFloat = storedFloat && query && !numericPath &&
            steps.Any(step => step.Kind is not ('.' or '[' or '*' or 'o' or 'r'));
        bool integerInput = floating && !storedFloat && SqliteJsonIntegerWriter.IntegralConstructor(document, steps, dynamicPath);
        bool integralFloat = false;
        bool literalFloat = false;
        bool literalNumberText = false;
        if (floating && !storedFloat && (dynamicPath || !SqliteJsonFloatingResult.Proves(document, steps)))
        {
            integralFloat = integerInput;
            if (!integralFloat && !query && (dynamicPath || steps.All(step => step.Kind is '.' or '[')))
            {
                literalFloat = SqliteJsonLiteralInput.Proves(document, steps, dynamicPath, SqliteJsonLiteralInput.Number);
                literalNumberText = !literalFloat && SqliteJsonLiteralInput.Proves(document, steps, dynamicPath, SqliteJsonLiteralInput.NumericScalar);
                literalFloat |= literalNumberText;
            }
            if (!integralFloat && !literalFloat)
                throw Reject("floating-domain", "SQLite needs a proven numeric JSON input to preserve floating precision, overflow and NaN.");
        }
        var inputType = SqlSemanticBuilder.RelationalFieldType(document);
        if (inputType != Sql.JsonType.Descriptor && inputType != Sql.NullableJsonType.Descriptor)
            throw Reject("input", "The input requires the declared JSON text storage representation.");
        // A changing scalar requires a proven outer row. A fixed constructor
        // or repeatable scalar can be reused across rows without changing it.
        if ((!floating || storedFloat || integralFloat || literalFloat) && !SqlSemanticBuilder.Effects(document).CanDuplicate && !CanEvaluateScalarInput(document))
            throw Reject("evaluation", "The document requires per-row evaluation without a proven outer column reference.");
        if (!LazyFallback(node.OnEmpty) || !LazyFallback(node.OnError))
            throw Reject("default", "This fallback requires an unverified SQL evaluation phase.");
        if (!query && node.Wrapper != JsonWrapper.Default)
            throw Reject("wrapper", "A JSON_VALUE result cannot have an array wrapper.");

        var emptyRule = PolicyRule(node.OnEmpty.Policy, "empty");
        var errorRule = PolicyRule(node.OnError.Policy, "error");
        bool requiredResult = node.Returning?.Nullability == SqlNullability.NonNull;
        bool utcResult = temporal?.Kind == "timestamptz";
        bool narrowInteger = bounds.HasValue && node.ResultType.Id.Value is "int8" or "uint8" or "uint16" or "uint32";
        if (interval || integerTemporal || storedDate || convertsCalendar || boundTemporalMember is not null || requiredResult || utcResult || temporalDocument || temporalChoice || narrowInteger || bigInteger || decimalResult is not null || storedValueFloat || filteredQueryFloat || chosenFloat || query && scalarWire ||
            literalFloat || literalTemporal || normalizedTemporal is not null || absoluteDate || invalidTemporal || nontemporalItem || integralFloat || emptyRule is not null || errorRule is not null)
        {
            var capabilities = writer.Profile.Rules?.DescribeCapabilities(writer.Profile) ?? ExpansionCatalog.Describe(writer.Profile);
            if (requiredResult) RequireResult("required-result", "document.sqlite.json1-required-result");
            if (query && width.HasValue) RequireResult("serialized-bounded-text", "document.sqlite.json1-serialized-result");
            if (query && binary) RequireResult("serialized-binary", "document.sqlite.json1-serialized-result");
            if (literalFloat) RequireResult((literalNumberText ? "literal-scalar-number." : "literal-number.") + (single ? "float32" : "float64"),
                single ? "document.sqlite.json1-serialized-number-to-binary32" : "document.sqlite.json1-serialized-number-to-binary64");
            if (boundTemporalMember is not null && temporal is not null)
            {
                string source = rowDate ? "frozen-document-row-date" :
                    (boundTemporalMember.Name is null ? "bound-path-" : "bound-member-") + temporal.Kind;
                RequireResult(source, "document.sqlite.json1-typed-temporal");
            }
            if (fixedInterval.HasValue) RequireResult("literal-interval-day-second", "document.sqlite.json1-literal-interval");
            else if (interval && boundTemporalMember is not null) RequireResult("bound-interval-day-second", "document.sqlite.json1-bound-interval");
            else if (intervalArrays) RequireResult("constructed-array-interval", "document.sqlite.json1-array-interval");
            else if (constructedInterval) RequireResult("constructed-integer-interval", "document.sqlite.json1-integer-interval");
            else if (interval) RequireResult(nontemporalItem ? "noninterval-items" : wideInterval ? "bigint-interval-day-second" : "integer-interval-day-second",
                nontemporalItem ? "document.sqlite.json1-interval-conversion-error" : "document.sqlite.json1-integer-interval");
            if (storedDate) RequireResult("date-column", "document.sqlite.json1-typed-temporal");
            if (integerTemporal) RequireResult("integer-" + temporal!.Kind, "document.sqlite.json1-typed-temporal");
            if (convertsCalendar) RequireResult("constructed-calendar", "document.sqlite.json1-typed-temporal");
            if (invalidTemporal) RequireResult("invalid-temporal-literal", "document.sqlite.json1-typed-temporal");
            if (temporal is not null && nontemporalItem) RequireResult("nontemporal-item", "document.sqlite.json1-typed-temporal");
            if (normalizedTemporal is not null)
            {
                if (SqliteJsonFixedInput.IsChoice(document)) RequireResult("literal-temporal-choice", "document.sqlite.json1-typed-temporal");
                if (temporal!.Kind == "date") RequireResult("literal-absolute-date", "document.sqlite.json1-absolute-date");
                else if (utcResult) RequireResult("literal-offset-instant", "document.sqlite.json1-explicit-offset-instant");
                else RequireResult("literal-local-" + temporal!.Kind, "document.sqlite.json1-local-clock");
            }
            if (absoluteDate) RequireResult("literal-absolute-date", "document.sqlite.json1-absolute-date");
            if (literalTemporal) RequireResult("literal-temporal-path", "document.sqlite.json1-typed-temporal");
            if (integralFloat) RequireResult(single ? "integral-constructor.float32" : "integral-constructor.float64",
                single ? "document.sqlite.json1-serialized-number-to-binary32" : "document.sqlite.json1-serialized-number-to-binary64");
            if (chosenFloat)
            {
                string shape = query ? "stored-choice" : "number-filtered-choice";
                RequireResult(shape + (single ? ".float32" : ".float64"),
                    single ? "document.sqlite.json1-serialized-number-to-binary32" : "document.sqlite.json1-serialized-number-to-binary64");
            }
            if (storedValueFloat) RequireResult((storedChoice ? "stored-choice-scalar." : "stored-scalar.") + (single ? "float32" : "float64"),
                single ? "document.sqlite.json1-stored-scalar-to-binary32" : "document.sqlite.json1-stored-scalar-to-binary64");
            if (filteredQueryFloat) RequireResult(single ? "stored-filter-or-method.float32" : "stored-filter-or-method.float64",
                single ? "document.sqlite.json1-serialized-number-to-binary32" : "document.sqlite.json1-serialized-number-to-binary64");
            if (decimalResult is not null)
            {
                string shape = decimalResult.Precision.HasValue ? "bounded-decimal" : "unbounded-decimal";
                RequireResult(query ? shape : (decimalStrings ? "scalar-" : "numeric-") + shape, decimalResult.Precision.HasValue ?
                    "document.sqlite.json1-bounded-decimal" : "document.sqlite.json1-unbounded-decimal");
            }
            if (bigInteger) RequireResult(storedChoice && storedInteger ? "stored-choice-decimal-integer" :
                storedInteger ? "stored-decimal-integer" : "bounded-decimal-integer", "document.sqlite.json1-integer-carrier");
            if (narrowInteger) RequireResult("checked-" + node.ResultType.Id.Value, "document.sqlite.json1-checked-integer");
            if (temporalDocument) RequireResult(query ? "singleton-temporal-path" : "homogeneous-temporal-path", "document.sqlite.json1-typed-temporal");
            if (temporalChoice) RequireResult("typed-temporal-choice", "document.sqlite.json1-typed-temporal");
            if (utcResult) RequireResult("typed-utc-timestamp", "document.sqlite.json1-typed-temporal");
            void RequireResult(string shape, string rule)
            {
                string receiver = query ? "json-query" : "json-value";
                string availability = "sqlite." + receiver + "." + shape;
                if (!ExpansionLowering.Emulated(capabilities, "document." + receiver, availability, rule, ExpansionPhase.Dialect) ||
                    !ExpansionLowering.Emulated(capabilities, "document.returning", availability, rule, ExpansionPhase.Dialect))
                    throw Reject("returning", "The selected SQLite profile does not declare this result shape.");
            }
            RequireRule(emptyRule);
            RequireRule(errorRule);

            void RequireRule((string Operation, string Rule)? selected)
            {
                if (selected is { } entry && !ExpansionLowering.Emulated(capabilities, entry.Operation, "default",
                        entry.Rule, ExpansionPhase.Dialect))
                    throw Reject("profile", "The SQLite profile does not declare the requested SQL/JSON outcome rule.");
            }
        }

        // SQL NULL denotes a missing path. Distinct markers denote JSON null and an error.
        // REAL results and fallbacks can equal numeric 0 or 1. BLOB markers avoid any
        // conversion or loss of precision before the final NULLIF. Other results stay TEXT.
        string jsonNull = floating ? "X'00'" : "0";
        string failure = floating ? "X'01'" : "1";
        if (integral) writer.Write("CAST(");
        const string invalidDocument = "typeof(d)<>'text' OR instr(d,char(0))<>0 OR NOT json_valid(d)";
        writer.Write("nullif(coalesce(nullif(coalesce((SELECT ");
        if (!rowPath)
            writer.Write($"CASE WHEN d IS NULL THEN {jsonNull} WHEN {invalidDocument} THEN {failure} ");
        else
            // A column path has no Bind phase. Validate its grammar before a SQL NULL
            // document or its outcome policies can hide an unsupported row value.
            writer.Write($"CASE WHEN bound_path IS NULL THEN {jsonNull} ELSE (SELECT CASE WHEN failed=2 THEN " +
                $"json_extract('[]','KORDA-SQLITE-JSON-COLUMN-PATH') WHEN d IS NULL THEN {jsonNull} WHEN {invalidDocument} THEN {failure} ");
        // A numeric item method consumes the root scalar under its own checked
        // conversion and ON ERROR policy. A container can still hide an invalid
        // number in another member before the method is evaluated.
        if (node.Returning is not null && !SqliteJsonLiteralInput.PortableDocument(document))
        {
            bool numericItemAtRoot = !dynamicPath && steps.Count > 0 && SqliteJsonItemMethods.ConvertsNumericItem(steps[0].Kind);
            SqliteJsonInputDomain.WriteFailureCases(writer,
                preserveEmbeddedNul: !floating && !bigInteger && decimalResult is null && temporal is null && !interval,
                numericItemAtRoot);
        }
        if (!rowPath) writer.Write("ELSE (SELECT CASE ");
        bool wrapsMany = query && (!typedScalar || intervalArrays) && node.Wrapper is JsonWrapper.Unconditional or JsonWrapper.Conditional;
        var methods = SqliteJsonItemMethods.For(steps);
        if (dynamicPath || strict || methods.NeedsErrors) writer.Write($"WHEN failed THEN {failure} ");
        bool serializeText = query && (text || width.HasValue || binary);
        if (wrapsMany && intervalArrays)
        {
            writer.Write("WHEN many IS NOT NULL THEN ");
            SqliteJsonIntegerWriter.WriteIntervalArray("many", writer);
            writer.Write(" ELSE ");
        }
        else if (wrapsMany && serializeText) writer.Write("WHEN many IS NULL AND j IS NULL THEN NULL ELSE ");
        else writer.Write(wrapsMany ? "WHEN many IS NOT NULL THEN many ELSE " : $"WHEN many IS NOT NULL THEN {failure} ELSE ");
        if (query && !typedScalar)
        {
            string item = node.Wrapper == JsonWrapper.Unconditional ? "'[' || j || ']'" : "j";
            if (serializeText)
            {
                string selected = wrapsMany ? $"coalesce(many,{item})" : item;
                if (width.HasValue || binary) SqliteJsonScalarWire.WriteQuery(selected, width, binary, writer);
                else SqliteJsonQueryText.Write(selected, writer);
            }
            else writer.Write(item);
        }
        else if (scalarWire)
        {
            writer.Write("CASE WHEN j IS NULL THEN NULL ELSE ");
            SqliteJsonScalarWire.Write(width, binary, writer);
            writer.Write(" END");
        }
        else if (fixedInterval is { } selected)
            writer.Write(selected.Match switch
            {
                SqlJsonFixedMatch.SqlNull => jsonNull,
                SqlJsonFixedMatch.Empty => "NULL",
                SqlJsonFixedMatch.Error => failure,
                _ => "'" + selected.Microseconds.ToString(System.Globalization.CultureInfo.InvariantCulture) + "'"
            });
        else if (interval && boundTemporalMember is not null)
            SqliteJsonBoundInterval.Write(query, node.ResultType.Facets.Precision ?? 6, writer);
        else if (intervalArrays) SqliteJsonIntegerWriter.WriteIntervalArray("j", writer);
        else if (wideInterval || constructedInterval)
            SqliteJsonIntegerWriter.WriteInterval(query, constructedInterval, writer);
        // Each checked Int32 provides whole seconds and fits the microsecond codec.
        // Several wrapped integers repeat the seconds field and follow ON ERROR.
        else if (interval && !nontemporalItem) writer.Write("CASE WHEN j IS NULL THEN NULL ELSE CAST(CAST(j AS INTEGER) * 1000000 AS TEXT) END");
        else if (storedDate) SqliteJsonTemporalReturning.WriteDateColumn(query, writer);
        else if (integerTemporal) temporal!.WriteInteger(writer);
        else if (boundTemporalMember is not null) temporal!.WriteBoundMember(query, writer);
        else if (absoluteDate) SqliteJsonAbsoluteDate.Write(query, serializedDateWhitespace, writer);
        else if (temporal is not null && !nontemporalItem && !invalidTemporal) temporal.WriteValue(query, temporalDocument || literalTemporal || normalizedTemporal is not null, normalizedTemporal is not null, convertsCalendar, writer);
        else if (nontemporalItem && !query)
            writer.Write($"CASE WHEN j IS NULL THEN NULL WHEN json_type(j)='null' THEN {jsonNull} ELSE {failure} END");
        else if (nontemporalItem || invalidTemporal || query && node.Wrapper == JsonWrapper.Unconditional)
            writer.Write($"CASE WHEN j IS NULL THEN NULL ELSE {failure} END");
        else if (storedInteger) SqliteJsonStoredInteger.Write(query, writer);
        else if (decimalResult is not null) decimalResult.Write(query, decimalStrings, writer);
        else if (floating)
        {
            string kinds = storedValueFloat || literalNumberText ? "'integer','real','text'" : "'integer','real'";
            string number;
            if (storedValueFloat) number = single ? SqliteJsonFloatingNumber.StoredSingle : SqliteJsonFloatingNumber.StoredDouble;
            else if (literalNumberText) number = single ? SqliteJsonFloatingNumber.ScalarSingle : SqliteJsonFloatingNumber.ScalarDouble;
            else if (single) number = integerInput ? SqliteJsonFloatingNumber.IntegralSingle : SqliteJsonFloatingNumber.Single;
            else number = storedFloat || literalFloat ? SqliteJsonFloatingNumber.Double : "CAST((j ->> '$') AS REAL)";
            writer.Write($"CASE WHEN j IS NULL THEN NULL WHEN json_type(j)='null' THEN {(query ? failure : jsonNull)} " +
                $"WHEN json_type(j) IN ({kinds}) THEN {number} ELSE {failure} END");
        }
        else if (typedScalar)
        {
            // JSON_QUERY coerces the serialized JSON item. Quoted strings and the JSON
            // null token are invalid typed inputs, including a singleton null.
            if (query) writer.Write("CASE WHEN json_type(j) IN ('text','null') THEN 1 ELSE ");
            if (boolean) writer.Write(BooleanValue);
            else if (uuid) writer.Write(UuidValue);
            else SqliteJsonIntegerWriter.Write(bounds!.Value, writer);
            if (query) writer.Write(" END");
        }
        else
        {
            writer.Write("CASE json_type(j) WHEN 'null' THEN 0 WHEN 'array' THEN 1 WHEN 'object' THEN 1 ");
            writer.Write("ELSE j END");
        }
        // OFFSET prevents flattening: the document and extracted item each evaluate once.
        // The derived-table aliases aren't in scope inside their input SELECTs.
        writer.Write(" END FROM (");
        if (!dynamicPath) SqliteJsonSequenceWriter.Write(steps, pathNode!, strict, methods, wrapsMany, writer);
        else SqliteJsonBoundSequence.Write(wrapsMany, rowPath, writer, arrayWildcard: rowDate || boundTemporalMember?.PathSlot is not null);
        writer.Write(")) END FROM (SELECT ");
        if ((frozenProjection == true || conditionalDate || rowDate && frozenProjection != false) && boundTemporalMember is not null && writer is RenderContext parameterWriter && document is ParameterNode sourceParameter)
            writer.Write(parameterWriter.NextParameter(sourceParameter.Slot, -1, sourceParameter.Type,
                rowDate ? ParameterValueConstraint.SqliteJsonRowPathDate :
                conditionalDate ? ParameterValueConstraint.SqliteJsonConditionalDateMember : ParameterValueConstraint.SqliteJsonTemporalMember, boundTemporalMember));
        else writer.Visit(normalizedTemporal ?? document, 0);
        writer.Write(" AS d");
        if (dynamicPath)
        {
            writer.Write(", ");
            writer.Visit(boundPath is null ? path :
                boundPath with { Constraint = boundTemporalMember?.PathSlot is null ? ParameterValueConstraint.SqliteJsonMemberIndexPath :
                    frozenProjection == true ? ParameterValueConstraint.SqliteJsonTemporalPath : ParameterValueConstraint.None }, 0);
            writer.Write(" AS bound_path");
        }
        writer.Write(" LIMIT 1 OFFSET 0)), coalesce(");
        Outcome(node.OnEmpty, "empty");
        writer.Write($", {jsonNull})), {failure}), ");
        Outcome(node.OnError, "error");
        writer.Write($"), {jsonNull})");
        if (integral) writer.Write(" AS INTEGER)");

        void Outcome(DocumentOutcome outcome, string role)
        {
            switch (outcome.Policy)
            {
                case DocumentOnOutcome.Default:
                case DocumentOnOutcome.Null: writer.Write("NULL"); break;
                case DocumentOnOutcome.Value:
                    if (width is int limit) { SqliteJsonScalarWire.WriteWidthFallback(outcome.DefaultValue!, limit, writer); break; }
                    if (temporal is not null) { temporal.WriteFallback(outcome.DefaultValue!, writer); break; }
                    if (decimalResult is not null) { decimalResult.WriteFallback(outcome.DefaultValue!, writer); break; }
                    if (integral) writer.Write("CAST(");
                    writer.Visit(outcome.DefaultValue!, 0);
                    if (integral) writer.Write(" AS TEXT)");
                    break;
                case DocumentOnOutcome.EmptyArray or DocumentOnOutcome.EmptyObject when query && typedScalar:
                case DocumentOnOutcome.Error:
                    // SQLite RAISE() is limited to triggers. json() raises SQLITE_ERROR
                    // only when this selected branch is evaluated.
                    writer.Write("json('JSON path " + role + "')");
                    break;
                case DocumentOnOutcome.EmptyArray or DocumentOnOutcome.EmptyObject when query:
                    string emptyContainer = outcome.Policy == DocumentOnOutcome.EmptyArray ? "[]" : "{}";
                    if (width is < 2) writer.Write("json('JSON path " + role + "')");
                    else if (binary) writer.Write(emptyContainer == "[]" ? "X'5B5D'" : "X'7B7D'");
                    else writer.Write("'" + emptyContainer + "'");
                    break;
                default: throw Reject("outcome", "This outcome is not defined for the selected JSON operation.");
            }
        }

        KordaOrmException Reject(string kind, string message) =>
            new("KORM-DIALECT-001", "document.sqlite.json-path." + kind, message) { Profile = writer.Profile };
    }

    // JSON numbers use their original decimal lexeme. SQLite's conversion through REAL
    // would lose scale, precision and the distinction between 1e0 and 1.0e0.
    private static readonly string BooleanValue = $$"""
        CASE WHEN j IS NULL THEN NULL ELSE CASE json_type(j)
          WHEN 'null' THEN 0 WHEN 'true' THEN '1' WHEN 'false' THEN '0'
          WHEN 'object' THEN 1 WHEN 'array' THEN 1
          WHEN 'text' THEN (SELECT CASE
            WHEN word IN ('1','t','tr','tru','true','y','ye','yes','on') THEN '1'
            WHEN word IN ('0','f','fa','fal','fals','false','n','no','of','off') THEN '0' ELSE 1 END
            FROM (SELECT lower(trim(j ->> '$', char(9,10,11,12,13,32))) COLLATE BINARY AS word))
          ELSE (WITH {{SqliteJsonIntegerWriter.DecimalParts}}
            SELECT CASE WHEN exponent < fraction THEN 1 WHEN coefficient = '' THEN '0'
              WHEN coefficient = '1' AND NOT negative AND exponent = fraction THEN '1' ELSE 1 END FROM decimal_parts)
        END END
        """;

    // The underlying UUID reader consumes canonical D format. A valid input may use
    // braces and an optional hyphen after each complete four-hex-digit group.
    private static readonly string UuidValue = $$"""
        CASE WHEN j IS NULL THEN NULL WHEN json_type(j) = 'null' THEN 0 WHEN json_type(j) NOT IN ('integer','real','text') THEN 1
        ELSE (WITH RECURSIVE
          {{SqliteJsonIntegerWriter.DecimalParts}},
          word(value) AS (
            SELECT lower(j ->> '$') WHERE json_type(j) = 'text' UNION ALL
            SELECT coefficient || substr('00000000000000000000000000000000',1,exponent-fraction)
            FROM decimal_parts WHERE NOT negative AND length(coefficient) BETWEEN 1 AND 32
              AND exponent >= fraction AND exponent = 32 - length(coefficient) + fraction
          ),
          body(value) AS (
            SELECT CASE WHEN substr(value,1,1) = '{' AND substr(value,-1) = '}' THEN substr(value,2,length(value)-2) ELSE value END
            FROM word WHERE instr(value,char(0)) = 0 AND length(value) BETWEEN 32 AND 41
          ),
          groups(rest,digits,step) AS (
            SELECT value,'',0 FROM body UNION ALL
            SELECT substr(rest,5+(substr(rest,5,1)='-')),digits||substr(rest,1,4),step+1 FROM groups
            WHERE step < 8 AND length(rest)>=4 AND substr(rest,1,4) NOT GLOB '*[^0-9a-f]*'
              AND (step < 7 OR substr(rest,5,1)<>'-')
          )
          SELECT coalesce((SELECT substr(digits,1,8)||'-'||substr(digits,9,4)||'-'||substr(digits,13,4)||'-'||substr(digits,17,4)||'-'||substr(digits,21)
            FROM groups WHERE step=8 AND rest=''),1))
        END
        """;

    private static (string Operation, string Rule)? PolicyRule(DocumentOnOutcome policy, string role) => policy switch
    {
        DocumentOnOutcome.Null => ("document.null-on-" + role, "document.sqlite.json1-path-outcome"),
        DocumentOnOutcome.Error => ("document.error-on-" + role, "document.sqlite.json1-path-outcome"),
        DocumentOnOutcome.Value => ("document.default-on-" + role, "document.sqlite.json1-lazy-default"),
        _ => null
    };

    private static bool CanEvaluateScalarInput(SqlNode input)
    {
        // An aggregate with a direct outer argument keeps its original grouping
        // level inside the single-row derived table. A window or a constant-only
        // aggregate would instead run over the derived table's one row.
        if (input is AggregateCallNode { Operation: AggregateId.JsonArrayAgg or AggregateId.JsonObjectAgg } group &&
            group.Arguments.Any(HasOuterColumn)) return true;
        bool correlated = false;
        bool repeatable = ScalarInput(input);
        return repeatable || correlated && Scalar(input);

        bool ScalarInput(SqlNode operand)
        {
            switch (operand)
            {
                case ColumnNode:
                    correlated = true;
                    return true;
                case ScalarSubqueryNode { Query: SelectNode query }:
                    // A proven scalar query preserves its inner scope. A local child
                    // column alone does not correlate the containing expression.
                    if (!Scalar(operand)) return false;
                    correlated |= QuantifiedComparisons.OuterReferences(query).Count != 0;
                    return true;
                case JsonConstructionNode { Operation: FunctionId.JsonArray, Arguments: [QueryNode source] }:
                    // The array visitor already produces a scalar subquery. Keep that
                    // SELECT intact, with its own aggregate, ordering and correlation.
                    correlated |= QuantifiedComparisons.OuterReferences(source).Count != 0;
                    return true;
                case NullabilityNode { ConversionId: null }:
                case CaseNode { ConversionId: null }:
                case FunctionNode { Function: FunctionId.Coalesce, ConversionId: null, Distinct: false }:
                case JsonConstructionNode:
                    // These operations introduce no independent volatility. A fixed document
                    // inside a conditional can be reused even without an outer row reference.
                    // Inspect every operand, including conditions and unselected alternatives.
                    bool stableInputs = true;
                    foreach (var child in QueryExpressions.Children(operand)) stableInputs &= ScalarInput(child);
                    return stableInputs && Scalar(operand);
                default:
                    if (!Scalar(operand)) return false;
                    bool stableChildren = true;
                    foreach (var child in QueryExpressions.Children(operand)) stableChildren &= ScalarInput(child);
                    return stableChildren && SqlSemanticBuilder.Effects(operand).CanDuplicate;
            }
        }
    }

    private static bool HasOuterColumn(SqlNode argument) => argument switch
    {
        ColumnNode => true,
        QueryNode or ScalarSubqueryNode => false,
        _ => QueryExpressions.Children(argument).Any(HasOuterColumn)
    };

    // CASE/COALESCE are lazy for scalar values. An aggregate or window expression
    // may evaluate its arguments before the selected result branch, even outside a subquery.
    private static bool LazyFallback(DocumentOutcome outcome) =>
        outcome.Policy != DocumentOnOutcome.Value || outcome.DefaultValue is { } value && Scalar(value);

    private static bool Scalar(SqlNode node) => node switch
    {
        LiteralNode or ParameterNode or ColumnNode or TruthNode => true,
        AliasNode or NullabilityNode or CastNode or CaseNode or CompareNode or NullTestNode or
            NotNode or JunctionNode or ArithmeticNode or BetweenNode or LikeNode or PredicateNode =>
            QueryExpressions.Children(node).All(Scalar),
        // EXISTS has a query-local result even if the subquery yields many rows.
        // The enclosing CASE evaluates the whole subquery only in its selected arm.
        ExistsNode => true,
        FunctionNode call => SqlSemanticBuilder.TryBuiltInContext(call.Function) == FunctionCategory.Scalar && call.Arguments.All(Scalar),
        NamedFunctionNode { Category: FunctionCategory.Scalar } call => call.Arguments.All(Scalar),
        ScalarSubqueryNode { Query: SelectNode { From: null or TableNode, Projection.Length: 1,
            Joins.IsEmpty: true, GroupBy.IsEmpty: true, Having: null, Qualify: null, Windows.IsEmpty: true,
            Ctes.IsEmpty: true, LockClause: null } query } => ScalarDefault(query),
        JsonConstructionNode { Operation: FunctionId.JsonArray, Arguments: [QueryNode] } => true,
        JsonConstructionNode => QueryExpressions.Children(node).All(Scalar),
        _ => false
    };

    private static bool ScalarDefault(SelectNode query)
    {
        if (!RelationalValidator.ProvesSqliteAtMostOne(query)) return false;
        var operands = QueryExpressions.Children(query).Where(child => !ReferenceEquals(child, query.From)).ToArray();
        if (!operands.All(Scalar)) return false;
        var outer = QuantifiedComparisons.OuterReferences(query);
        if (outer.Count != 0)
            return query.Where is { } predicate && outer.Overlaps(QuantifiedComparisons.OuterReferences(predicate));

        // SQLite may reuse an uncorrelated scalar result throughout one statement.
        // Every operand must be repeatable and the selected row must be determined.
        if (!operands.All(child => SqlSemanticBuilder.Effects(child).CanDuplicate)) return false;
        if (query.Limit is LiteralNode { Value: TypedLiteral.IntegerValue { Value: 0 } } ||
            RelationalValidator.ProvesAtMostOne(query with { Limit = null }, requireNonNullKeyValues: true, acceptsKeyColumn: IsIntegerKey))
            return true;
        if (query.From is not TableNode table) return false;
        // A text UNIQUE index may override the column collation. Ordering by that
        // column alone can then tie distinct keys. Integer keys compare numerically.
        var order = query.OrderBy.Select(sort => sort.Expression).OfType<ColumnNode>()
            .Where(column => column.Relation == table.Relation && column.Name.Segments.Length == 1 &&
                IsIntegerKey(column))
            .Select(column => column.Name.Segments[0]).ToHashSet(StringComparer.Ordinal);
        return table.Keys.Any(key => !key.IsPartial && key.AllNotNull && key.Columns.All(order.Contains));

        static bool IsIntegerKey(ColumnNode column) => column.Type.Id.Value is "int16" or "int32" or "int64";
    }
}
