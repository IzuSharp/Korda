using System.Collections.Immutable;

namespace Korda.Orm;

internal sealed class DataChangeDeltaLowering(SqlProfile profile, ExpansionNames names, Action<string>? report) : ExpansionTree
{
    private readonly Dictionary<CteId, CteDefinitionNode> changes = [];
    private readonly ImmutableArray<CteDefinitionNode>.Builder definitions = ImmutableArray.CreateBuilder<CteDefinitionNode>();
    private ImmutableHashSet<CteId> visible = [];

    internal static SqlNode Apply(SqlNode root, SqlProfile profile, Action<string>? report = null)
    {
        var scan = new Detection();
        scan.Visit(root);
        if (!scan.Found) return root;
        if (root is not (SelectNode or SetNode or InsertNode or UpdateNode or DeleteNode or MergeNode))
            throw ExpansionSelect.Unsupported(profile, "delta.table.statement-context");
        var pass = new DataChangeDeltaLowering(profile, new ExpansionNames(root), report);
        return pass.Hoist(root);
    }

    private sealed class Detection : ExpansionTree
    {
        internal bool Found { get; private set; }
        protected override SqlNode RewriteNode(SqlNode node)
        {
            if (node is DataChangeDeltaNode) Found = true;
            return Found ? node : Children(node);
        }
    }

    private SqlNode Hoist(SqlNode root)
    {
        var existing = root switch { SelectNode s => s.Ctes, SetNode s => s.Ctes, _ => DmlValidator.Ctes((DmlNode)root) };
        foreach (var definition in existing)
            Declare((CteDefinitionNode)Visit(definition));
        // Visit the outer body after its source CTEs. A change used by an earlier
        // definition is inserted just before that definition, with its original
        // dependencies still in lexical scope.
        var rewritten = Visit(With(root, []));
        return With(rewritten, definitions.ToImmutable());
    }

    private static SqlNode With(SqlNode root, ImmutableArray<CteDefinitionNode> ctes) => root switch
    {
        SelectNode select => select with { Ctes = ctes }, SetNode set => set with { Ctes = ctes },
        InsertNode insert => insert with { Ctes = ctes }, UpdateNode update => update with { Ctes = ctes },
        DeleteNode delete => delete with { Ctes = ctes }, MergeNode merge => merge with { Ctes = ctes },
        _ => throw DmlValidator.Invalid("Delta", "A data change needs an outer statement with a WITH clause.")
    };

    private void Declare(CteDefinitionNode definition)
    {
        definitions.Add(definition);
        visible = visible.Add(definition.Id);
    }

    protected override SqlNode RewriteNode(SqlNode node)
    {
        if (node is not DataChangeDeltaNode delta) return Children(node);
        if (!changes.TryGetValue(delta.Change, out var change))
        {
            if (profile.Family != DatabaseFamily.PostgreSql || profile.MinimumVersion.Major != 18 || profile.MaximumExclusive > new Version(19, 0))
                throw ExpansionSelect.Unsupported(profile, "delta." + Event(delta.Image) + "." + Verb(delta.Mutation) + ".writable-cte");
            var body = (DmlNode)Visit(delta.Mutation);
            // A nested local CTE referenced by the change cannot be detached
            // from its declaration. Validate the actual outer visibility here.
            DmlValidator.Validate(body, visible, "Delta.Mutation");
            if (delta.Image == DataChangeImage.Final) RequireFinal(body);
            var output = DmlValidator.Returning(body)!;
            string? action = body is MergeNode merge && merge.Clauses.Any(clause =>
                delta.Image == DataChangeImage.Old ? clause.Action is MergeInsert : clause.Action is MergeDelete)
                ? names.Take("_korda_action") : null;
            output = output with { Image = delta.Image, ImageAlias = names.Take("_korda_image"), MergeActionAlias = action };
            body = body switch
            {
                InsertNode n => n with { Returning = output }, UpdateNode n => n with { Returning = output },
                DeleteNode n => n with { Returning = output }, MergeNode n => n with { Returning = output },
                _ => throw DmlValidator.Invalid("Delta", "Unexpected data-change operation.")
            };
            var shape = action is null ? delta.Shape : ResultShape.Flat(delta.Shape.Columns.Add(
                new(delta.Shape.Columns.Length, action, SqlTypes.Text.Descriptor)));
            var captured = SqlSemanticBuilder.DefineCte(CteId.Allocate(), names.Take("_korda_delta"), shape, body, false);
            Declare(captured);
            change = action is null ? captured : FilterActions(delta, captured, action);
            changes.Add(delta.Change, change);
            report?.Invoke("delta.writable-cte");
        }
        return new CteReferenceNode(change.Id, delta.Relation, delta.Alias);
    }

    private CteDefinitionNode FilterActions(DataChangeDeltaNode delta, CteDefinitionNode raw, string action)
    {
        var source = new CteReferenceNode(raw.Id, RelationId.Allocate(), names.Take("_korda_rows"));
        var cols = delta.Shape.Columns.Select(c => new ProjectionItem(
            new ColumnNode(source.Relation, new([c.Alias]), c.Type, c.ConversionId), c.Alias, c.Type)).ToImmutableArray();
        var keep = new CompareNode(ComparisonKind.Ne, new ColumnNode(source.Relation, new([action]), SqlTypes.Text.Descriptor),
            new LiteralNode(new TypedLiteral.TextValue(delta.Image == DataChangeImage.Old ? "INSERT" : "DELETE"), SqlTypes.Text.Descriptor));
        var relation = SqlSemanticBuilder.DefineCte(CteId.Allocate(), names.Take("_korda_visible"),
            delta.Shape, ExpansionSelect.From(source, cols, keep), false);
        Declare(relation);
        return relation;
    }

    private void RequireFinal(DmlNode body)
    {
        var target = DmlValidator.Target(body);
        bool inserts = body is InsertNode || body is MergeNode m && m.Clauses.Any(c => c.Action is MergeInsert);
        bool updates = body is UpdateNode or InsertNode { Conflict.Action: ConflictAction.DoUpdate } ||
            body is MergeNode merge && merge.Clauses.Any(c => c.Action is MergeUpdate);
        if (inserts && !target.InsertImageIsFinal)
            throw ExpansionSelect.Unsupported(profile, "delta.final." + Verb(body) + ".after-insert-effects");
        if (updates && !target.UpdateImageIsFinal)
            throw ExpansionSelect.Unsupported(profile, "delta.final." + Verb(body) + ".after-update-effects");
    }

    private static string Event(DataChangeImage image) => image switch { DataChangeImage.Old => "old", DataChangeImage.New => "new", _ => "final" };
    private static string Verb(DmlNode body) => body switch { InsertNode => "insert", UpdateNode => "update", DeleteNode => "delete", _ => "merge" };

    internal static void WriteProjection(ReturningProjectionNode output, ISqlWriter writer)
    {
        string alias = writer.Quote(new([output.ImageAlias!]));
        writer.Write(output.Image == DataChangeImage.Old ? "WITH (OLD AS " : "WITH (NEW AS ");
        writer.Write(alias + ") ");
        for (int i = 0; i < output.Items.Length; i++)
        {
            if (i != 0) writer.Write(", ");
            if (output.Items[i].Expression is not ColumnNode column || column.Relation != output.Target)
                throw DmlValidator.Invalid("Delta", "An image must select a physical target column.");
            writer.Write(alias + "." + writer.Identifier(column.Name) + " AS " + writer.Quote(new([output.Items[i].Alias])));
        }
        if (output.MergeActionAlias is { } action)
            writer.Write(", merge_action() AS " + writer.Quote(new([action])));
    }
}
