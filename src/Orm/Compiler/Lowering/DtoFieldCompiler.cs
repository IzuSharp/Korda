using System.Collections.Immutable;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class ScalarFieldCompiler
{
    internal IStatementPart MappedDto(ScalarExpressionPlan expression, DtoProjection dto, Microsoft.CodeAnalysis.Compilation compilation)
    {
        var output = expression.Operands.Single().Operands;
        if (output.Length != dto.OutputFields.Length) throw new InvalidOperationException("The DTO projection changed its physical degree.");
        var items = ImmutableArray.CreateBuilder<ProjectionItem>(output.Length);
        var columns = ImmutableArray.CreateBuilder<ResultColumn>(output.Length);
        for (int index = 0; index < output.Length; index++)
        {
            var alias = output[index];
            var member = dto.OutputFields[index];
            if (alias.Binding.OperationId != "metadata.a01.field.as" || !Equals(alias.ConstantValue, member.Alias))
                throw new InvalidOperationException("The mapped field changed its bound alias.");
            var source = alias.Operands.Single();
            SqlNode field;
            SqlTypeDescriptor descriptor;
            if (member.Member.Nested is not null)
            {
                var collection = (INamedTypeSymbol)((INamedTypeSymbol)source.Invocation.Type!).TypeArguments.Single();
                descriptor = SqlTypeDescriptor.FromMetadata(new("nested.collection"), ClrIdentityBuilder.FromSymbol(collection, compilation),
                    SqlNullability.NonNull, new());
                var projection = QueryProjection.Create<DynamicRecord>([.. source.Operands.Select(Field)], ordinalAliases: true);
                field = SqlSemanticBuilder.CollectionAggregate(QueryProjection.Items(projection), member.Member.Nested.ElementIdentity,
                    null, descriptor, source.Binding.OperationId == "nested.multiset-agg-distinct");
            }
            else
            {
                var scalar = Field(source);
                field = QueryProjection.Payload(scalar).Node;
                descriptor = scalar.TypeDescriptor;
            }
            var named = SqlSemanticBuilder.Alias(field, member.Alias);
            var column = SqlSemanticBuilder.ProjectColumn(named, descriptor, index, ordinalAliases: false);
            items.Add(new(SqlSemanticBuilder.Unalias(named), column.Alias, descriptor));
            columns.Add(column);
        }
        return new CompiledStatement(SqlSemanticBuilder.SelectProjection(items.MoveToImmutable()), ResultShape.Flat(columns.MoveToImmutable()));
    }
}
