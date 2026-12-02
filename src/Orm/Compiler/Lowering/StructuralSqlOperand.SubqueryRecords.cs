using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    internal IInvocationOperation? CapturedRecordLower { get; init; }

    private object ReadRecordSubquery(IInvocationOperation call, MethodBinding binding)
    {
        var method = call.TargetMethod;
        var carrier = method.IsExtensionMethod ? method.TypeArguments[0] : method.ContainingType.TypeArguments[0];
        if (call.Instance is { } receiver && Read(receiver, receiver.Type!) is ISubqueryRange range && call.Arguments is [var upper])
        {
            if (!KnownRecordElement(upper.Value, range.Descriptor)) throw ComparisonFailure(upper);
            int ordinal = CapturedRecordLower is null ? 0 : CapturedSlots.Length;
            var slot = new StructuralInputSlot(ordinal, upper, range.Descriptor, StructuralInputType.StagedUpper) { ConvertedCarrier = carrier };
            CapturedSlots = CapturedRecordLower is null ? [slot] : CapturedSlots.Add(slot);
            return range.Finish(range.Parameter(ordinal), call);
        }

        var subject = call.Arguments.Single(a => a.Parameter!.Ordinal == 0);
        if (Read(subject.Value, subject.Parameter!.Type) is not Query<object> query || query.Projection.Fields is not [var column])
            throw ComparisonFailure(subject);
        var arguments = new object?[method.Parameters.Length];
        var slots = ImmutableArray.CreateBuilder<StructuralInputSlot>();
        arguments[0] = query;
        foreach (var arg in call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Skip(1))
        {
            int index = arg.Parameter!.Ordinal;
            var role = binding.ParameterRoles[index].Role;
            if (role == ArgumentRole.RuntimeValueList)
            {
                if (Elements(arg.Value) is not { } elements) throw ComparisonFailure(arg);
                arguments[index] = elements.Select((element, i) => RecordField(element, arg, i)).ToArray();
            }
            else if (role == ArgumentRole.RuntimeValue)
                arguments[index] = RecordField(arg.Value, arg, null);
            else
                arguments[index] = Read(arg.Value, arg.Parameter.Type);
        }
        CapturedSlots = slots.ToImmutable();
        if (arguments is [_, IField[] fields])
            return StructuralFieldDispatch.Visit(column, new RecordMembershipQuery(query, fields, method.Name == nameof(ExtendedRelationalOperations.NotIn)), call)!;
        return StructuralFieldDispatch.Visit(column, new CompareSubquery(query, method.Name, arguments, call), call)!;

        IField RecordField(IOperation record, IArgumentOperation argument, int? elementIndex)
        {
            if (!KnownRecordElement(record, column.TypeDescriptor)) throw ComparisonFailure(record);
            int ordinal = slots.Count;
            slots.Add(new(ordinal, argument, column.TypeDescriptor, StructuralInputType.QueryColumn, elementIndex) { ConvertedCarrier = carrier });
            return (IField)StructuralFieldDispatch.Visit(column, new ComparisonParameter(ordinal), call)!;
        }
    }

    private sealed record RecordMembershipQuery(Query<object> Query, IField[] Fields, bool Negate) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => ExtendedRelationalOperations.MembershipFields(TypedQuery<T>(Query), Fields.Cast<Field<T>>(), Negate);
    }
}
