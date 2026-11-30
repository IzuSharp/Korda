using System.Globalization;
using System.Text.RegularExpressions;
using D = Korda.Orm.Ddl;

namespace Korda.Orm;

public sealed partial class SqlFragment
{
    internal SqlFragmentStorageNode TableStorage()
    {
        foreach (var child in node.Children)
            QueryValidator.ValidateExpression(child, [], [], "CreateTable.Storage");
        bool accepted = node.Profile.Family switch
        {
            DatabaseFamily.PostgreSql => PgFillfactor(),
            DatabaseFamily.Sqlite => node.Slots.IsEmpty && SqliteStorage().IsMatch(node.TextSegments[0]),
            DatabaseFamily.MySql or DatabaseFamily.MariaDb => node.Slots.IsEmpty && MysqlStorage().IsMatch(node.TextSegments[0]),
            _ => false
        };
        if (!accepted)
            throw new KordaOrmException("KORM-DIALECT-004", "CreateTable.Storage", "This storage clause is outside the verified profile grammar.") { Profile = node.Profile };
        return new(node);
    }

    private bool PgFillfactor()
    {
        var form = string.Join("\u0001", node.TextSegments);
        var match = PgStorage().Match(form);
        if (!match.Success) return false;
        if (node.Slots.IsEmpty)
            return int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n is >= 10 and <= 100;
        if (node.Slots is not [var slot] || match.Groups[1].Value != "\u0001") return false;
        return node.Children[slot] switch
        {
            LiteralNode { Value: TypedLiteral.IntegerValue n, Type.Id.Value: "int16" or "int32" or "int64" } => n.Value is >= 10 and <= 100,
            ParameterNode { Type.Id.Value: "int16" or "int32" or "int64" } => true, // Stored DDL preflight rejects the physical parameter.
            _ => false
        };
    }

    [GeneratedRegex(@"\A\s*WITH\s*\(\s*fillfactor\s*=\s*([0-9]+|\x01)\s*\)\s*\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PgStorage();
    [GeneratedRegex(@"\A\s*WITHOUT\s+ROWID\s*\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SqliteStorage();
    [GeneratedRegex(@"\A\s*ENGINE\s*=\s*InnoDB\s*\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MysqlStorage();

    internal ParameterValues StorageCaptures => captured;
}

public static partial class DdlOperations
{
    /// <summary>Attaches a profile-checked storage clause to a CREATE TABLE definition.</summary>
    public static DdlBuilder<D.Create, D.Table> Storage(this DdlBuilder<D.Create, D.Table> command, SqlFragment storage)
    {
        ArgumentNullException.ThrowIfNull(storage);
        var table = State<DefineTable>(command.Node);
        Require(table.Storage is null, "The table already has a storage clause.");
        return With(command, table with { Storage = storage.TableStorage() }, storage.StorageCaptures);
    }

    /// <summary>Declares CREATE TABLE storage using trusted fixed text and typed SQL parts.</summary>
    public static DdlBuilder<D.Create, D.Table> Storage(this DdlBuilder<D.Create, D.Table> command, SqlProfile profile,
        string text, params SqlTemplatePart[] parts) => command.Storage(Sql.Fragment(profile, text, parts));

    /// <summary>Declares storage text with typed field bindings in physical placeholder order.</summary>
    public static DdlBuilder<D.Create, D.Table> Storage(this DdlBuilder<D.Create, D.Table> command, SqlProfile profile,
        string text, IField firstBinding, params IField[] remainingBindings) =>
        command.Storage(Sql.Fragment(profile, text, DeclaredSql.FieldParts(firstBinding, remainingBindings)));
}
