using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal static class SchemaUpdateCompiler
{
    internal static SchemaCommand? Prove(IInvocationOperation all, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<CompiledSchemaModel> schemas, out string reason)
    {
        reason = "ORMPC003";
        if (all.Arguments is not [{ Value: IInvocationOperation set }] || set.Arguments.Length != 3 ||
            set.TargetMethod.TypeArguments is not [{ SpecialType: SpecialType.System_Int32 or SpecialType.System_Int64 }] ||
            set.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value is not IInvocationOperation target ||
            target.Arguments is not [{ Value: IPropertyReferenceOperation table }] ||
            set.Arguments.Single(a => a.Parameter!.Ordinal == 1).Value is not IPropertyReferenceOperation field ||
            SchemaTableCompiler.Resolve(table, schemas) is not { } relation ||
            SchemaTableCompiler.ResolveColumn(relation, table, field) is not { Column.Nullable: false } column)
            return null;
        var (start, startError) = matcher.Match(target.TargetMethod);
        var (assign, assignError) = matcher.Match(set.TargetMethod);
        if ((startError ?? assignError) is { } error) { reason = error; return null; }
        if (start!.OperationId != "update.target" || assign!.OperationId != "update.set" ||
            assign.ParameterRoles[2].Role != ArgumentRole.RuntimeValue) return null;
        if (binding.ReplayRecipeId != "Korda.Orm.DmlOperations.AllRows" || assign.ReplayRecipeId != "Korda.Orm.DmlOperations.Set" ||
            assign.EvaluationRecipeId != "capture.after-inputs" || start.ReplayRecipeId != "Korda.Orm.Sql.Update")
        { reason = "ORMPC012"; return null; }
        return new(all, target, table, relation.Table, null, null, [start.ReplayRecipeId, assign.ReplayRecipeId, binding.ReplayRecipeId])
            { Assignment = new(set, assign, field, column) };
    }

    internal static UpdateNode Apply(TableNode table, SchemaAssignment assignment)
    {
        var column = table.DeclaredColumns.Single(c => c.Name.Segments is [var name] && name == assignment.Column.Column.Name);
        var value = SqlSemanticBuilder.Parameter(new SlotId(1), column.Type);
        var update = SqlSemanticBuilder.Update(table, [], [], null, true, null, []);
        return SqlSemanticBuilder.AppendAssignment(update, SqlSemanticBuilder.AssignColumn(column, value, column.Type));
    }
}
