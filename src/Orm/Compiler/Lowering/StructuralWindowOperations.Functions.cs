using System.Numerics;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal static partial class StructuralWindowOperations
{
    private static object Function(string name, object?[] args, IOperation at) => (name, args) switch
    {
        ("Window", []) => Sql.Window(),
        ("RowNumber", []) => Sql.RowNumber(),
        ("Rank", []) => Sql.Rank(),
        ("DenseRank", []) => Sql.DenseRank(),
        ("CumeDist", []) => Sql.CumeDist(),
        ("PercentRank", []) => Sql.PercentRank(),
        ("Window", [NamedWindow parent]) => Sql.Window(parent),
        ("Rank", [IField[] values]) => Sql.Rank(values),
        ("Rank", [IEnumerable<IField> values]) => Sql.Rank(values),
        ("DenseRank", [IField[] values]) => Sql.DenseRank(values),
        ("DenseRank", [IEnumerable<IField> values]) => Sql.DenseRank(values),
        ("CumeDist", [IField[] values]) => Sql.CumeDist(values),
        ("CumeDist", [IEnumerable<IField> values]) => Sql.CumeDist(values),
        ("PercentRank", [IField[] values]) => Sql.PercentRank(values),
        ("PercentRank", [IEnumerable<IField> values]) => Sql.PercentRank(values),
        ("Ntile", [Field<int> buckets]) => Sql.Ntile(buckets),
        (_, [Field<short> field, ..]) => Value(name, field, args, at),
        (_, [Field<short?> field, ..]) => Value(name, field, args, at),
        (_, [Field<int> field, ..]) => Value(name, field, args, at),
        (_, [Field<int?> field, ..]) => Value(name, field, args, at),
        (_, [Field<long> field, ..]) => Value(name, field, args, at),
        (_, [Field<long?> field, ..]) => Value(name, field, args, at),
        (_, [Field<float> field, ..]) => Value(name, field, args, at),
        (_, [Field<float?> field, ..]) => Value(name, field, args, at),
        (_, [Field<double> field, ..]) => Value(name, field, args, at),
        (_, [Field<double?> field, ..]) => Value(name, field, args, at),
        (_, [Field<decimal> field, ..]) => Value(name, field, args, at),
        (_, [Field<decimal?> field, ..]) => Value(name, field, args, at),
        (_, [Field<string> field, ..]) => ReferenceValue(name, field, args, at),
        _ => throw Unknown(at)
    };

    private static IField Value<T>(string name, Field<T> field, object?[] args, IOperation at) where T : struct, INumber<T> =>
        (name, args) switch
        {
            ("FirstValue", [_]) => Sql.FirstValue(field),
            ("LastValue", [_]) => Sql.LastValue(field),
            ("NthValue", [_, Field<int> offset]) => Sql.NthValue(field, offset),
            ("Lead", [_]) => Sql.Lead(field),
            ("Lead", [_, Field<int> offset]) => Sql.Lead(field, offset),
            ("Lead", [_, Field<int> offset, Field<T> fallback]) => Sql.Lead(field, offset, fallback),
            ("Lag", [_]) => Sql.Lag(field),
            ("Lag", [_, Field<int> offset]) => Sql.Lag(field, offset),
            ("Lag", [_, Field<int> offset, Field<T> fallback]) => Sql.Lag(field, offset, fallback),
            ("RatioToReport", [_]) => Sql.RatioToReport(field),
            _ => throw Unknown(at)
        };

    private static IField Value<T>(string name, Field<T?> field, object?[] args, IOperation at) where T : struct, INumber<T> =>
        (name, args) switch
        {
            ("FirstValue", [_]) => Sql.FirstValue(field),
            ("LastValue", [_]) => Sql.LastValue(field),
            ("NthValue", [_, Field<int> offset]) => Sql.NthValue(field, offset),
            ("Lead", [_]) => Sql.Lead(field),
            ("Lead", [_, Field<int> offset]) => Sql.Lead(field, offset),
            ("Lead", [_, Field<int> offset, Field<T?> fallback]) => Sql.Lead(field, offset, fallback),
            ("Lag", [_]) => Sql.Lag(field),
            ("Lag", [_, Field<int> offset]) => Sql.Lag(field, offset),
            ("Lag", [_, Field<int> offset, Field<T?> fallback]) => Sql.Lag(field, offset, fallback),
            ("RatioToReport", [_]) => Sql.RatioToReport(field),
            _ => throw Unknown(at)
        };

    private static IField ReferenceValue(string name, Field<string> field, object?[] args, IOperation at) =>
        (name, args) switch
        {
            ("FirstValueReference", [_]) => (IField)Sql.FirstValueReference(field),
            ("LastValueReference", [_]) => Sql.LastValueReference(field),
            ("NthValueReference", [_, Field<int> offset]) => Sql.NthValueReference(field, offset),
            ("LeadReference", [_]) => Sql.LeadReference(field),
            ("LeadReference", [_, Field<int> offset]) => Sql.LeadReference(field, offset),
            ("LeadReference", [_, Field<int> offset, Field<string> fallback]) => Sql.LeadReference(field, offset, fallback),
            ("LagReference", [_]) => Sql.LagReference(field),
            ("LagReference", [_, Field<int> offset]) => Sql.LagReference(field, offset),
            ("LagReference", [_, Field<int> offset, Field<string> fallback]) => Sql.LagReference(field, offset, fallback),
            _ => throw Unknown(at)
        };

    private static IField Aggregate(string name, IField field, WindowSpec? spec, IOperation at)
    {
        if (name is "AvgOver" or "SumOver")
        {
            bool average = name == "AvgOver";
            return field switch
            {
                Field<short> value => average ? value.AvgOver(spec) : value.SumOver(spec),
                Field<short?> value => average ? value.AvgOver(spec) : value.SumOver(spec),
                Field<int> value => average ? value.AvgOver(spec) : value.SumOver(spec),
                Field<int?> value => average ? value.AvgOver(spec) : value.SumOver(spec),
                Field<long> value => average ? value.AvgOver(spec) : value.SumOver(spec),
                Field<long?> value => average ? value.AvgOver(spec) : value.SumOver(spec),
                Field<float> value => average ? value.AvgOver(spec) : value.SumOver(spec),
                Field<float?> value => average ? value.AvgOver(spec) : value.SumOver(spec),
                Field<double> value => average ? value.AvgOver(spec) : value.SumOver(spec),
                Field<double?> value => average ? value.AvgOver(spec) : value.SumOver(spec),
                Field<decimal> value => average ? value.AvgOver(spec) : value.SumOver(spec),
                Field<decimal?> value => average ? value.AvgOver(spec) : value.SumOver(spec),
                _ => throw Unknown(at)
            };
        }
        return field switch
        {
            Field<short> value => NumericAggregate(name, value, spec, at),
            Field<short?> value => NumericAggregate(name, value, spec, at),
            Field<int> value => NumericAggregate(name, value, spec, at),
            Field<int?> value => NumericAggregate(name, value, spec, at),
            Field<long> value => NumericAggregate(name, value, spec, at),
            Field<long?> value => NumericAggregate(name, value, spec, at),
            Field<float> value => NumericAggregate(name, value, spec, at),
            Field<float?> value => NumericAggregate(name, value, spec, at),
            Field<double> value => NumericAggregate(name, value, spec, at),
            Field<double?> value => NumericAggregate(name, value, spec, at),
            Field<decimal> value => NumericAggregate(name, value, spec, at),
            Field<decimal?> value => NumericAggregate(name, value, spec, at),
            Field<string> value when name == "CountOver" => value.CountOver(spec),
            Field<string> value when name == "MinOverReference" => value.MinOverReference(spec),
            Field<string> value when name == "MaxOverReference" => value.MaxOverReference(spec),
            _ => throw Unknown(at)
        };
    }

    private static IField NumericAggregate<T>(string name, Field<T> value, WindowSpec? spec, IOperation at) where T : struct, INumber<T> =>
        name switch
        {
            "CountOver" => value.CountOver(spec),
            "MinOver" => value.MinOver(spec),
            "MaxOver" => value.MaxOver(spec),
            "StddevPopOver" => value.StddevPopOver(spec),
            "StddevSampOver" => value.StddevSampOver(spec),
            "VarPopOver" => value.VarPopOver(spec),
            "VarSampOver" => value.VarSampOver(spec),
            _ => throw Unknown(at)
        };

    private static IField NumericAggregate<T>(string name, Field<T?> value, WindowSpec? spec, IOperation at) where T : struct, INumber<T> =>
        name switch
        {
            "CountOver" => value.CountOver(spec),
            "MinOver" => value.MinOver(spec),
            "MaxOver" => value.MaxOver(spec),
            "StddevPopOver" => value.StddevPopOver(spec),
            "StddevSampOver" => value.StddevSampOver(spec),
            "VarPopOver" => value.VarPopOver(spec),
            "VarSampOver" => value.VarSampOver(spec),
            _ => throw Unknown(at)
        };
}
