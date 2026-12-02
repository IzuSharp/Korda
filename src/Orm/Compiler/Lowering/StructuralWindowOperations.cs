using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal static partial class StructuralWindowOperations
{
    internal static object? Apply(string owner, string name, object? receiver, object?[] args, IOperation at)
    {
        if (owner == nameof(Sql)) return Function(name, args, at);
        if (owner == nameof(NameOperations) && name == nameof(NameOperations.As))
            return args switch
            {
                [SqlName alias] => alias.As(),
                [SqlName alias, WindowSpec specification] => alias.As(specification),
                _ => throw Unknown(at)
            };
        if (owner == nameof(WindowedAggregateOperations) && args is [IField value, null or WindowSpec])
            return Aggregate(name, value, (WindowSpec?)args[1], at);
        if (owner == nameof(WindowBound))
            return (name, args) switch
            {
                ("Preceding", [long offset]) => WindowBound.Preceding(offset),
                ("Following", [long offset]) => WindowBound.Following(offset),
                ("Preceding", [Field<long> offset]) => WindowBound.Preceding(offset),
                ("Following", [Field<long> offset]) => WindowBound.Following(offset),
                _ => throw Unknown(at)
            };
        if (receiver is WindowFrameStart frame && name == nameof(WindowFrameStart.And) && args is [WindowBound end])
            return frame.And(end);
        if (args is [Query<object> query, ..])
            return (name, args) switch
            {
                ("Window", [_, NamedWindow definition]) => query.Window(definition),
                ("WithWindows", [_, IEnumerable<NamedWindow> definitions]) => query.WithWindows(definitions),
                ("GetWindows", [_]) => query.GetWindows(),
                _ => throw Unknown(at)
            };
        if (args is [NamedWindow definitionOnly])
            return name switch
            {
                "GetName" => definitionOnly.GetName(),
                "GetSpecification" => definitionOnly.GetSpecification(),
                _ => throw Unknown(at)
            };
        if (args is [WindowSpec spec, ..]) return Specification(name, spec, args, at);
        return args.FirstOrDefault() switch
        {
            Field<short> field => OnField(name, field, args, at),
            Field<short?> field => OnField(name, field, args, at),
            Field<float> field => OnField(name, field, args, at),
            Field<float?> field => OnField(name, field, args, at),
            Field<decimal> field => OnField(name, field, args, at),
            Field<int> field => OnField(name, field, args, at),
            Field<int?> field => OnField(name, field, args, at),
            Field<long> field => OnField(name, field, args, at),
            Field<long?> field => OnField(name, field, args, at),
            Field<double> field => OnField(name, field, args, at),
            Field<double?> field => OnField(name, field, args, at),
            Field<decimal?> field => OnField(name, field, args, at),
            Field<string> field => OnField(name, field, args, at),
            _ => throw Unknown(at)
        };
    }

    private static object? Specification(string name, WindowSpec spec, object?[] args, IOperation at) => (name, args) switch
    {
        ("As", [_, string window]) => spec.As(window),
        ("PartitionBy", [_, IField[] partition]) => spec.PartitionBy(partition),
        ("OrderBy", [_, SortField[] order]) => spec.OrderBy(order),
        ("Rows", [_, WindowBound start]) => spec.Rows(start),
        ("Range", [_, WindowBound start]) => spec.Range(start),
        ("Groups", [_, WindowBound start]) => spec.Groups(start),
        ("RowsBetween", [_, WindowBound start]) => spec.RowsBetween(start),
        ("RangeBetween", [_, WindowBound start]) => spec.RangeBetween(start),
        ("GroupsBetween", [_, WindowBound start]) => spec.GroupsBetween(start),
        ("RowsBetween", [_, WindowBound start, WindowBound end]) => spec.RowsBetween(start, end),
        ("RangeBetween", [_, WindowBound start, WindowBound end]) => spec.RangeBetween(start, end),
        ("GroupsBetween", [_, WindowBound start, WindowBound end]) => spec.GroupsBetween(start, end),
        ("Exclude", [_, WindowExclusion value]) => spec.Exclude(value),
        ("GetWindowDefinition", [_]) => spec.GetWindowDefinition(),
        ("GetPartitionBy", [_]) => spec.GetPartitionBy(),
        ("GetOrderBy", [_]) => spec.GetOrderBy(),
        ("GetFrameUnits", [_]) => spec.GetFrameUnits(),
        ("GetFrameStart", [_]) => spec.GetFrameStart(),
        ("GetFrameEnd", [_]) => spec.GetFrameEnd(),
        ("GetExclude", [_]) => spec.GetExclude(),
        ("WithFrameUnits", [_, null or WindowFrameUnit]) => spec.WithFrameUnits((WindowFrameUnit?)args[1]),
        ("WithFrameStart", [_, WindowBound start]) => spec.WithFrameStart(start),
        ("WithFrameEnd", [_, WindowBound end]) => spec.WithFrameEnd(end),
        ("WithExclude", [_, null or WindowExclusion]) => spec.WithExclude((WindowExclusion?)args[1]),
        _ => throw Unknown(at)
    };

    private static object? OnField<T>(string name, Field<T> field, object?[] args, IOperation at) => (name, args) switch
    {
        ("GetAggregateFields", [_]) => field.GetAggregateFields(),
        ("GetWithinGroupOrderBy", [_]) => field.GetWithinGroupOrderBy(),
        ("WithAggregateFields", [_, IEnumerable<IField> values]) => field.WithAggregateFields(values),
        ("WithWithinGroupOrderBy", [_, IEnumerable<SortField> values]) => field.WithWithinGroupOrderBy(values),
        ("WithinGroupOrderBy", [_, SortField[] values]) => field.WithinGroupOrderBy(values),
        ("WithinGroupOrderBy", [_, IEnumerable<SortField> values]) => field.WithinGroupOrderBy(values),
        ("Over", [_]) => field.Over(),
        ("Over", [_, WindowSpec spec]) => field.Over(spec),
        ("Over", [_, NamedWindow window]) => field.Over(window),
        ("Over", [_, string nameValue]) => field.Over(nameValue),
        ("Over", [_, SqlName nameValue]) => field.Over(nameValue),
        ("PartitionBy", [_, IField[] fields]) => field.PartitionBy(fields),
        ("FromFirst", [_]) => field.FromFirst(),
        ("FromLast", [_]) => field.FromLast(),
        ("IgnoreNulls", [_]) => field.IgnoreNulls(),
        ("RespectNulls", [_]) => field.RespectNulls(),
        ("GetFromFirstOrLast", [_]) => field.GetFromFirstOrLast(),
        ("GetNullTreatment", [_]) => field.GetNullTreatment(),
        ("GetTiles", [_]) => field.GetTiles(),
        ("GetWindowDefault", [_]) => field.GetWindowDefault(),
        ("GetWindowDefinition", [_]) => field.GetWindowDefinition(),
        ("GetWindowField", [_]) => field.GetWindowField(),
        ("GetWindowName", [_]) => field.GetWindowName(),
        ("GetWindowOffset", [_]) => field.GetWindowOffset(),
        ("GetWindowSpecification", [_]) => field.GetWindowSpecification(),
        ("WithFromFirstOrLast", [_, WindowValueOrigin origin]) => field.WithFromFirstOrLast(origin),
        ("WithNullTreatment", [_, NullTreatment policy]) => field.WithNullTreatment(policy),
        ("WithTiles", [_, Field<int> buckets]) => field.WithTiles(buckets),
        ("WithWindowDefault", [_, null or IField]) => field.WithWindowDefault((IField?)args[1]),
        ("WithWindowDefinition", [_, null or NamedWindow]) => field.WithWindowDefinition((NamedWindow?)args[1]),
        ("WithWindowField", [_, IField next]) => field.WithWindowField(next),
        ("WithWindowName", [_, null or SqlName]) => field.WithWindowName((SqlName?)args[1]),
        ("WithWindowOffset", [_, null or Field<int>]) => field.WithWindowOffset((Field<int>?)args[1]),
        ("WithWindowSpecification", [_, null or WindowSpec]) => field.WithWindowSpecification((WindowSpec?)args[1]),
        _ => throw Unknown(at)
    };

    private static StructuralSqlOperand.Unproved Unknown(IOperation at) =>
        new(at, "ORMPC004", "The window requires closed operands with known SQL types.");
}
