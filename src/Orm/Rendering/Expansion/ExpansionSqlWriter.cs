namespace Korda.Orm;

// Additive dispatch for the common renderer. All operands and parameter markers
// continue through the active ISqlWriter so numbering follows the final SQL.
internal static class ExpansionSqlWriter
{
    internal static void WriteTableProjection(TableProjectionNode relation, ISqlWriter writer)
    {
        writer.Write("SELECT * FROM ");
        writer.Visit(relation.Source, 0);
        if (relation.Predicate is { } filter)
        {
            writer.Write(" WHERE ");
            writer.Visit(filter, 0);
        }
    }

    private static void WriteValuesParameter(CastNode cell, ISqlWriter writer, int parentPrecedence)
    {
        if (writer.Profile.Family is not (DatabaseFamily.MySql or DatabaseFamily.MariaDb))
        {
            writer.Visit(cell.Value, parentPrecedence);
            return;
        }

        var type = cell.ResultType;
        var facets = type.Facets;
        if (facets.Domain is not null || facets.ElementType is not null || cell.ConversionId is not null)
            throw ExpansionSelect.Unsupported(writer.Profile, "values.parameter-result-wire");
        var target = type.Id.Value switch
        {
            "int8" or "int16" or "int32" or "int64" => "SIGNED",
            "uint8" or "uint16" or "uint32" or "uint64" => "UNSIGNED",
            "text" => "CHAR CHARACTER SET utf8mb4",
            "binary" => "BINARY",
            "date" => "DATE",
            "time" or "timestamp" => FormattableString.Invariant(
                $"{(type.Id.Value == "time" ? "TIME" : "DATETIME")}({facets.Precision ?? 6})"),
            // 29 integral digits plus 28 fractional digits cover the entire CLR Decimal domain.
            "decimal" when facets.Precision is null && facets.Scale is null => "DECIMAL(57,28)",
            "decimal" when facets.Precision is int precision && (facets.Scale ?? 0) <= 30 =>
                FormattableString.Invariant($"DECIMAL({precision},{facets.Scale ?? 0})"),
            _ => throw ExpansionSelect.Unsupported(writer.Profile, "values.parameter-result-wire")
        };
        writer.Write("CAST(");
        writer.Visit(cell.Value, 0);
        writer.Write(" AS " + target + ")");
    }

