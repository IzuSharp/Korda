using System.Collections.Immutable;

namespace Korda.Orm;

internal sealed record ProductRowFactor(AggregateCallNode Call) : SqlNode(NodeKind.Function);

// MariaDB has numeric MIN/MAX window aggregates, but no window JSON_ARRAYAGG.
// Within an ordered partition SQL frames are contiguous. Number its rows, let
// native MIN/MAX identify the frame endpoints, and fold the corresponding rows.
internal sealed class MariaProductFrames(ExpansionNames names, string number)
{
    internal sealed record Frame(string Factor, string Partition, string Position, string Low, string High, WindowNode Window);
    private readonly List<Frame> frames = [];
    private readonly Dictionary<SqlNode,string> keys = new(ReferenceEqualityComparer.Instance);
    private readonly LiteralNode tie = ExpansionSelect.Number(1);

    internal Frame? Find(string alias) => frames.Find(f => f.Factor == alias);

    internal SelectNode Prepare(SelectNode select)
    {
        var fields = select.Projection.ToBuilder();
        var windows = new WindowResolver(select.Windows);
        for (int i = 0; i < select.Projection.Length; i++)
        {
            if (fields[i].Expression is not ProductCollection { Window: { } over } collection) continue;
            if (!collection.Call.WithinGroup.IsEmpty)
                throw SqlSemanticBuilder.InvalidAggregate("An independent PRODUCT input ordering is unavailable inside this window.");
            var window = over.InlineWindow is { } inline ? windows.Resolve(inline) : windows.Resolve(over.WindowName!);
            foreach (var key in window.Partition.Concat(window.Order.Select(sort => sort.Expression)))
            {
                if (keys.ContainsKey(key)) continue;
                string label = names.Take("__korda_window_key");
                keys.Add(key, label);
                var type = SqlSemanticBuilder.RelationalFieldType(key) ?? throw SqlSemanticBuilder.InvalidWindow("Missing key type.");
                fields.Add(new(key,label,type));
            }
            frames.Add(new(fields[i].Alias,names.Take("__korda_partition"),names.Take("__korda_position"),
                names.Take("__korda_frame_low"),names.Take("__korda_frame_high"),window));
            fields[i] = fields[i] with { Expression = new ProductRowFactor(collection.Call) };
        }
        keys.Add(tie,number);
        fields.Add(new(new ProductGroupNumber(),number,ExpansionSelect.Long));
        return select with { Projection = fields.ToImmutable() };
    }

    internal string Write(string input, ISqlWriter writer)
    {
        if (frames.Count == 0) return input;
        string positions = names.Take("__korda_frame_positions");
        string ranges = names.Take("__korda_frames");
        var view = new KeyWriter(writer,keys);
        string Q(string s) => writer.Quote(new SqlName([s]));
        var tiebreaker = new SortNode(tie,SortDirection.Ascending,NullOrder.Unspecified);
        writer.Write(", " + Q(positions) + " AS (SELECT " + Q(input) + ".*");
        foreach (var f in frames)
        {
            writer.Write(", ");
            if (f.Window.Partition.IsEmpty) writer.Write("1");
            else
            {
                writer.Write("DENSE_RANK() OVER (ORDER BY ");
                writer.Write(string.Join(", ",f.Window.Partition.Select(k => Q(keys[k]))));
                writer.Write(")");
            }
            writer.Write(" AS " + Q(f.Partition) + ", ROW_NUMBER() OVER (");
            WindowSpecificationWriter.Write(f.Window with { Order=f.Window.Order.Add(tiebreaker),Frame=null },view);
            writer.Write(") AS " + Q(f.Position));
        }
        writer.Write(" FROM " + Q(input) + "), " + Q(ranges) + " AS (SELECT " + Q(positions) + ".*");
        foreach (var f in frames)
        {
            // ROWS resolves peers to individual rows. Use the same frozen ordering
            // as ROW_NUMBER. RANGE/GROUPS keep every peer in the native peer set.
            var spec = f.Window.Frame?.Unit == WindowFrameUnit.Rows
                ? f.Window with { Order=f.Window.Order.Add(tiebreaker) } : f.Window;
            foreach (var (function,label) in new[] { ("MIN",f.Low),("MAX",f.High) })
            {
                writer.Write(", " + function + "(" + Q(f.Position) + ") OVER (");
                WindowSpecificationWriter.Write(spec,view);
                writer.Write(") AS " + Q(label));
            }
        }
        writer.Write(" FROM " + Q(positions) + ")");
        return ranges;
    }

    private sealed class KeyWriter(ISqlWriter parent, IReadOnlyDictionary<SqlNode,string> keys) : ISqlWriter
    {
        public SqlProfile Profile => parent.Profile;
        public string Quote(SqlName name) => parent.Quote(name);
        public void Write(string sql) => parent.Write(sql);
        public void Visit(SqlNode node,int precedence)
        {
            if (keys.TryGetValue(node,out string? key)) Write(Quote(new SqlName([key])));
            else parent.Visit(node,precedence);
        }
        public void VisitCore(SqlNode node,int precedence) => Visit(node,precedence);
        public string NextParameter(SlotId slot,int elementIndex,SqlTypeDescriptor type,ParameterValueConstraint constraint) =>
            parent.NextParameter(slot,elementIndex,type,constraint);
    }
}
