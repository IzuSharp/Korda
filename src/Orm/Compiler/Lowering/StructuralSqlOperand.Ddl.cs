using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using D = Korda.Orm.Ddl;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadDdlDeclaration(IOperation input, out object? value)
    {
        value = null;
        if (input is IPropertyReferenceOperation { Instance: { } commentSource, Property.GetMethod: { } readText } &&
            matcher.Match(readText).Binding is { OperationId: "model.d08.comment.text", ReplayRecipeId: "Korda.Orm.SqlComment.get_Text" } textBinding &&
            Read(commentSource, commentSource.Type!) is SqlComment comment)
        {
            recipes.Add(textBinding.ReplayRecipeId!);
            value = comment.Text;
            return true;
        }
        if (input is IPropertyReferenceOperation { Instance: { } owner, Property.GetMethod: { } getter } property &&
            matcher.Match(getter).Binding is { ResultRuleId: "ddl.declaration-member" } member &&
            member.ReplayRecipeId == member.SemanticRecipeId)
        {
            var receiver = Read(owner, owner.Type!);
            value = (member.ReplayRecipeId, receiver) switch
            {
                ("Korda.Orm.SqlColumnDefinition.get_DataType", SqlColumnDefinition column) => column.DataType,
                ("Korda.Orm.SqlColumnDefinition.get_Name", SqlColumnDefinition column) => column.Name,
                ("Korda.Orm.SqlColumnDefinition.get_SourceField", SqlColumnDefinition column) => column.SourceField,
                ("Korda.Orm.SqlCommentColumn.get_Field", SqlCommentColumn column) => column.Field,
                ("Korda.Orm.SqlCommentColumn.get_Name", SqlCommentColumn column) => column.Name,
                ("Korda.Orm.SqlConstraintReference.get_Definition", SqlConstraintReference constraint) => constraint.Definition,
                ("Korda.Orm.SqlConstraintReference.get_Name", SqlConstraintReference constraint) => constraint.Name,
                ("Korda.Orm.SqlDomainDeclaration.get_BaseType", SqlDomainDeclaration domain) => domain.BaseType,
                ("Korda.Orm.SqlDomainDeclaration.get_Checks", SqlDomainDeclaration domain) => domain.Checks,
                ("Korda.Orm.SqlDomainDeclaration.get_Name", SqlDomainDeclaration domain) => domain.Name,
                ("Korda.Orm.SqlIndex.get_Name", SqlIndex index) => index.Name,
                ("Korda.Orm.SqlIndexKey.get_Name", SqlIndexKey key) => key.Name,
                ("Korda.Orm.SqlIndexKey.get_Sort", SqlIndexKey key) => key.Sort,
                ("Korda.Orm.SqlInlineIndex.get_Index", SqlInlineIndex inline) => inline.Index,
                ("Korda.Orm.SqlPrincipal.get_IsRole", SqlPrincipal principal) => principal.IsRole,
                ("Korda.Orm.SqlPrincipal.get_Name", SqlPrincipal principal) => principal.Name,
                ("Korda.Orm.SqlTableOutput.get_Name", SqlTableOutput output) => output.Name,
                ("Korda.Orm.SqlViewField.get_Field", SqlViewField field) => field.Field,
                ("Korda.Orm.SqlViewField.get_Name", SqlViewField field) => field.Name,
                _ => throw new Unproved(property, "ORMPC004", "A DDL declaration property requires its original typed receiver.")
            };
            recipes.Add(member.ReplayRecipeId!);
            return true;
        }
        if (input is IInvocationOperation call)
        {
            if (matcher.Match(call.TargetMethod).Binding is { ResultRuleId: "ddl.index-key",
                    SemanticRecipeId: "Korda.Orm.SqlIndexKey.From", ReplayRecipeId: "Korda.Orm.SqlIndexKey.From" } key &&
                call.Arguments is [var argument])
            {
                value = Read(argument.Value, argument.Parameter!.Type) switch
                {
                    SqlName name => SqlIndexKey.From(name),
                    SortField sort => SqlIndexKey.From(sort),
                    IField field => SqlIndexKey.From(field),
                    _ => throw new Unproved(call, "ORMPC004", "An index key requires a declared name or field.")
                };
                recipes.Add(key.ReplayRecipeId);
                return true;
            }
            if (call.TargetMethod.ReturnType.ToDisplayString() ==
                "Korda.Orm.DdlBuilder<Korda.Orm.Ddl.Create, Korda.Orm.Ddl.Index>" &&
                matcher.Match(call.TargetMethod).Binding is { ResultRuleId: "ddl.builder" })
            {
                var builder = StaticDdlCompiler.Builder(call, matcher, recipes, this, out var problem);
                if (builder?.Receiver is not DdlBuilder<D.Create, D.Index> declaration)
                    throw new Unproved(call, problem?.Code ?? "ORMPC004", "An inline index requires a declared index builder.");
                value = declaration;
                return true;
            }
        }
        if (input is not IObjectCreationOperation { Constructor: { } ctor } creation ||
            ctor.ContainingAssembly.Identity.GetDisplayName() != typeof(SqlViewField).Assembly.FullName)
            return false;
        string? id = ctor.GetDocumentationCommentId();
        if (id is not ("M:Korda.Orm.SqlViewField.#ctor(Korda.Orm.SqlName)" or
            "M:Korda.Orm.SqlViewField.#ctor(Korda.Orm.IField)" or "M:Korda.Orm.SqlTableOutput.#ctor(Korda.Orm.SqlName)" or
            "M:Korda.Orm.SqlConstraintReference.#ctor(Korda.Orm.SqlName)" or "M:Korda.Orm.SqlConstraintReference.#ctor(Korda.Orm.SqlConstraint)" or
            "M:Korda.Orm.SqlInlineIndex.#ctor(Korda.Orm.DdlBuilder{Korda.Orm.Ddl.Create,Korda.Orm.Ddl.Index})" or
            "M:Korda.Orm.RoutineParameterMetadata.#ctor(Korda.Orm.SqlName,Korda.Orm.SqlTypeDescriptor,Korda.Orm.RoutineParameterMode,System.Boolean,System.Boolean)" or
            "M:Korda.Orm.SqlDomainDeclaration.#ctor(Korda.Orm.SqlName,Korda.Orm.SqlTypeDescriptor,Korda.Orm.SqlConstraint[])"))
            return false;
        var arguments = new object?[ctor.Parameters.Length];
        foreach (var argument in creation.Arguments)
            arguments[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
        value = (ctor.ContainingType.Name, arguments) switch
        {
            (nameof(SqlViewField), [SqlName name]) => new SqlViewField(name),
            (nameof(SqlViewField), [IField field]) => new SqlViewField(field),
            (nameof(SqlTableOutput), [SqlName name]) => new SqlTableOutput(name),
            (nameof(SqlConstraintReference), [SqlName name]) => new SqlConstraintReference(name),
            (nameof(SqlConstraintReference), [SqlConstraint constraint]) => new SqlConstraintReference(constraint),
            (nameof(SqlInlineIndex), [DdlBuilder<D.Create, D.Index> index]) => new SqlInlineIndex(index),
            (nameof(RoutineParameterMetadata), [null or SqlName, SqlTypeDescriptor descriptor, RoutineParameterMode mode, bool optional, bool unnamed]) =>
                new RoutineParameterMetadata((SqlName?)arguments[0], descriptor, mode, optional, unnamed),
            (nameof(SqlDomainDeclaration), [SqlName name, SqlTypeDescriptor or null, SqlConstraint[] checks]) =>
                new SqlDomainDeclaration(name, (SqlTypeDescriptor?)arguments[1], checks),
            _ => throw new Unproved(creation, "ORMPC004", "A DDL declaration requires closed constructor arguments.")
        };
        return true;
    }
}
