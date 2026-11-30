using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using Korda.Orm.Schema;

namespace Korda.Orm.Generation.Model;

internal sealed record SchemaColumnPlan(SchemaColumn Column, string Name, string Carrier, string Member,
    string? Codec, string? SqlIdentity, SchemaTypeFacets TypeFacets);
internal sealed record SchemaTablePlan(SchemaRelation Relation, string Name, ImmutableArray<SchemaColumnPlan> Columns);
internal sealed record SchemaPlan(string Namespace, IReadOnlyDictionary<SchemaId, string> Names,
    ImmutableArray<SchemaTablePlan> Tables);

internal static class SchemaPlanBuilder
{
    internal static SchemaPlan Build(SchemaSnapshot snapshot)
    {
        var names = SchemaIdentifierMap.Create(snapshot);
        var types = snapshot.Types.ToDictionary(t => t.Id);
        var tables = snapshot.Relations.OrderBy(r => r.Id.Value, StringComparer.Ordinal).Select(relation =>
            new SchemaTablePlan(relation, names[relation.Id], relation.Columns.Where(c => !c.Hidden)
                .OrderBy(c => c.Ordinal).Select(Column).ToImmutableArray())).ToImmutableArray();
        return new(snapshot.Generation.Namespace, names, tables);

        SchemaColumnPlan Column(SchemaColumn column)
        {
            var type = types[column.TypeId];
            var binding = SchemaBindingResolver.Resolve(snapshot, column.Id) ??
                throw new InvalidOperationException("ORMGEN004: Missing static type binding for " + column.Id.Value);
            string carrier = binding.ClrTypeName;
            string member = binding.SqlTypeMember;
            const string builtIns = "Korda.Orm.SqlTypes.";
            string fullMember = member.StartsWith("global::", StringComparison.Ordinal) ? member.Substring(8) : member;
            if (column.Nullable && fullMember.StartsWith(builtIns, StringComparison.Ordinal) &&
                !fullMember.Substring(builtIns.Length).StartsWith("Nullable", StringComparison.Ordinal))
            {
                if (!carrier.EndsWith("?", StringComparison.Ordinal)) carrier += "?";
                member = "global::" + builtIns + "Nullable" + fullMember.Substring(builtIns.Length);
            }

            string? identity = type.Kind switch
            {
                SchemaTypeKind.Domain => QualifiedIdentity("pg.domain", type.StoreName),
                SchemaTypeKind.Enum when snapshot.Profile.Family == "PostgreSql" => QualifiedIdentity("pg.enum", type.StoreName),
                SchemaTypeKind.Range => QualifiedIdentity("pg.range", type.StoreName),
                _ => null
            };
            if (!carrier.StartsWith("global::", StringComparison.Ordinal) && carrier.IndexOf('.') >= 0)
                carrier = "global::" + carrier;
            return new(column, names[column.Id], carrier, member, binding.CodecId, identity, type.Facets);
        }
    }

    private static string QualifiedIdentity(string prefix, SchemaQualifiedName name)
    {
        var id = new StringBuilder(prefix);
        foreach (string? part in new[] { name.Catalog, name.Schema, name.Name })
            if (part != null) id.Append('|').Append(Encoding.UTF8.GetByteCount(part).ToString(CultureInfo.InvariantCulture))
                .Append(':').Append(part);
        return id.ToString();
    }
}
