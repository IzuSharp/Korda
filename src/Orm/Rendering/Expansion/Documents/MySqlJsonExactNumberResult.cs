namespace Korda.Orm;

internal static class MySqlJsonExactNumberResult
{
    internal static bool TryWrite(JsonConstructionNode node, ISqlWriter writer)
    {
        if (node.Operation is FunctionId.JsonQuery or FunctionId.JsonValue && node.Arguments is [ColumnNode document, ColumnNode pathColumn])
            return MariaStoredJsonInteger.TryWrite(node, document, pathColumn, writer);
        if (node.Operation is not (FunctionId.JsonValue or FunctionId.JsonQuery) ||
            node.Arguments is not [ParameterNode or LiteralNode, var selector])
            return false;
        var target = node.Returning;
        bool integer = target == SqlTypes.DecimalInteger.Descriptor || target == SqlTypes.NullableDecimalInteger.Descriptor;
        if (!integer && target != SqlTypes.Decimal.Descriptor && target != SqlTypes.NullableDecimal.Descriptor)
            return false;
        bool wrapped = node.Operation == FunctionId.JsonQuery && node.Wrapper == JsonWrapper.Unconditional;
        var chain = selector is LiteralNode { Value: TypedLiteral.TextValue path } ?
            MySqlJsonMemberChain.Parse(path.Value, includeSimplePaths: true) : null;
        bool size = chain?.Steps is [.., MySqlJsonMemberChain.ItemMethod { Size: true }] &&
            chain.Steps.SkipLast(1).All(IsSelectionStep);
        var storedPath = selector is ColumnNode column && writer.Profile.Family == DatabaseFamily.MySql &&
            integer && !wrapped && MySqlStoredJsonPath.Table(node.Arguments[0], column, writer) is not null ? column : null;
        SqlNode? dynamicSelector = selector is ParameterNode parameter && parameter.Type == SqlTypes.Text.Descriptor ? parameter : storedPath;
        // An unconditional wrapper serializes every nonempty result as an array.
        // No serialized JSON array is a SQL numeric, even a singleton number.
        bool selection = dynamicSelector is not null || chain is not null && chain.Steps.All(IsSelectionStep);
        bool literalNumber = storedPath is null && !size && !wrapped && selection && node.Arguments[0] is LiteralNode &&
            MySqlJsonExactLiteral.Proves(node.Arguments[0], selector, integer, node.Operation == FunctionId.JsonQuery);
        bool checkedNumber = selection && !size && !wrapped && !literalNumber &&
            (node.Arguments[0] is ParameterNode || SqliteJsonLiteralInput.PortableDocument(node.Arguments[0]));
        bool checkedValue = checkedNumber && node.Operation == FunctionId.JsonValue;
        bool selectedNumber = literalNumber || checkedNumber;
        if (!size && !(selection && wrapped) && !selectedNumber)
            return false;

        var profile = writer.Profile;
        if (chain?.HasEscapedMember == true && profile.Settings.GetValueOrDefault("NO_BACKSLASH_ESCAPES") != "on")
            return false;
        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        string availability = (checkedValue ? "json-value.checked-" : checkedNumber ? "json-query.checked-" : literalNumber ? "json-path.literal-" : size ? "json-path.size-" : "json-query.wrapped-") +
            (integer ? "integer" : "decimal");
        if (storedPath is not null)
            availability = checkedValue ? "json-value.stored-path-integer" : "json-query.stored-path-integer";
        string lowering = checkedValue ? "document.mysql-family.checked-numeric-value" : checkedNumber ? "document.mysql-family.checked-number" :
            literalNumber ? "document.mysql-family.literal-number" : size ? "document.mysql-family.path-size" : "document.mysql-family.wrapped-number";
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", availability, lowering, ExpansionPhase.Dialect) ||
            integer && !capabilities.Require("document.returning", availability).RequiredCodecIds.Contains(
                profile.Family == DatabaseFamily.MySql ? "mysql.decimal-integer.exact.v1" : "mariadb.decimal-integer.exact.v1"))
            throw ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");
        MySqlJsonOutcomePolicy.Validate(node, writer);
        string store = integer ? "DECIMAL(65,0)" : "DECIMAL(65,28)";
        string prefix = MySqlJsonScalarScope.Prefix(node, writer, Unsupported);
        string alias = prefix + "j";
        string present = alias + ".present";
        bool validateInput = checkedNumber && node.Arguments[0] is ParameterNode;
        bool outerValidation = validateInput && profile.Family == DatabaseFamily.MySql;
        string inputAlias = prefix + "k_document_input";
        Action? writeInput = null;
        if (outerValidation)
        {
            // MySQL may evaluate a nested throwing CTE before an outer CASE.
            // Keep the overflow in the selected expression and bind the source once.
            writeInput = () => writer.Write(inputAlias + ".doc");
            writer.Write("(SELECT CASE WHEN ABS(");
            MySqlJsonNumericDocument.Write(writer, writeInput, MySqlJsonNumericDocument.Result.NumericStatus);
            writer.Write(")=0 THEN ");
        }
        else if (validateInput)
            writeInput = () => MySqlJsonNumericDocument.Write(writer,
                () => MySqlJsonScalarText.WriteDocumentText(node.Arguments[0], writer), MySqlJsonNumericDocument.Result.Document);
        if (storedPath is not null)
        {
            // PostgreSQL routes a NULL jsonpath to ON ERROR, after the complete
            // document has converted. A SQL NULL document still returns SQL NULL.
            MySqlStoredJsonPath.WritePathGuard(storedPath, writer, () =>
            {
                writer.Write("CASE WHEN ");
                MySqlJsonScalarText.WriteDocumentText(node.Arguments[0], writer, writeInput);
                writer.Write(" IS NULL THEN NULL ELSE ");
                Outcome(node.OnError, "COALESCE(CHAR_LENGTH(" + MySqlStoredJsonPath.Column(storedPath, writer) + "),0)");
                writer.Write(" END");
            });
        }
        writer.Write("(SELECT CAST(CASE WHEN " + present + "=0 THEN ");
        Outcome(node.OnEmpty);
        if (selectedNumber && node.Operation == FunctionId.JsonValue)
            writer.Write(" WHEN " + present + "=1 AND (" + alias + ".v IS NULL OR JSON_TYPE(" + alias + ".v)='NULL') THEN NULL");
        writer.Write(wrapped ? " ELSE " : " WHEN " + present + "<>1" +
            (checkedValue ? " OR " + prefix + "s.sig IS NULL" : selectedNumber ? " OR COALESCE(" + alias + ".number_item,0)=0" : "") + " THEN ");
        Outcome(node.OnError);
        if (checkedNumber)
        {
            // The selected JSON number has converted to SQL NUMERIC. A value outside the
            // physical DECIMAL must fail before a surrounding SQL expression can use it.
            string digits = prefix + "s";
            string whole = "(" + digits + ".dot_pos+" + digits + ".exp10+1)";
            string significant = "CHAR_LENGTH(TRIM(TRAILING '0' FROM " + digits + ".sig))";
            string tooWide = integer ? whole + ">65 OR " + whole + "<" + significant :
                whole + ">37 OR " + whole + "<" + significant + "-28";
            // PostgreSQL checks the original NUMERIC input scale even for a zero coefficient.
            string mantissa = "SUBSTRING_INDEX(LOWER(" + alias + ".t),'e',1)";
            string fraction = "IF(LOCATE('.'," + mantissa + ")=0,0,CHAR_LENGTH(SUBSTRING_INDEX(" + mantissa + ",'.',-1)))";
            string invalidNumeric = "(" + digits + ".exp10>1073741823 OR " + fraction + ">" + digits + ".exp10+16383 OR " +
                digits + ".sig<>'' AND " + whole + ">131072)";
            if (checkedValue)
            {
                writer.Write(" WHEN " + alias + ".raw_number=0 AND " + invalidNumeric + " THEN ");
                Outcome(node.OnError);
            }
            writer.Write(" WHEN " + invalidNumeric + " OR " +
                digits + ".sig<>'' AND (" + digits + ".more<>0 OR " + tooWide +
                ") THEN ABS(CAST('-9223372036854775808' AS SIGNED)+IF(" + present + "=1,0,1))");
        }
        if (selectedNumber) writer.Write(" ELSE " + MySqlJsonExactLiteral.DecimalText(prefix));
        else if (!wrapped) writer.Write(" ELSE " + alias + ".v");
        writer.Write(" END AS " + store + ") FROM ");
        bool preserveNumbers = profile.Family == DatabaseFamily.MySql;
        if (selectedNumber)
        {
            if (checkedValue) MySqlJsonNumericValueInput.Write(node.Arguments[0], dynamicSelector, chain, writer, writeInput);
            else MySqlJsonQueryNumberWriter.WriteSelectedNumber(node.Arguments[0], dynamicSelector, chain, writer, writeInput);
            writer.Write(" AS " + alias);
            JsonNumberDigits.Write(prefix, 65, writer, trackTrailingDigits: true);
            writer.Write(")");
            if (storedPath is not null) writer.Write(" END)");
            if (outerValidation)
            {
                // MySQL materializes an untyped prepared text parameter as at most
                // 65,535 bytes. The empty long-text suffix preserves the full
                // document and SQL NULL without binding the parameter twice.
                writer.Write(" END FROM (SELECT CONCAT(CONVERT(");
                MySqlJsonScalarText.WriteDocumentText(node.Arguments[0], writer);
                writer.Write(" USING utf8mb4),REPEAT('',@@max_allowed_packet)) AS doc LIMIT 1) AS " + inputAlias + ")");
            }
            return true;
        }
        if (dynamicSelector is not null)
            MySqlBoundJsonPath.Write(node.Arguments[0], dynamicSelector, false, writer, keepNumberText: preserveNumbers);
        else
            chain!.Write(node.Arguments[0], false, writer, keepNumberText: preserveNumbers);
        writer.Write(" AS " + alias + ")");
        return true;