    internal static bool TryWrite(SqlNode node, ISqlWriter writer, int parentPrecedence, DialectCapabilitySet capabilities)
    {
        if (node is SelectNode && AggregateSqlWriter.TryWrite(node, writer, parentPrecedence)) return true;
        if (ProductSqlWriter.TryWrite(node, writer, parentPrecedence)) return true;
        if (SelectComparisonWriter.TryWrite(node, writer)) return true;
        if (PhysicalLocatorWriter.TryWriteHeapPredicate(node, writer, capabilities)) return true;
        switch (node)
        {
            case TableProjectionNode relation:
                WriteTableProjection(relation, writer);
                return true;
            case QueryNode { SelectOption: not null } query:
                SelectModifierWriter.WriteOption(query, writer, parentPrecedence);
                return true;
            case SelectNode { ViewAccess: ViewAccess.CheckOption }:
                throw ExpansionSelect.Unsupported(writer.Profile, "view.check-option-context");
            case SelectNode { ViewAccess: ViewAccess.ReadOnly } view:
                writer.Visit(view with { ViewAccess = ViewAccess.Default }, parentPrecedence);
                return true;
            case SetNode { ViewAccess: ViewAccess.ReadOnly } view:
                writer.Visit(view with { ViewAccess = ViewAccess.Default }, parentPrecedence);
                return true;
            case CastNode { ValuesParameterType: true } cell:
                WriteValuesParameter(cell, writer, parentPrecedence);
                return true;
            case PhysicalLocatorNode locator:
                PhysicalLocatorWriter.Write(locator, writer, capabilities);
                return true;
            case ParameterNode { Constraint: not ParameterValueConstraint.None } parameter:
                writer.Write(writer.NextParameter(parameter.Slot, -1, parameter.Type, parameter.Constraint));
                return true;
            case SelectNode { LimitPercent: true }:
                throw ExpansionSelect.Unsupported(writer.Profile, "fetch.percent-needs-ranking");
            case SelectNode { LimitWithTies: true } page:
                writer.Visit(page with { Limit = null, Offset = null, LimitWithTies = false, LockClause = null }, parentPrecedence);
                QueryTailWriter.Write(page.Limit, page.Offset, true, writer);
                WriteLock(page, writer);
                return true;
            case ReturningProjectionNode { Image: not null } returning:
                DataChangeDeltaLowering.WriteProjection(returning, writer);
                return true;
            case NestedOptionalRowNode optional:
                OptionalRowWriter.Write(optional, writer);
                return true;
            case NestedMultisetNode nested:
                MultisetQueryWriter.Write(nested, writer);
                return true;
            case AggregateCallNode { Operation: AggregateId.MultisetAgg or AggregateId.MultisetAggDistinct } multiset:
                MultisetAggregateWriter.Write(multiset, writer);
                return true;
            case OverNode over when MultisetQueryWriter.TryWriteWindow(over, writer):
                return true;
            case ArithmeticNode arithmetic:
                ArithmeticScalarWriter.Write(arithmetic, writer);
                return true;
            case InSubqueryNode membership:
                SubqueryWriter.Membership(membership, writer);
                return true;
            case ScalarSubqueryNode scalar:
                SubqueryWriter.Scalar(scalar, writer);
                return true;
            case ExistsNode exists:
                SubqueryWriter.Exists(exists, writer);
                return true;
            case WindowNode window:
                WindowSpecificationWriter.Write(window, writer);
                return true;
            case SelectNode { Ctes.IsEmpty: false } select:
                CteClauseWriter.WriteSelect(select, writer, parentPrecedence);
                return true;
            case SelectNullTestNode test:
                SelectNullTestWriter.Write(test, writer);
                return true;
            case SelectNode { Hint: not null } hinted:
                SelectModifierWriter.WriteHintedBlock(hinted, writer);
                return true;
            case SetNode set:
                CompoundQueryWriter.Write(set, writer);
                return true;
            case InsertNode insert:
                InsertStatementRenderer.Write(insert, writer);
                return true;
            case ExcludedNode excluded:
                InsertStatementRenderer.WriteExcluded(excluded, writer);
                return true;
            case UpdateNode or DeleteNode:
                MutationStatementRenderer.Write((DmlNode)node, writer);
                return true;
            case RelationDecorationNode { Only: true, Source: TableNode physical }:
                if (writer.Profile.Family != DatabaseFamily.PostgreSql)
                    throw ExpansionSelect.Unsupported(writer.Profile, "table.only.postgresql");
                writer.Write("ONLY ");
                writer.Visit(physical, 0);
                return true;
            case RelationDecorationNode { Lateral: true } lateral:
                WriteLateral(lateral, writer);
                return true;
            case RelationDecorationNode { Sample: not null } sampled:
                TableSampleWriter.Write(sampled, writer);
                return true;
            case TableNode { IndexHints.IsEmpty: false } hinted:
                TableIndexWriter.Write(hinted, writer);
                return true;
            case JoinedRelationNode group:
                JoinClauseWriter.WriteGroup(group, writer);
                return true;
            case JsonTableNode jsonTable:
                DocumentTableWriter.Write(jsonTable, writer);
                return true;
            case XmlTableNode xmlTable:
                DocumentTableWriter.Write(xmlTable, writer);
                return true;
            case RangeContainsNode contains:
                PostgresTypeWriter.Write(contains, writer);
                return true;
            case UdtConstructorNode constructor:
                CompositeWriter.Write(constructor, writer);
                return true;
            case UdtMemberNode member:
                CompositeWriter.Write(member, writer);
                return true;
            case SequenceValueNode sequence:
                CompositeWriter.Write(sequence, writer);
                return true;
        }
        if (node is SqlFragmentQueryNode queryFragment)
        {
            SqlFragmentWriter.WriteQuery(queryFragment, writer);
            return true;
        }
        if (node is SqlFragmentTableNode tableFragment)
        {
            SqlFragmentWriter.WriteTable(tableFragment, writer);
            return true;
        }
        if (node is SqlFragmentCommandNode command)
        {
            SqlFragmentWriter.WriteComplete(command.Fragment, writer);
            return true;
        }
        if (node is SqlFragmentStorageNode storage)
        {
            SqlFragmentWriter.WriteComplete(storage.Fragment, writer);
            return true;
        }
        if (node is IdentifierPartNode identifier)
        {
            writer.Write(writer.Identifier(identifier.Name));
            return true;
        }
        if (node is KeywordPartNode keyword)
        {
            writer.Write(keyword.Text);
            return true;
        }
        if (node is SqlPartListNode parts)
        {
            SqlFragmentWriter.WriteParts(parts, writer);
            return true;
        }
        if (node is SqlFragmentNode fragment)
        {
            SqlFragmentWriter.Write(fragment, writer);
            return true;
        }
        if (DdlStatementRenderer.TryWrite(node, writer) || AtomSqlWriter.TryWrite(node, writer) || RowPredicatesWriter.TryWrite(node, writer)) return true;
        if (node is KeyedMergeNode keyed)
        {
            KeyedMergeRenderer.Write(keyed, writer);
            return true;
        }
        if (node is JsonConstructionNode json)
        {
            JsonFunctionWriter.Write(json, writer);
            return true;
        }
        if (node is XmlConstructionNode xml)
        {
            XmlFunctionWriter.Write(xml, writer);
            return true;
        }
        if (node is PredicateNode { Operation: PredicateOperation.IsJson or PredicateOperation.IsDocument } predicate)
        {
            DocumentPredicateWriter.Write(predicate, writer);
            return true;
        }
        if (node is AggregateCallNode { Operation: AggregateId.JsonArrayAgg or AggregateId.JsonbArrayAgg or
            AggregateId.JsonObjectAgg or AggregateId.JsonbObjectAgg or AggregateId.Xmlagg } aggregate)
        {
            DocumentAggregateWriter.Write(aggregate, writer);
            return true;
        }
        if (node is MergeNode merge)
        {
            MergeRenderer.Write(merge, writer);
            return true;
        }
        if (node is JoinNode join)
        {
            JoinClauseWriter.Write(join, writer);
            return true;
        }
        if (node is TableFunctionNode tableFunction) return TableFunctionWriter.TryWrite(tableFunction, writer);
        if (node is NamedFunctionNode named)
        {
            NamedFunctionWriter.Write(named, capabilities, writer);
            return true;
        }
        if (node is FunctionNode function)
        {
            if (function.Function is FunctionId.Xmlcomment or FunctionId.Xmlconcat)
            {
                XmlFunctionWriter.Write(function, writer);
                return true;
            }
            if (function.Function == FunctionId.Grouping)
            {
                GroupingRenderer.WriteIndicator(function, writer);
                return true;
            }
            if (function.Function is FunctionId.Array or FunctionId.ArrayGet or FunctionId.ArrayContains or
                FunctionId.ArrayOverlap or FunctionId.ArrayConcat or FunctionId.ArrayAppend or FunctionId.ArrayPrepend or
                FunctionId.Cardinality or FunctionId.ArrayRemove or FunctionId.ArrayReplace or
                FunctionId.ArrayToString or FunctionId.StringToArray or FunctionId.ArrayLength or FunctionId.ArrayFill or FunctionId.ArrayReverse)
            {
                ArrayFunctionWriter.Write(function, writer);
                return true;
            }
            if (ScalarFunctionWriter.TryWrite(function, writer)) return true;
        }
        return AggregateSqlWriter.TryWrite(node, writer);
    }

