using Korda.Orm.Compiler.Analysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadDeclaredFragment(IOperation source, out object? value)
    {
        value = null;
        if (source is IPropertyReferenceOperation { Property.GetMethod: { } getter, Instance: IInvocationOperation command } &&
            matcher.Match(getter).Binding is { OperationId: "declared.command-effect", ReplayRecipeId: "Korda.Orm.DeclaredSqlCommand.get_DeclaredResult" } effect)
        {
            var validated = ReadFragmentCommand(command);
            value = validated.DeclaredResult;
            recipes.Add(effect.ReplayRecipeId);
            IncludesStructuralQuery = true;
            return true;
        }
        if (source is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { ResultRuleId: "declared.closed-fragment", ReplayRecipeId: { } recipe } binding)
            return false;
        var receiver = call.Instance is { } instance ? Read(instance, instance.Type!) : null;
        var args = Arguments(call);
        value = (recipe, receiver, args) switch
        {
            ("Korda.Orm.SqlTemplatePart.List", null, [SqlTemplatePart[] parts]) => SqlTemplatePart.List(parts),
            ("Korda.Orm.SqlTemplatePart.List", null, [IEnumerable<SqlTemplatePart> parts]) => SqlTemplatePart.List(parts),
            ("Korda.Orm.Sql.ResultQuery", null, [SqlProfile profile, string text, Projection<object> shape, SqlTemplatePart[] parts]) => Sql.ResultQuery(profile, text, shape, parts),
            ("Korda.Orm.Sql.ResultQuery", null, [SqlFragment text, Projection<object> shape]) => Sql.ResultQuery(text, shape),
            ("Korda.Orm.SqlFragment.AsQuery", SqlFragment text, [Projection<object> shape]) => text.AsQuery(shape),
            ("Korda.Orm.SqlFragment.AsTable", SqlFragment text, [string alias, ResultShape shape]) => text.AsTable(alias, shape),
            ("Korda.Orm.SqlFragment.AsField", SqlFragment text, [SqlTypeDescriptor type]) => Typed(text, type),
            ("Korda.Orm.SqlFragment.AsField", SqlFragment text, []) when call.TargetMethod.Arity == 0 => text.AsField(),
            ("Korda.Orm.SqlFragment.AsField", SqlFragment text, []) when call.TargetMethod.TypeArguments is [var target] &&
                ScalarTerminal.ResultType(target, call.SemanticModel!.Compilation) is { } scalar =>
                    StructuralDocumentConstructor.WithType(scalar.Descriptor, new FragmentField(text, true), call),
            _ => throw UnknownFragment(call)
        };
        recipes.Add(recipe);
        IncludesStructuralQuery = true;
        return true;

        object Typed(SqlFragment fragment, SqlTypeDescriptor type)
        {
            RecordReceiverOperation(binding, call, fragment.WitnessType == type ? "TypedHole" : "Expression");
            return StructuralDocumentConstructor.WithType(type, new FragmentField(fragment, false), call);
        }

        object?[] Arguments(IInvocationOperation operation)
        {
            var result = new object?[operation.TargetMethod.Parameters.Length];
            foreach (var argument in operation.Arguments)
                result[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
            return result;
        }

        DeclaredSqlCommand ReadFragmentCommand(IInvocationOperation operation)
        {
            if (matcher.Match(operation.TargetMethod).Binding is not { ReplayRecipeId: { } method }) throw UnknownFragment(operation);
            var self = operation.Instance is { } owner ? Read(owner, owner.Type!) : null;
            var result = (method, self, Arguments(operation)) switch
            {
                ("Korda.Orm.SqlFragment.AsCommand", SqlFragment text, [bool all]) => text.AsCommand(all),
                ("Korda.Orm.Sql.Command", null, [SqlProfile profile, string text, SqlTemplatePart[] parts]) => Sql.Command(profile, text, parts),
                ("Korda.Orm.Sql.Command", null, [SqlProfile profile, string text, IField first, IField[] rest]) => Sql.Command(profile, text, first, rest),
                _ => throw UnknownFragment(operation)
            };
            recipes.Add(method);
            return result;
        }
    }

    private sealed record FragmentField(SqlFragment Source, bool Infer) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Infer ? Source.AsField<T>() : Source.AsField(type);
    }

    private static Unproved UnknownFragment(IOperation operation) =>
        new(operation, "ORMPC004", "The declared SQL role needs a closed profile, literal text and typed ordered children.");
}
