using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    internal SemanticModel? RecordSourceModel { get; init; }

    private bool TryReadRecordMembership(IOperation source, out object? result)
    {
        result = null;
        if (source is not IInvocationOperation call || !ReferenceEquals(call, CapturedCall) ||
            matcher.Match(call.TargetMethod).Binding is not { ResultRuleId: "comparison.fixed-records", ReplayRecipeId: "Korda.Orm.Compilation.CompiledSqlReplay.MembershipRecords" } binding) return false;
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
        if (args is not [var subject, var records] || Read(subject.Value, subject.Parameter!.Type) is not IField field ||
            call.TargetMethod.TypeArguments is not [var carrier] || Elements(records.Value) is not { } elements ||
            elements.Any(record => !KnownRecordElement(record, field.TypeDescriptor)))
            throw new Unproved(call, "ORMPC004", "Materialized membership needs an ordered finite sequence of proved single-column records.");
        var operand = SqlFieldOperand.From(field);
        var nodes = ImmutableArray.CreateBuilder<SqlNode>();
        var slots = ImmutableArray.CreateBuilder<StructuralInputSlot>();
        nodes.Add(operand.Node);
        foreach (var record in elements)
        {
            nodes.Add(SqlSemanticBuilder.Parameter(new SlotId(slots.Count + 1L), field.TypeDescriptor));
            slots.Add(new(slots.Count, records, field.TypeDescriptor, StructuralInputType.ListElement, slots.Count) { ConvertedCarrier = carrier });
        }
        result = FieldOperations.MembershipResult(nodes.ToImmutable(), operand.Captured, call.TargetMethod.Name == nameof(FieldOperations.NotIn));
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        CapturedSlots = slots.ToImmutable();
        return true;
    }

    private bool KnownRecordElement(IOperation reference, SqlTypeDescriptor expected)
    {
        if (RecordSourceModel is not { } model || Unwrap(reference) is not ILocalReferenceOperation retained ||
            Initializer(retained, model) is not IInvocationOperation read ||
            matcher.Match(read.TargetMethod).Binding?.OperationId is not ("execution.first" or "execution.single") ||
            read.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value is not IInvocationOperation query)
            return false;
        while (matcher.Match(query.TargetMethod).Binding?.OperationId is "select.from" or "select.where" or "query.order")
        {
            if (query.Arguments.First(a => a.Parameter!.Ordinal == 0).Value is not IInvocationOperation earlier) return false;
            query = earlier;
        }
        if (query.TargetMethod.OriginalDefinition.GetDocumentationCommentId() != "M:Korda.Orm.Sql.SelectDynamic(Korda.Orm.IField[])" ||
            matcher.Match(query.TargetMethod).Binding is null || query.Arguments is not [var args] || Elements(args.Value) is not [var projection])
            return false;
        var selected = Unwrap(projection);
        if (selected is ILocalReferenceOperation column) selected = Initializer(column, model) ?? selected;
        if (selected is IInvocationOperation physical && physical.TargetMethod.OriginalDefinition.GetDocumentationCommentId() ==
            "M:Korda.Orm.Table.Column``1(System.String,Korda.Orm.SqlType{``0})" && physical.TargetMethod.ContainingAssembly.Name == "Korda.Orm.Contracts" &&
            physical.Arguments.Single(a => a.Parameter!.Ordinal == 1) is { } type &&
            Read(type.Value, type.Parameter!.Type) is SqlTypeDescriptor declared) return declared == expected;
        // A structural field with a closed descriptor is independent of the physical row values.
        var proof = new StructuralSqlOperand(matcher, ImmutableArray.CreateBuilder<string>());
        return proof.Read(selected, selected.Type!) is IField field && field.TypeDescriptor == expected;
    }

    private static IOperation? Initializer(ILocalReferenceOperation read, SemanticModel model)
    {
        if (read.Local.RefKind != RefKind.None || read.Local.DeclaringSyntaxReferences.SingleOrDefault()?.GetSyntax() is not VariableDeclaratorSyntax variable ||
            variable.Initializer?.Value is not { } value || variable.FirstAncestorOrSelf<BlockSyntax>() is not { } block ||
            !block.Span.Contains(read.Syntax.Span) || ExplicitBindingProof.HasWrite(block, read.Local, model, default)) return null;
        return model.GetOperation(value);
    }

    private static IOperation Unwrap(IOperation input)
    {
        while (input is IConversionOperation { OperatorMethod: null, Operand: var value }) input = value;
        return input;
    }

    private static ImmutableArray<IOperation>? Elements(IOperation source) => Unwrap(source) switch
    {
        IArrayCreationOperation { Type: IArrayTypeSymbol { Rank: 1 }, Initializer: { } init } => init.ElementValues,
        IArrayCreationOperation { Type: IArrayTypeSymbol { Rank: 1 }, DimensionSizes: [{ ConstantValue.Value: 0 }] } => [],
        ICollectionExpressionOperation { ConstructMethod: null } list when list.Elements.All(item => item is not ISpreadOperation) => list.Elements,
        _ => null
    };
}
