using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using Korda.Orm.Schema;
using Microsoft.Data.Sqlite;
using MySqlConnector;
using Npgsql;

namespace Korda.Orm.SchemaTool;

internal static class CatalogDiagnostic
{
    internal static string Format(DatabaseFamily family, DbException error, string connectionString)
    {
        var fields = new List<string> { $"Provider {family} connection or catalog acquisition failed." };
        if (error.SqlState is { Length: 5 } state && state.All(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9'))
            fields.Add("SQLSTATE=" + state);
        if (error is MySqlException mysql)
            fields.Add("number=" + mysql.Number.ToString(CultureInfo.InvariantCulture));
        if (error is SqliteException sqlite)
            fields.Add("sqlite=" + sqlite.SqliteExtendedErrorCode.ToString(CultureInfo.InvariantCulture));

        // Only structured identities may cross this boundary. Driver messages,
        // detail, command text and unstructured connection errors can contain secrets.
        DbConnectionStringBuilder? settings = null;
        if (error.Data[typeof(SchemaQualifiedName)] is SchemaQualifiedName subject)
        {
            Add("catalog", subject.Catalog);
            Add("schema", subject.Schema);
            Add("object", subject.Name);
        }
        else if (error is PostgresException pg)
        {
            Add("schema", pg.SchemaName);
            Add("relation", pg.TableName);
            Add("column", pg.ColumnName);
            Add("type", pg.DataTypeName);
            Add("constraint", pg.ConstraintName);
        }
        return string.Join(" ", fields);

        void Add(string label, string? identifier)
        {
            if (string.IsNullOrEmpty(identifier)) return;
            settings ??= new DbConnectionStringBuilder { ConnectionString = connectionString };
            string safe = identifier.Replace(connectionString, "[redacted]", StringComparison.Ordinal);
            foreach (var key in new[] { "Password", "Pwd" })
                if (settings.TryGetValue(key, out object? value) && value is string { Length: > 0 } password)
                    safe = safe.Replace(password, "[redacted]", StringComparison.Ordinal);
            fields.Add(label + "=\"" + JsonEncodedText.Encode(safe) + "\"");
        }
    }
}
