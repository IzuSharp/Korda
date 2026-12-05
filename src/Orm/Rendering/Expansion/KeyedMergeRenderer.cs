using System.Collections.Immutable;

namespace Korda.Orm;

internal static class KeyedMergeRenderer
{
    // MergeUpsert.toPostgresInsertOnConflict and getStandardMerge at the reviewed jOOQ 3.21.10 source.
    internal static void Write(KeyedMergeNode command, ISqlWriter writer)
    {
        if (writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
            throw new KordaOrmException("KORM-DIALECT-004", "KeyedMerge", "This profile cannot honor the requested key.")
                { Profile = writer.Profile };
        DmlValidator.RequireMergeProfile(writer.Profile, command.Source is QuerySource ? command.Ctes : []);
        DmlValidator.Validate(command, [], "KeyedMerge");
        var keys = KeyedMergeSemantics.KeyNames(command);
        if (command.Source is QuerySource query)
        {
            // A query source introduces a derived relation with its own visible columns.
            writer.Visit(FromQuery(command, query, keys), 0);
            return;
        }

        CteClauseWriter.Write(command.Ctes, writer);
        var values = ((ValuesSource)command.Source).Rows[0];
        writer.Write("INSERT INTO ");
        writer.Visit(command.Target, 0);
        writer.Write(" (");
        WriteItems(command.Columns.Length, i => writer.Write(writer.Identifier(command.Columns[i].Name)));
        writer.Write(") VALUES (");
        WriteItems(values.Length, i => writer.Visit(values[i], 0));
        writer.Write(") ON CONFLICT (");
        WriteItems(keys.Length, i => writer.Write(writer.Quote(new([keys[i]]))));
        writer.Write(") DO UPDATE SET ");
        WriteItems(command.Columns.Length, i =>
        {
            writer.Write(writer.Identifier(command.Columns[i].Name));
            writer.Write(" = ");
            // The pin re-emits original values; BEFORE INSERT may have changed the EXCLUDED image.
            writer.Visit(values[i], 0);
        });

        void WriteItems(int count, Action<int> write)
        {
            for (var i = 0; i < count; i++)
            {
                if (i > 0) writer.Write(", ");
                write(i);
            }
        }
    }

    private static MergeNode FromQuery(KeyedMergeNode command, QuerySource query, ImmutableArray<string> keys)
    {
        var target = command.Target;
        var alias = (target.Alias ?? target.Name.Segments[^1]) == "__korda_keyed" ? "__korda_keyed1" : "__korda_keyed";
        var source = SqlSemanticBuilder.DerivedTable(query.Query, RelationId.Allocate(), alias);
        var output = KeyedMergeSemantics.Output(query.Query);
        var fields = output.Select(item => SqlSemanticBuilder.Column(source.Relation, new([item.Alias]), item.Type,
            SqlSemanticBuilder.EffectiveConversion(item.Expression))).ToImmutableArray();
        var keySet = keys.ToHashSet(StringComparer.Ordinal);
        var positions = new Dictionary<string, int>(StringComparer.Ordinal);
        var assignments = ImmutableArray.CreateBuilder<AssignmentNode>();
        for (var i = 0; i < command.Columns.Length; i++)
        {
            var column = command.Columns[i];
            positions.Add(column.Name.Segments[0], i);
            if (!keySet.Contains(column.Name.Segments[0]))
                assignments.Add(SqlSemanticBuilder.AssignColumn(column, fields[i], fields[i].Type));
        }
        SqlNode? on = null;
        for (var keyIndex = 0; keyIndex < keys.Length; keyIndex++)
        {
            var key = keys[keyIndex];
            var sourceIndex = command.Keys.IsEmpty ? keyIndex : positions[key];
            var targetKey = command.Keys.IsEmpty ? KeyedMergeSemantics.ImplicitQueryKey(command, key) : command.Columns[sourceIndex];
            var equal = SqlSemanticBuilder.Compare(ComparisonKind.Eq, targetKey, fields[sourceIndex]);
            on = on is null ? equal : SqlSemanticBuilder.Junction(BooleanKind.And, on, equal);
        }
        var insert = SqlSemanticBuilder.MergeInsertRow(command.Columns, fields.Cast<SqlNode>().ToImmutableArray(),
            output.Select(item => item.Type).ToImmutableArray(), null, OverridingIdentity.Default);
        var merge = SqlSemanticBuilder.Merge(command.Ctes, target, source, on!, [], null);
        merge = SqlSemanticBuilder.AppendMergeClause(merge, new(MergeMatchKind.Matched, null,
            new MergeUpdate(assignments.DrainToImmutable())));
        return SqlSemanticBuilder.AppendMergeClause(merge, new(MergeMatchKind.NotMatchedByTarget, null, insert));
    }
}
