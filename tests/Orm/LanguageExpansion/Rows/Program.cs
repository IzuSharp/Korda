using System.Runtime.CompilerServices;
using Korda.Orm;

if (RuntimeFeature.IsDynamicCodeSupported)
    throw new InvalidOperationException("Rows must be checked using Native AOT.");

RowAliasChecks.Run();
var table = Table.Define(new SqlName(["measurements"]));
IField[] fields = Enumerable.Range(1, 23)
    .Select(i => (IField)table.Column($"c{i}", SqlTypes.Int32)).ToArray();
var wide = Sql.Row(fields);
var same = Sql.Row(fields);
var query = Sql.SelectDynamic(fields).From(table);
fields[0] = table.Column("changed", SqlTypes.Text);
Check(wide.Degree == 23 && wide.Types.Length == 23 && wide.Types[0] == SqlTypes.Int32.Descriptor,
    "The source array mutated a frozen row.");
Check(wide.Node.Items[0] is ColumnNode column && column.Name.Segments[0] == "c1", "Lost the original column.");
Check(wide.IsDistinctFrom(same).Node is RowCompareNode { Comparison: ComparisonKind.IsDistinctFrom },
    "Row distinctness was reduced to ordinary inequality.");
Check(wide.IsNotDistinctFrom(same).Node is RowCompareNode { Comparison: ComparisonKind.IsNotDistinctFrom },
    "Null-safe equality lost its SQL operator.");
Check(wide.IsNull().Node is RowNullTestNode { Negated: false } &&
      wide.IsNotNull().Node is RowNullTestNode { Negated: true }, "Mixed-NULL rules lost their independent polarity.");
Check(wide.NotIn(query).Node is RowInNode { Negated: true } membership && ReferenceEquals(query.Node, membership.Query),
    "NOT IN lost its ordered subquery.");
Reject("KORM-QUERY-002", () => wide.Eq(Sql.Row(fields[1..])));
Reject("KORM-TYPE-003", () => wide.Eq(Sql.Row(fields)));
Reject("KORM-QUERY-002", () => wide.In(Sql.SelectDynamic(fields[1..])));
var converted = table.Column("v", SqlTypes.Int32, "declared.read");
Reject("KORM-TYPE-003", () => Sql.Row([converted]).Eq(Sql.Row([table.Column("v", SqlTypes.Int32)])));
Reject("KORM-QUERY-002", () => Sql.Row(Array.Empty<IField>()));

var calls = new List<int>();
var tracked = SqlTypes.Define<int>(SqlTypes.Int32.Descriptor, value => { calls.Add(value); return value; });
var f = table.Column("n", tracked);
var nine = Sql.Row(f, f, f, f, f, f, f, f, f);
var row = new Row<int,int,int,int,int,int,int,int,int>(1, 2, 3, 4, 5, 6, 7, 8, 9);
var condition = RowOperations.Ge(nine, row);
Check(condition.Node is RowCompareNode { Comparison: ComparisonKind.Ge } compared &&
      compared.Right.Items.Cast<ParameterNode>().Select(p => p.Slot).Distinct().Count() == 9,
      "A value row must retain nine distinct, ordered physical inputs.");
Check(calls.SequenceEqual(Enumerable.Range(1, 9)), "Captures must use their original policies once, left to right.");
Console.WriteLine("Verified typed and variable-degree SQL rows with Native AOT.");

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

static void Reject(string code, Action action)
{
    try { action(); }
    catch (KordaOrmException error) when (error.Code == code) { return; }
    catch (ArgumentException error) when (Equals(error.Data["KordaCode"], code)) { return; }
    throw new InvalidOperationException("Expected " + code);
}

internal static partial class RowAliasChecks
{
    internal static void Run() => Exercise();
    static partial void Exercise();

    private static void Check(Condition included, Condition excluded, RowValueNode value, int degree)
    {
        if (included.Node is not TruthNode { Value: false } || excluded.Node is not TruthNode { Value: true } ||
            value.Items.Length != degree || value.Items.Any(member => member is not ParameterNode) ||
            value.Items.Cast<ParameterNode>().Select(member => member.Slot).Distinct().Count() != degree)
            throw new InvalidOperationException("Empty row membership or positional record capture lost its semantics.");
    }
}