    // The SELECT writer appends this tail to the owning query block.
    internal static void WriteLock(SelectNode select, ISqlWriter writer)
    {
        if (select.LockClause is not { } clause) return;
        var profile = writer.Profile;
        if (profile.Family == DatabaseFamily.Sqlite) throw ExpansionSelect.Unsupported(profile, "lock.sqlite");
        bool pg = profile.Family == DatabaseFamily.PostgreSql;
        bool maria = profile.Family == DatabaseFamily.MariaDb;
        if (!pg && clause.Strength is LockStrength.NoKeyUpdate or LockStrength.KeyShare)
            throw ExpansionSelect.Unsupported(profile, "lock.strength");
        if (maria && !clause.Of.IsEmpty) throw ExpansionSelect.Unsupported(profile, "lock.of");
        if (!maria && clause.Wait == LockWait.WaitFor)
            throw ExpansionSelect.Unsupported(profile, "lock.wait.multiple-statements");
        if ((clause.Wait == LockWait.WaitFor) != clause.WaitSeconds.HasValue || clause.WaitSeconds is < 0)
            throw new KordaOrmException("KORM-QUERY-002", "Lock", "WAIT seconds are inconsistent with the lock mode.");
        var tables = new Dictionary<RelationId, TableNode>();
        var nullable = new HashSet<RelationId>();
        if (select.From is TableNode first) tables.Add(first.Relation, first);
        foreach (var join in select.Joins)
        {
            if (join.JoinKind is JoinKind.Right or JoinKind.NaturalRight or JoinKind.Full or JoinKind.NaturalFull)
                nullable.UnionWith(tables.Keys);
            if (join.Right is not TableNode table || join.JoinKind is JoinKind.LeftSemi or JoinKind.LeftAnti) continue;
            tables.Add(table.Relation, table);
            if (join.JoinKind is JoinKind.Left or JoinKind.LateralLeft or JoinKind.NaturalLeft or JoinKind.Full or JoinKind.NaturalFull)
                nullable.Add(table.Relation);
        }
        if (clause.Of.Any(id => !tables.ContainsKey(id)))
            throw new KordaOrmException("KORM-SCOPE-001", "Lock.Of", "The OF table must be physical and local to the locked query.");
        if (pg)
        {
            if (select.Distinct.Kind != SelectDistinctKind.All || !select.GroupBy.IsEmpty || select.Having is not null ||
                QueryExpressions.Children(select).Any(n => QueryExpressions.ContainsAggregate(n) || QueryExpressions.ContainsWindow(n)))
                throw ExpansionSelect.Unsupported(profile, "lock.grouped-or-windowed-select");
            if ((clause.Of.IsEmpty && nullable.Count != 0) || clause.Of.Any(nullable.Contains))
                throw ExpansionSelect.Unsupported(profile, "lock.nullable-side");
        }

        writer.Write(clause.Strength switch
        {
            LockStrength.Update => " FOR UPDATE",
            LockStrength.Share when maria => " LOCK IN SHARE MODE",
            LockStrength.Share => " FOR SHARE",
            LockStrength.NoKeyUpdate => " FOR NO KEY UPDATE",
            LockStrength.KeyShare => " FOR KEY SHARE",
            _ => throw ExpansionSelect.Unsupported(profile, "lock.strength")
        });
        if (!clause.Of.IsEmpty)
        {
            writer.Write(" OF ");
            for (int i = 0; i < clause.Of.Length; i++)
            {
                if (i > 0) writer.Write(", ");
                var table = tables[clause.Of[i]];
                writer.Write(writer.Quote(new SqlName([table.Alias ?? table.Name.Segments[^1]])));
            }
        }
        writer.Write(clause.Wait switch
        {
            LockWait.Wait => "",
            LockWait.NoWait => " NOWAIT",
            LockWait.SkipLocked => " SKIP LOCKED",
            LockWait.WaitFor => " WAIT " + clause.WaitSeconds!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
            _ => throw ExpansionSelect.Unsupported(profile, "lock.wait")
        });
    }
    private static void WriteLateral(RelationDecorationNode table, ISqlWriter writer)
    {
        var source = table.Source;
        if (source is TableFunctionNode or JsonTableNode or XmlTableNode || JoinClauseWriter.Independent(source))
        {
            writer.Visit(source, 0);
            return;
        }
        if (writer.Profile.Family is not (DatabaseFamily.PostgreSql or DatabaseFamily.MySql))
            throw ExpansionSelect.Unsupported(writer.Profile, "table.lateral-derived");
        writer.Write("LATERAL ");
        if (source is DerivedTableNode)
        {
            writer.Visit(source, 0);
            return;
        }
        writer.Write("(SELECT * FROM ");
        writer.Visit(source, 0);
        writer.Write(") AS " + writer.Quote(new([table.Alias])));
    }

}
