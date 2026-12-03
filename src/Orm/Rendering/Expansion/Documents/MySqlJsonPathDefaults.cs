namespace Korda.Orm;

// JSON_TABLE reads a fixed path once. A terminal lax [*] additionally exposes array elements.
internal static class MySqlJsonPathDefaults
{
    internal static void Write(JsonConstructionNode node, SqlNode document, string path, bool sequence, ISqlWriter writer, int enclosingBytes,
        MySqlJsonSubscriptWriter.Selection? ranges = null, MySqlJsonMemberWriter.Selection? member = null, bool? objectWildcardStrict = null, MySqlJsonMemberChain? memberChain = null, SqlNode? boundPath = null)
    {
        bool query = node.Operation == FunctionId.JsonQuery;
        var type = node.Returning ?? node.ResultType;
        bool boolean = MySqlJsonBoolean.Accepts(type);
        bool uuid = MySqlJsonUuid.Accepts(type);
        bool binary = JsonConstructorResult.Binary(type);
        int? width = MySqlJsonCharacter.Width(node);
        bool queryText = query && (binary || width.HasValue || type == SqlTypes.NullableText.Descriptor);
        bool text = width.HasValue || type == SqlTypes.NullableText.Descriptor;
        if (!text && !boolean && !uuid && !binary && type != Sql.NullableJsonType.Descriptor)
            throw Reject("path-cardinality", "A typed JSON_VALUE conversion is only verified on a single-target path.");
        if (!Allowed(node.OnEmpty) || !Allowed(node.OnError))
            throw Reject("default-scope", "The document fallback requires a literal, parameter or qualified outer column.");

        string prefix = MySqlJsonScalarScope.Prefix(node, writer, () =>
            Reject("default-scope", "The document fallback column must have a visible qualifier and its declared value type."));
        string alias = prefix + "j";
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        bool textualJson = mysql && MySqlDocumentPathWriter.TextualJson(node);
        bool numericWireInput = document is ParameterNode or LiteralNode || (uuid || binary || queryText) && document is ColumnNode;
        bool encodeNumbers = textualJson || mysql && (binary || uuid || boolean || queryText || !query && text) && numericWireInput &&
            memberChain?.Steps.Any(step => step is MySqlJsonMemberChain.ItemMethod) != true;
        bool counted = !mysql && member is not null || objectWildcardStrict.HasValue || memberChain is not null || boundPath is not null;
        bool mariaColumn = !mysql && memberChain is not null && document is ColumnNode;
        bool mariaStored = !mysql && boundPath is not null && (document is ColumnNode || boundPath is ColumnNode);
        string present = (mariaColumn || mariaStored ? prefix + "status" : alias) + ".present";
        string parent = alias + ".v";
        string isArray = $"JSON_TYPE({parent})='ARRAY'";
        string multiple = counted ? present + ">1" : $"({isArray} AND JSON_LENGTH({parent})>1)";
        string item = sequence && !counted
            ? $"(CASE WHEN {isArray} THEN JSON_EXTRACT({parent},'$[0]') ELSE COALESCE({parent},'null') END)"
            : $"COALESCE({parent},'null')";

        bool wrapped = !boolean && !uuid && query && node.Wrapper is JsonWrapper.Conditional or JsonWrapper.Unconditional;
        var wrapColumn = mariaColumn && wrapped ? (ColumnNode)document : null;
        var wrapTable = wrapColumn is not null && writer is RenderContext context
            ? context.Scope.ReadTable(wrapColumn.Relation) : null;
        if (wrapColumn is not null && wrapTable is null)
            throw Reject("member-column-wrapper", "A MariaDB wrapped member sequence requires a visible base-table column.");
        var querySource = queryText && !mysql ? MariaJsonQueryTextSource.Find(document, boundPath, prefix, writer) : null;
        // MariaDB must materialize the private one-row selection before a
        // second JSON_TABLE traversal, especially after JSON_OBJECT_TO_ARRAY.
        string endSelection = queryText && !mysql ? " LIMIT 1)" : ")";
        if (querySource is not null) querySource.Start(writer);
        else if (queryText) writer.Write("(WITH RECURSIVE selected(raw) AS ");
        if (!boolean && !uuid && !binary && !text && !textualJson) writer.Write("JSON_EXTRACT(");
        writer.Write("(SELECT ");
        if (binary || uuid || boolean || text || textualJson) writer.Write("CAST(");
        writer.Write("CASE");
        if (ranges?.Strict == true || member?.Strict == true || objectWildcardStrict == true || memberChain?.Strict == true || boundPath is not null)
        {
            writer.Write(counted ? " WHEN " + present + "<0 THEN " : " WHEN JSON_TYPE(" + parent + ")='OBJECT' THEN ");
            Fallback(node.OnError);
        }
        if (objectWildcardStrict.HasValue)
        {
            // A multi-item wrapper must carry an actual array. MySQL JSON_EXTRACT also
            // distinguishes a single JSON null from SQL NULL caused by a packet overflow.
            string count = mysql ? present + "=1" : "FALSE";
            if (wrapped) count += " OR " + present + ">1";
            writer.Write(" WHEN (" + count + ") AND " + parent + " IS NULL THEN ");
            Error();
        }
        writer.Write($" WHEN {present}=0");
        if (sequence && !counted) writer.Write($" OR ({isArray} AND JSON_LENGTH({parent})=0)");
        writer.Write(" THEN ");
        Fallback(node.OnEmpty, empty: true);
        if (!wrapped && (sequence || !query))
        {
            writer.Write(" WHEN ");
            if (sequence) writer.Write(multiple);
            if (sequence && !query) writer.Write(" OR ");
            if (!query) writer.Write("JSON_TYPE(" + item + ") IN ('OBJECT','ARRAY')");
            writer.Write(" THEN ");
            Fallback(node.OnError);
        }
        bool combinedWrapper = textualJson && wrapped && sequence;
        if (wrapped && sequence && !combinedWrapper)
        {
            writer.Write(" WHEN " + multiple + " THEN ");
            if (wrapColumn is null) Checked(parent, false, true);
            else MariaJsonColumnMembers.WriteWrapped(wrapTable!, wrapColumn, memberChain!, present, enclosingBytes, text, writer);
        }
        writer.Write(" ELSE ");
        if (boolean)
        {
            if (!query) writer.Write("CASE WHEN JSON_TYPE(" + item + ")='NULL' THEN NULL ELSE ");
            // An unconditional wrapper always yields an array, which cannot cast to Boolean.
            // Project its kind through the same selected item as the other scalar conversions.
            // Only the short type name is needed, even for a document close to the packet limit.
            string input = query && node.Wrapper == JsonWrapper.Unconditional ? "JSON_ARRAY(JSON_TYPE(" + item + "))" : item;
            writer.Write("COALESCE(");
            MySqlJsonScalarText.Write(input, encodeNumbers, 0, writer, Error, () => Fallback(node.OnError),
                booleanResult: true, query: query);
            writer.Write(",");
            Fallback(node.OnError);
            writer.Write(")");
            if (!query) writer.Write(" END");
        }
        else if (binary && !query)
        {
            writer.Write("CASE WHEN JSON_TYPE(" + item + ")='NULL' THEN NULL ELSE COALESCE(");
            MySqlJsonScalarText.Write(item, encodeNumbers, 0, writer, Error, () => writer.Write("NULL"), binaryResult: true);
            writer.Write(",");
            Fallback(node.OnError);
            writer.Write(") END");
        }
        else if (uuid)
        {
            if (!query) writer.Write("CASE WHEN JSON_TYPE(" + item + ")='NULL' THEN NULL ELSE ");
            // A wrapped item has no UUID representation. Keep its conversion
            // dependent on the current row without copying the whole document.
            string input = query && node.Wrapper == JsonWrapper.Unconditional ? "JSON_ARRAY(JSON_TYPE(" + item + "))" : item;
            writer.Write("COALESCE(");
            MySqlJsonScalarText.Write(input, encodeNumbers, 0, writer, Error, () => Fallback(node.OnError),
                query: query, uuidResult: true);
            writer.Write(",");
            Fallback(node.OnError);
            writer.Write(")");
            if (!query) writer.Write(" END");
        }
        else if (combinedWrapper)
        {
            string singleton = node.Wrapper == JsonWrapper.Unconditional ? "JSON_ARRAY(JSON_EXTRACT(" + item + ",'$'))" : item;
            Checked("IF(" + multiple + "," + parent + "," + singleton + ")", false, true);
        }
        else if (query)
            Checked(item, node.Wrapper == JsonWrapper.Unconditional, true);
        else
        {
            writer.Write("CASE WHEN JSON_TYPE(" + item + ")='NULL' THEN NULL ELSE ");
            if (text) MySqlJsonScalarText.Write(item, encodeNumbers, enclosingBytes, writer, Error, () => Fallback(node.OnError), characterWidth: width);
            else Checked(item, false, true);
            writer.Write(" END");
        }
        writer.Write(" END");
        if (boolean) writer.Write(" AS SIGNED)");
        else if (binary) writer.Write(query ? " AS CHAR CHARACTER SET utf8mb4)" : " AS BINARY)");
        else if (uuid) writer.Write(" AS CHAR(36) CHARACTER SET ascii)");
        else if (text || textualJson) writer.Write(" AS CHAR CHARACTER SET utf8mb4)");
        if (ranges is null && member is null && !objectWildcardStrict.HasValue && memberChain is null && boundPath is null)
        {
            writer.Write(" ");
            string? firstMember = encodeNumbers ? MySqlJsonObjectInput.LiteralMember(path.Replace("''", "'", StringComparison.Ordinal)) : null;
            MySqlJsonScalarText.StartTable(document, writer, encodeNumbers, firstMember);
            writer.Write(", '$' COLUMNS(present INT EXISTS PATH '" + path + "', v JSON PATH '" + path +
                "' NULL ON EMPTY ERROR ON ERROR)) AS " + alias + endSelection);
        }
        else if (counted)
        {
            writer.Write(" FROM ");
            if (mariaStored)
                MariaStoredJsonPath.WriteSources(document, boundPath!, wrapped, prefix, writer);
            else if (mariaColumn) MariaJsonColumnMembers.WriteSources((ColumnNode)document, memberChain!, prefix, writer);
            else
            {
                if (boundPath is not null) MySqlBoundJsonPath.Write(document, boundPath, wrapped, writer, encodeNumbers);
                else if (objectWildcardStrict is bool strict) MySqlJsonObjectWildcard.Write(document, strict, wrapped, writer, encodeNumbers);
                else if (memberChain is not null) memberChain.Write(document, wrapped, writer, encodeNumbers);
                else MySqlJsonMemberWriter.WriteMariaRows(document, member!, wrapped, writer);
                writer.Write(" AS " + alias);
            }
            writer.Write(endSelection);
        }
        else
        {
            // A computed range is already a JSON array. MySQL does not accept a scalar
            // subquery as a JSON_TABLE argument. Keep SQL NULL documents as zero input rows.
            writer.Write(" FROM (SELECT 1 AS present, d.a AS v FROM (SELECT ");
            if (member is not null) MySqlJsonMemberWriter.WriteMySql(document, member, writer, encodeNumbers);
            else MySqlJsonSubscriptWriter.Write(document, ranges!, wrapped, writer, encodeNumbers);
            writer.Write(" AS a LIMIT 1) AS d WHERE d.a IS NOT NULL LIMIT 1) AS " + alias + endSelection);
        }
        if (!boolean && !uuid && !binary && !text && !textualJson) writer.Write(", '$')");
        if (queryText)
        {
            querySource?.End(writer);
            MySqlJsonQueryText.Write(node, width, encodeNumbers, writer, querySource, binary, prefix);
        }

        void Checked(string value, bool wrap, bool json)
        {
            int reserve = checked(enclosingBytes + (wrap ? 2 : 0));
            if (textualJson)
            {
                string bound = reserve.ToString(System.Globalization.CultureInfo.InvariantCulture);
                writer.Write("(SELECT CASE WHEN OCTET_LENGTH(serialized.raw) BETWEEN 1 AND @@max_allowed_packet-" + bound +
                    " THEN " + (wrap ? "CONCAT('[',serialized.raw,']')" : "serialized.raw") + " ELSE ");
                Error();
                writer.Write(" END FROM (SELECT " + MySqlJsonScalarText.RestoredDocument(value) + " AS raw LIMIT 1) AS serialized)");
                return;
            }
            string expanded = "JSON_EXTRACT(" + value + ",'$')";
            string measured = json && (mysql || reserve > 0) ? expanded : value;
            string width = "OCTET_LENGTH(" + measured + ")";
            // Both drivers can return an empty or NULL serialization when expansion
            // exceeds max_allowed_packet. A valid JSON lexeme occupies at least one byte.
            writer.Write("CASE WHEN " + width + " IS NULL OR " + width + " NOT BETWEEN " +
                (json ? "1" : "0") + " AND @@max_allowed_packet-" +
                reserve.ToString(System.Globalization.CultureInfo.InvariantCulture) + " THEN ");
            Error();
            writer.Write(" ELSE " + (wrap ? "JSON_ARRAY(JSON_EXTRACT(" + value + ",'$'))" : value) + " END");
        }

        void Error() => writer.Write("(SELECT NULL FROM (SELECT 1 AS n UNION ALL SELECT 2) AS k_error WHERE " + present + ">=0)");

        void Fallback(DocumentOutcome outcome, bool empty = false)
        {
            if (queryText)
            {
                // SQL/JSON fallback text is already a SQL value. Keep its branch
                // separate from every legal JSON token until serialization ends.
                writer.Write(empty ? "'@empty'" : "'@error'");
                return;
            }
            switch (outcome.Policy)
            {
                case DocumentOnOutcome.Default or DocumentOnOutcome.Null: writer.Write("NULL"); break;
                case DocumentOnOutcome.Error when member is not null || objectWildcardStrict.HasValue || memberChain is not null || boundPath is not null:
                    // Ask the engine to raise its native missing-member or non-scalar
                    // JSON_TABLE error. Correlation keeps evaluation in the selected arm.
                    string pathClause = empty ? "PATH '$.missing' ERROR ON EMPTY" : "PATH '$' ERROR ON ERROR";
                    writer.Write("(SELECT v FROM JSON_TABLE(JSON_ARRAY(" + present + "), '$' COLUMNS(v LONGTEXT " +
                        pathClause + ")) AS j)");
                    break;
                case DocumentOnOutcome.Error: Error(); break;
                case DocumentOnOutcome.Value:
                    if (width is int limit) MySqlJsonCharacter.Default(outcome.DefaultValue!, limit, prefix + "w", writer);
                    else if (text || boolean || uuid || binary) writer.Visit(outcome.DefaultValue!, 0);
                    else if (textualJson)
                    {
                        writer.Write("(SELECT CASE WHEN OCTET_LENGTH(fallback.raw)>@@max_allowed_packet-" +
                            enclosingBytes.ToString(System.Globalization.CultureInfo.InvariantCulture) + " THEN ");
                        Error();
                        writer.Write(" ELSE fallback.raw END FROM (SELECT CAST(");
                        MySqlJsonScalarText.WriteDocumentText(outcome.DefaultValue!, writer);
                        writer.Write(" AS CHAR CHARACTER SET utf8mb4) AS raw LIMIT 1) AS fallback)");
                    }
                    else MySqlDocumentPathWriter.WriteFallback(outcome, mysql, writer, enclosingBytes, prefix + "f");
                    break;
                case DocumentOnOutcome.EmptyArray or DocumentOnOutcome.EmptyObject when boolean || uuid:
                    writer.Write("(SELECT n FROM (SELECT 1 AS n UNION ALL SELECT 2) AS invalid_typed_outcome WHERE " + present + " IS NOT NULL)");
                    break;
                case DocumentOnOutcome.EmptyArray when query: writer.Write("JSON_ARRAY()"); break;
                case DocumentOnOutcome.EmptyObject when query: writer.Write("JSON_OBJECT()"); break;
                default: throw Reject("default", "This outcome is not available for this JSON operation.");
            }
        }
    }

    private static bool Allowed(DocumentOutcome outcome) =>
        outcome.Policy != DocumentOnOutcome.Value || outcome.DefaultValue is LiteralNode or ParameterNode ||
        MySqlJsonScalarScope.IsColumnExpression(outcome.DefaultValue);

    private static KordaOrmException Reject(string role, string reason) => new("KORM-DIALECT-001", "document.json-table-path." + role, reason);
}
