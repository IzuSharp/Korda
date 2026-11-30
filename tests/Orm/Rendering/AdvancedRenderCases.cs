using System.Diagnostics;
using Korda.Orm;

internal static class AdvancedRenderCases
{
    internal static void Run()
    {
        var documentType = Sql.GetDataType<JsonText?>();
        var slot = Sql.Param("doc", documentType);
        var document = Sql.Value(slot);
        var path = SqlSemanticBuilder.JsonPath([new JsonPathSegment.Property("n")]);
        var value = Sql.Select(new Field<JsonText?>(documentType,
            new JsonValueNode(document.Node, path, documentType.Descriptor, null), ParameterValues.Empty));
        var text = Sql.Select(new Field<string?>(SqlTypes.NullableText,
            new JsonTextNode(document.Node, path, SqlTypes.NullableText.Descriptor, null), ParameterValues.Empty));
        var exists = Sql.Select(Sql.Literal(1)).Where(new Condition(new JsonExistsNode(document.Node, path), ParameterValues.Empty));
        var sqlite = RenderProfiles.For(DatabaseFamily.Sqlite);
        var sv = SqlRenderer.Render(value, sqlite);
        var st = SqlRenderer.Render(text, sqlite);
        var se = SqlRenderer.Render(exists, sqlite);
        Expect(sv.Parameters.Select(p => p.Slot).SequenceEqual([slot.Id, slot.Id]) &&
            st.Parameters.Select(p => p.Slot).SequenceEqual([slot.Id, slot.Id]) &&
            se.Parameters.Select(p => p.Slot).SequenceEqual([slot.Id]), "SQLite JSON occurrences");
        var python = new ProcessStartInfo("python3") { UseShellExecute = false };
        python.ArgumentList.Add("tests/Orm/Rendering/advanced_json_sqlite.py");
        python.ArgumentList.Add(sv.Sql);
        python.ArgumentList.Add(st.Sql);
        python.ArgumentList.Add(se.Sql);
        using (var process = Process.Start(python)!)
        {
            process.WaitForExit();
            Expect(process.ExitCode == 0, "SQLite JSON result semantics");
        }

        var pg = RenderProfiles.For(DatabaseFamily.PostgreSql);
        var pt = SqlRenderer.Render(text, pg);
        Expect(pt.Sql.Contains("CASE json_typeof(", StringComparison.Ordinal) &&
            pt.Sql.Contains(" #>> ARRAY['n']::text[]", StringComparison.Ordinal) &&
            pt.Parameters.Select(p => p.Slot).SequenceEqual([slot.Id, slot.Id]), "PostgreSQL JSON text");
        foreach (var family in new[] { DatabaseFamily.MySql, DatabaseFamily.MariaDb })
        {
            var template = SqlRenderer.Render(text, RenderProfiles.For(family));
            Expect(template.Sql.Contains("WHEN 'ARRAY' THEN NULL", StringComparison.Ordinal) &&
                template.Sql.Contains("JSON_UNQUOTE(JSON_EXTRACT(", StringComparison.Ordinal) &&
                template.Parameters.Select(p => p.Slot).SequenceEqual([slot.Id, slot.Id]), "MySQL-family JSON text");
        }

        var array = Sql.ArrayType(SqlTypes.NullableInt32);
        var arraySlot = Sql.Param("numbers", array.Type);
        var indexSlot = Sql.Param("index", SqlTypes.Int32);
        var index = Sql.Value(indexSlot);
        var arrayField = Sql.Value(arraySlot);
        var position = Sql.Select(new Field<int?>(SqlTypes.NullableInt32, new ArrayElementNode(
            arrayField.Node, index.Node, SqlTypes.NullableInt32.Descriptor, null), ParameterValues.Empty));
        var lookup = SqlRenderer.Render(position, pg);
        Expect(lookup.Sql.Contains("array_lower(", StringComparison.Ordinal) &&
            lookup.Parameters.Select(p => p.Slot).SequenceEqual([indexSlot.Id, arraySlot.Id, arraySlot.Id, arraySlot.Id, indexSlot.Id]),
            "PostgreSQL sequence index occurrences");
        var member = Sql.Select(Sql.Literal(1)).Where(new Condition(new ArrayContainsNode(arrayField.Node, index.Node), ParameterValues.Empty));
        var membership = SqlRenderer.Render(member, pg);
        Expect(membership.Sql.Contains(" = ANY(", StringComparison.Ordinal) &&
            membership.Parameters.Select(p => p.Slot).SequenceEqual([indexSlot.Id, arraySlot.Id]), "Scalar array membership");
        Fails("KORM-DIALECT-001", () => SqlRenderer.Render(position, sqlite));
        Fails("KORM-DIALECT-001", () => SqlRenderer.Render(member, sqlite));

        var binaryType = Sql.GetDataType<JsonbText?>();
        var binary = Sql.Value(Sql.Param("jsonb", binaryType));
        var binaryText = Sql.Select(new Field<string?>(SqlTypes.NullableText, new JsonTextNode(
            binary.Node, path, SqlTypes.NullableText.Descriptor, null), ParameterValues.Empty));
        Expect(SqlRenderer.Render(binaryText, pg).Sql.Contains("jsonb_typeof(", StringComparison.Ordinal), "JSONB native type");
        Fails("KORM-DIALECT-001", () => SqlRenderer.Render(binaryText, sqlite));
        var cast = new CastNode(document.Node, document.TypeDescriptor, null);
        var repeatedCast = Sql.Select(new Field<string?>(SqlTypes.NullableText,
            new JsonTextNode(cast, path, SqlTypes.NullableText.Descriptor, null), ParameterValues.Empty));
        Fails("KORM-TYPE-006", () => SqlRenderer.Render(repeatedCast, pg));
    }

    private static void Fails(string expected, Action action)
    {
        try { action(); }
        catch (KordaOrmException error) when (error.Code == expected) { return; }
        throw new InvalidOperationException("Expected " + expected);
    }

    private static void Expect(bool passed, string description)
    {
        if (!passed) throw new InvalidOperationException(description);
    }
}
