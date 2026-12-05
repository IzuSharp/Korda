using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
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
            bool directBag = member.AliasBinding.OperationId == "nested.multiset" && alias.Binding.OperationId == "nested.multiset";
            if (!directBag && (alias.Binding.OperationId != "metadata.a01.field.as" || !Equals(alias.ConstantValue, member.Alias)))
                throw new InvalidOperationException("The mapped field changed its bound alias.");
            var source = directBag ? alias : alias.Operands.Single();
            SqlNode field;
            SqlTypeDescriptor descriptor;
            if (member.Member.Nested is not null)
            {
                var carrier = ((INamedTypeSymbol)source.Invocation.Type!).TypeArguments.Single();
                bool ownsRowOperand = source.Binding.OperationId is "row.static-mapping" or "metadata.a01.row.field";
                bool row = ownsRowOperand || source.Binding.OperationId == "nested.row";
                bool optional = source.Binding.OperationId == "nested.optional-row";
                descriptor = SqlTypeDescriptor.FromMetadata(new(row ? "nested.row" : optional ? "nested.optional" : "nested.collection"), ClrIdentityBuilder.FromSymbol(carrier, compilation),
                    SqlNullability.NonNull, new());
                if (source.ConstantValue is RetainedTableBag tableBag)
                {
                    field = SqlSemanticBuilder.NestedCollection(tableBag.Query.Node, member.Member.Nested.ElementIdentity, null, ordered: false);
                    if (tableBag.Alias is { } retainedAlias) field = SqlSemanticBuilder.Alias(field, retainedAlias);
                }
                else if (NestedQueryProof.Collection(source.Invocation.TargetMethod))
                {
                    var query = Subquery(source.Operands[0]);
                    try
                    {
                        field = SqlSemanticBuilder.NestedCollection(query.Node, member.Member.Nested.ElementIdentity, source.ConstantValue as NestedBudget,
                            ordered: source.Binding.OperationId == "nested.collect");
                        string? innerAlias = source.Operands.Length == 2 ? Sql.ColumnName(Field(source.Operands[1])) :
                            source.ConstantValue is MultisetAlias declared ? declared.Segment : source.ConstantValue as string;
                        if (innerAlias is not null) field = SqlSemanticBuilder.Alias(field, innerAlias);
                    }
                    catch (KordaOrmException failure) { throw new ScalarValidationException(source.Invocation, failure); }
                }
                else
                {
                    var replacement = source.Binding.OperationId == "model.e07.withAggregateFields" ? source : null;
                    if (replacement is not null) source = replacement.Operands[0];
                    bool declared = DtoProjectionProof.DeclaredNested(source.Invocation.TargetMethod);
                    var cells = declared ? source.Operands.Single().Operands : source.Operands;
                    var fields = ownsRowOperand ? RowFields(source.Operands.Single()) : cells.Select(Field).ToArray();
                    var projected = QueryProjection.Create<DynamicRecord>(fields, ordinalAliases: !declared);
                    var children = QueryProjection.Items(projected);
                    field = optional ? SqlSemanticBuilder.OptionalRow(children, descriptor, null, null, member.Member.Nested.ElementIdentity) :
                        row ? SqlSemanticBuilder.NestedRow(children, member.Member.Nested.ElementIdentity, null) :
                        SqlSemanticBuilder.CollectionAggregate(children, member.Member.Nested.ElementIdentity,
                            null, descriptor, source.Binding.OperationId == "nested.multiset-agg-distinct");
                    if (replacement is not null)
                    {
                        try
                        {
                            var fieldsToInstall = replacement.Operands.Skip(1).Select(Field).ToArray();
                            field = AggregateModel.ReplaceCollectionFields((AggregateCallNode)field, fieldsToInstall).Node;
                        }
                        catch (KordaOrmException error) { throw new ScalarValidationException(replacement.Invocation, error); }
                    }
                }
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
