using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Lowering;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static object ConstraintModel(IOperation operand, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        var call = operand as IInvocationOperation;
        var property = operand as IPropertyReferenceOperation;
        var method = call?.TargetMethod ?? property?.Property.GetMethod ?? throw new UnprovenOperand();
        var args = call?.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray() ?? [];
        var instance = call?.Instance ?? property?.Instance;
        object? result;
        if (method.ContainingType.Name == nameof(SqlKeyColumn))
        {
            result = method.Name switch
            {
                nameof(SqlKeyColumn.From) when method.Parameters[0].Type.Name == nameof(SqlName) =>
                    SqlKeyColumn.From(Name(args[0], matcher, bindings) ?? throw new UnprovenOperand()),
                nameof(SqlKeyColumn.From) => SqlKeyColumn.From(ClosedField(args[0], matcher, bindings)),
                "get_Name" => Known<SqlKeyColumn>(instance!).Name,
                "get_Field" => Known<SqlKeyColumn>(instance!).Field,
                _ => throw new UnprovenOperand()
            };
        }
        else if (method.Name == nameof(Sql.Check))
        {
            var condition = ClosedCondition(args[0], matcher, bindings);
            result = instance is null ? Sql.Check(condition) : Known<SqlConstraintName>(instance).Check(condition);
        }
        else if (method.Name is nameof(Sql.PrimaryKey) or nameof(Sql.Unique))
        {
            var owner = Known<SqlConstraintName>(instance ?? args[0]);
            bool primary = method.Name == nameof(Sql.PrimaryKey);
            var columns = args[^1];
            if (method.Parameters[^1].Type is IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_String })
            {
                var names = Elements(columns, "string").Select(Text).ToArray();
                result = primary ? owner.PrimaryKey(names) : owner.Unique(names);
            }
            else if (method.Parameters[^1].Type is IArrayTypeSymbol { ElementType.Name: nameof(SqlName) })
            {
                var names = Elements(columns, "Korda.Orm.SqlName").Select(v => Name(v, matcher, bindings) ?? throw new UnprovenOperand()).ToArray();
                result = primary ? owner.PrimaryKey(names) : owner.Unique(names);
            }
            else
            {
                var fields = Elements(columns, "Korda.Orm.IField").Select(v => ClosedField(v, matcher, bindings)).ToArray();
                result = primary ? owner.PrimaryKey(fields) : owner.Unique(fields);
            }
        }
        else
        {
            var c = Known<SqlConstraint>(args[0]);
            if (!binding.ReceiverOperations.IsEmpty)
            {
                var kind = ConstraintModelReceiver.Kind(c);
                var route = binding.ReceiverOperations.SingleOrDefault(r => r.ReceiverKind == kind)
                    ?? throw new UnprovenOperand();
                binding = binding with { OperationId = route.OperationId, AvailabilityId = route.AvailabilityId };
            }
            result = method.Name switch
            {
                nameof(DdlOperations.Enforced) => c.Enforced(Flag(args[1])),
                nameof(DdlOperations.NotEnforced) => c.NotEnforced(),
                nameof(DdlOperations.Deferrable) => c.Deferrable(Flag(args[1])),
                nameof(DdlModel.GetName) => c.GetName(),
                nameof(DdlModel.WithName) => c.WithName(Null(args[1]) ? null : Name(args[1], matcher, bindings) ?? throw new UnprovenOperand()),
                nameof(DdlModel.GetEnforced) => c.GetEnforced(),
                nameof(DdlModel.WithEnforced) => c.WithEnforced(Flag(args[1])),
                nameof(DdlModel.GetCondition) => c.GetCondition(),
                nameof(DdlModel.WithCondition) => c.WithCondition(ClosedCondition(args[1], matcher, bindings)),
                nameof(DdlModel.GetFields) => c.GetFields(),
                nameof(DdlModel.WithFields) => c.WithFields(Columns(args[1])),
                nameof(DdlModel.GetReferencesFields) => c.GetReferencesFields(),
                nameof(DdlModel.WithReferencesFields) => c.WithReferencesFields(Columns(args[1])),
                nameof(DdlModel.GetReferencesTable) => c.GetReferencesTable(),
                nameof(DdlModel.WithReferencesTable) => c.WithReferencesTable(Null(args[1]) ? null : Known<Table>(args[1])),
                nameof(DdlModel.GetUpdateRule) => c.GetUpdateRule(),
                nameof(DdlModel.WithUpdateRule) => c.WithUpdateRule(Rule(args[1])),
                nameof(DdlModel.GetDeleteRule) => c.GetDeleteRule(),
                nameof(DdlModel.WithDeleteRule) => c.WithDeleteRule(Rule(args[1])),
                _ => throw new UnprovenOperand()
            };
        }
        bindings.Add(binding);
        return result ?? MissingMetadataMember.Value;

        T Known<T>(IOperation v) where T : class => Declaration(v, matcher, bindings) as T ?? throw new UnprovenOperand();
        SqlKeyColumn[] Columns(IOperation v) => [.. Elements(v, "Korda.Orm.SqlKeyColumn").Select(Known<SqlKeyColumn>)];
        static bool Null(IOperation v) => v.ConstantValue is { HasValue: true, Value: null };
        static bool Flag(IOperation v) => v.ConstantValue is { HasValue: true, Value: bool b } ? b : throw new UnprovenOperand();
        static ReferentialAction? Rule(IOperation v)
        {
            if (v is IConversionOperation { OperatorMethod: null } converted) v = converted.Operand;
            return Null(v) ? null : v.ConstantValue is { HasValue: true, Value: int action }
                ? (ReferentialAction)action : throw new UnprovenOperand();
        }
    }
}
