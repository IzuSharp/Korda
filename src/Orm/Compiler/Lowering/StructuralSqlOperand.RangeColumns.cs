using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private static IField? ReadRangeColumn(Table table, string name, IOperation type)
    {
        bool nullable = false;
        if (type is IInvocationOperation lift && lift.TargetMethod.ContainingAssembly.Identity.GetDisplayName() == typeof(SqlTypes).Assembly.FullName &&
            lift.TargetMethod.OriginalDefinition.GetDocumentationCommentId() == "M:Korda.Orm.SqlTypes.Nullable``1(Korda.Orm.SqlType{``0})")
        {
            type = lift.Arguments.Single().Value;
            nullable = true;
        }
        if (type is not IPropertyReferenceOperation { Instance: { } owner } property || type.SemanticModel is not { } model ||
            property.Property.ContainingAssembly.Identity.GetDisplayName() != typeof(PostgresTypeDeclaration<>).Assembly.FullName ||
            property.Property.OriginalDefinition.GetDocumentationCommentId() != "P:Korda.Orm.PostgresTypeDeclaration`1.Type")
            return null;
        return PostgresDeclarationRecipe.FromReceiver(owner, model.Compilation)?.Member switch
        {
            nameof(AdvancedTypeCatalog.Int4Range) => Column(AdvancedTypeCatalog.Int4Range.Type),
            nameof(AdvancedTypeCatalog.Int8Range) => Column(AdvancedTypeCatalog.Int8Range.Type),
            _ => null
        };

        IField Column<T>(SqlType<T> range) where T : struct =>
            nullable ? table.Column(name, SqlTypes.Nullable(range)) : table.Column(name, range);
    }
}