        void Outcome(DocumentOutcome outcome, string? condition = null) =>
            WriteOutcome(outcome, store, condition ?? present, writer);
    }

    internal static void WriteOutcome(DocumentOutcome outcome, string store, string condition, ISqlWriter writer)
    {
        if (outcome.Policy is DocumentOnOutcome.Error or DocumentOnOutcome.EmptyArray or DocumentOnOutcome.EmptyObject)
            writer.Write("(SELECT n FROM (SELECT 1 AS n UNION ALL SELECT 2) AS e WHERE " + condition + " IS NOT NULL)");
        else if (outcome.DefaultValue is LiteralNode { Value: TypedLiteral.BigIntegerValue })
            writer.Visit(outcome.DefaultValue, 0);
        else
            MySqlJsonOutcome.WriteOutcome(writer, MySqlJsonOutcome.Fallback(outcome, store, Unsupported), outcome, store);
    }

    private static bool IsSelectionStep(MySqlJsonMemberChain.Step step) =>
        step is MySqlJsonMemberChain.Member or MySqlJsonMemberChain.Subscript or MySqlJsonMemberChain.ArrayElements;

    private static KordaOrmException Unsupported() => new("KORM-DIALECT-001", "document.json-table-path.default-scope",
        "A numeric SQL/JSON fallback requires a typed literal, parameter or visible column.");
}
