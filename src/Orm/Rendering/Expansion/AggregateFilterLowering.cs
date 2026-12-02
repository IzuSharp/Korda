namespace Korda.Orm;

// SQL reference: jOOQ AbstractAggregateFunction.acceptArguments3 and ListAgg.applyFilterToArgument
// at 3c58109e7ab69772de75e640852935ee7e284177. Independent immutable C# implementation.
internal static class AggregateFilterLowering
{
    internal static AggregateCallNode LowerFilter(AggregateCallNode node, SqlProfile profile,
        DialectCapabilitySet capabilities, ExpansionPhase phase)
    {
        if (node.Filter is null) return node;
        var availability = phase == ExpansionPhase.BeforeDialect ? "null-ignoring" : "dialect-emitted";
        if (!ExpansionLowering.Emulated(capabilities, "aggregate.filter", availability, "aggregate.filter.case", phase))
            return node;
        if (SqlSemanticBuilder.Hypothetical(node.Operation) || MySqlOrderedAggregateWriter.Matches(node.Operation, profile)) return node;
        if (RegressionSqlWriter.IsPair(node.Operation))
        {
            // A row contributes only when both coordinates survive. Guard the predicate
            // before repeating it, so each operand remains unevaluated on an excluded row.
            SqlSemanticBuilder.RequireDuplicable(node.Filter, "aggregate.filter.pair", profile);
            return node with { Arguments = [Filtered(node.Arguments[0]), Filtered(node.Arguments[1])], Filter = null };
        }

        SqlNode Filtered(SqlNode input)
        {
            var descriptor = SqlSemanticBuilder.RelationalFieldType(input) ??
                throw new KordaOrmException("KORM-TYPE-003", "aggregate.filter.pair", "A coordinate requires its SQL descriptor.");
            return SqlSemanticBuilder.Case(CaseKind.Searched, null, [new(node.Filter, input)], null,
                NullableType(descriptor), SqlSemanticBuilder.EffectiveConversion(input));
        }
        if (SqlSemanticBuilder.Concatenating(node.Operation))
            return node with { Arguments = node.Arguments.SetItem(0,Filtered(node.Arguments[0])), Filter = null };
        SqlSemanticBuilder.RequireNullIgnoringFilter(node.Operation, profile);
        SqlNode argument;
        SqlTypeDescriptor type;
        if (node.Arguments.IsEmpty && node.Operation == AggregateId.Count && !node.Distinct)
        {
            argument = SqlSemanticBuilder.Literal(new TypedLiteral.IntegerValue(1), SqlTypes.Int32.Descriptor);
            type = SqlTypes.NullableInt32.Descriptor;
        }
        else
        {
            if (node.Arguments.Length != 1)
                throw new KordaOrmException("KORM-DIALECT-001", "aggregate.filter.case",
                    "This aggregate lacks a proved single-argument filter rewrite.") { Profile = profile };
            argument = node.Arguments[0];
            var declared = SqlSemanticBuilder.RelationalFieldType(argument) ??
                throw new KordaOrmException("KORM-TYPE-003", "aggregate.filter.case", "A filtered argument requires its SQL descriptor.");
            type = NullableType(declared);
        }
        var filtered = SqlSemanticBuilder.Case(CaseKind.Searched, null, [new(node.Filter, argument)], null,
            type, SqlSemanticBuilder.EffectiveConversion(argument));
        return node with { Arguments = [filtered], Filter = null };
    }

    internal static SqlTypeDescriptor NullableType(SqlTypeDescriptor original)
    {
        if (original.Nullability == SqlNullability.Nullable) return original;
        // This hidden CASE is an intermediate database value. Preserve the declared
        // facets alongside the portable nullable CLR identity, even for compiler input.
        var identity = original.Id.Value switch
        {
            "int16" => SqlTypes.NullableInt16.Descriptor.ClrIdentity,
            "int32" => SqlTypes.NullableInt32.Descriptor.ClrIdentity,
            "int64" => SqlTypes.NullableInt64.Descriptor.ClrIdentity,
            "uint64" => SqlTypes.NullableUInt64.Descriptor.ClrIdentity,
            "float32" => SqlTypes.NullableFloat32.Descriptor.ClrIdentity,
            "float64" => SqlTypes.NullableFloat64.Descriptor.ClrIdentity,
            "decimal" => SqlTypes.NullableDecimal.Descriptor.ClrIdentity,
            "boolean" => SqlTypes.NullableBoolean.Descriptor.ClrIdentity,
            "uuid" => SqlTypes.NullableUuid.Descriptor.ClrIdentity,
            "date" => SqlTypes.NullableDate.Descriptor.ClrIdentity,
            "time" => SqlTypes.NullableTime.Descriptor.ClrIdentity,
            "timestamp" => SqlTypes.NullableTimestamp.Descriptor.ClrIdentity,
            "timestamptz" => SqlTypes.NullableTimestampTz.Descriptor.ClrIdentity,
            "text" or "binary" => original.ClrIdentity,
            _ => throw new KordaOrmException("KORM-TYPE-004", "aggregate.filter.case",
                "The selected profile needs a registered nullable carrier for this type.")
        };
        return SqlTypeDescriptor.FromMetadata(original.Id, identity, SqlNullability.Nullable, original.Facets);
    }
}
