namespace Korda.Orm;

internal static partial class SqlSemanticBuilder
{
    // Result readers depend on the effective physical representation, including through aliases.
    internal static string? EffectiveConversion(SqlNode expression) => expression switch
    {
        AliasNode node => EffectiveConversion(node.Expression),
        PhysicalLocatorNode locator => locator.Column.ConversionId,
        ColumnNode node => node.ConversionId,
        ParameterNode node => node.ConversionId,
        SqlFragmentNode node => node.ConversionId,
        CastNode node => node.ConversionId,
        TryCastNode node => node.ConversionId,
        CollatedNode node => EffectiveConversion(node.Value),
        NullabilityNode node => node.ConversionId,
        CaseNode node => node.ConversionId,
        ArithmeticNode node => node.ConversionId,
        FunctionNode node => node.ConversionId,
        AggregateCallNode node => node.ConversionId,
        OverNode node => node.ConversionId,
        WindowCallNode node => node.ConversionId,
        ScalarSubqueryNode node => node.ConversionId,
        JsonValueNode node => node.ConversionId,
        JsonTextNode node => node.ConversionId,
        ArrayElementNode node => node.ConversionId,
        UdtConstructorNode node => node.ConversionId,
        UdtMemberNode node => node.ConversionId,
        _ => null
    };
}
