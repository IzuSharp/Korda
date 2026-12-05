using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    internal bool IncludesStructuralQuery { get; private set; }

    internal (IInvocationOperation Call, TableLike Table, MethodBinding Binding)? Navigation { get; init; }
    internal bool ReadNavigation { get; private set; }

    private bool TryReadRelational(IInvocationOperation call, out object? result)
    {
        result = null;
        if (Navigation is { } navigation && ReferenceEquals(navigation.Call, call))
        {
            recipes.Add(navigation.Binding.ReplayRecipeId!);
            ReadNavigation = true;
            result = navigation.Table;
            return true;
        }
        var method = call.TargetMethod;
        if (ProviderProfileFactory.IsTrusted(call) && call.SemanticModel is { } model)
        {
            result = SessionProfileFacts.ExactFactoryProfile(call, model, default);
            return result is not null;
        }
        if (method.ContainingAssembly.Name == "Korda.Orm.Contracts" &&
            method.OriginalDefinition.GetDocumentationCommentId() == "M:Korda.Orm.Table.Define(Korda.Orm.SqlName)" &&
            call.Arguments is [var name] && Read(name.Value, name.Parameter!.Type) is SqlName identifier)
        {
            result = readingLocatorDeclaration ? new Table(new RelationId(-1L - call.Syntax.SpanStart), identifier, null, []) : Table.Define(identifier);
            return true;
        }
        var binding = matcher.Match(method).Binding;
        if (binding is null) return false;
        var id = binding.ReplayRecipeId;
        if (binding.ResultRuleId is "metadata.scope-field" or "metadata.star-projection")
            return TryReadSchemaField(call, binding, out result);
        if (binding.ResultRuleId == "metadata.star" && call.TargetMethod.Name == nameof(Sql.Asterisk))
        {
            result = ReadArguments() switch
            {
                [] => Sql.Asterisk(),
                [IField[] columns] => Sql.Asterisk(columns),
                [TableLike starOwner, IField[] columns] => starOwner.Asterisk(columns),
                _ => null
            };
            if (result is null) return false;
            recipes.Add(id!);
            return true;
        }
        if (binding.SemanticRecipeId == "Korda.Orm.Sql.Comment" && id == binding.SemanticRecipeId &&
            ReadArguments() is [string comment])
        {
            result = Sql.Comment(comment);
            recipes.Add(id);
            return true;
        }
        if (binding.ResultRuleId == "ddl.foreign-key" && method.ReturnType.Name == nameof(SqlConstraint) &&
            method.Name != nameof(Sql.Constraint))
        {
            var declarations = ImmutableArray.CreateBuilder<MethodBinding>();
            result = NameInspectionLiteral.ReadForeignKey(call, matcher, declarations);
            if (result is null) return false;
            // The emitted replay factory closes only over the physical tables it reads.
            foreach (var local in call.Descendants().OfType<ILocalReferenceOperation>())
            {
                if (local.Local.IsConst) continue;
                if (local.Type?.ToDisplayString() != "Korda.Orm.Table")
                    throw new Unproved(local, "ORMPC004", "This foreign-key operand requires an inline declaration or a retained physical table.");
                Read(local, local.Type);
            }
            recipes.AddRange(declarations.Select(b => b.ReplayRecipeId!));
            return true;
        }
        if (binding.OperationId == "select.from" && method.ContainingType.Name == nameof(QueryOperations) &&
            ReadArguments() is [Query<object> select, TableLike relation])
        {
            result = select.From(relation);
            IncludesStructuralQuery = true;
        }
        else if (binding.OperationId is "declared.template-child" or "identifier.keyword-part" or "identifier.template-part" &&
            id == "Korda.Orm.SqlTemplatePart.From" &&
            call.Arguments is [var child])
            result = Read(child.Value, child.Parameter!.Type) switch
            {
                SqlName partName => SqlTemplatePart.From(partName),
                SqlKeyword keyword => SqlTemplatePart.From(keyword),
                IField field => SqlTemplatePart.From(field),
                Condition condition => SqlTemplatePart.From(condition),
                _ => null
            };
        else if (binding.ResultRuleId == "metadata.named-declaration" && id == "Korda.Orm.Sql.Keyword" &&
            ReadArguments() is [string token])
            result = Sql.Keyword(token);
        else if (binding.OperationId == "declared.fragment" && id == "Korda.Orm.Sql.Fragment" &&
            ReadArguments() is [SqlProfile profile, string text, SqlTemplatePart[] children])
            result = Sql.Fragment(profile, text, children);
        else if (binding.OperationId == "row.constructor" && id == "Korda.Orm.Sql.Row" && id == binding.SemanticRecipeId)
        {
            var args = ReadArguments();
            // VALUES consumes the row's SQL descriptors and fields independently of its CLR wrapper.
            result = args switch
            {
                [IField[] fields] => Sql.Row(fields),
                [System.Collections.ObjectModel.ReadOnlyCollection<IField> fields] => Sql.Row(fields),
                _ when args.All(value => value is IField) => Sql.Row(args.Cast<IField>().ToArray()),
                _ => throw new Unproved(call, "ORMPC004", "A table row requires explicit, ordered SQL fields.")
            };
        }
        else if (binding.ResultRuleId == "relation.captured-series" && id == "Korda.Orm.Sql.GenerateSeries" &&
            binding.SemanticRecipeId == id && ReferenceEquals(call, CapturedCall))
        {
            var fields = new Field<int>[call.Arguments.Length];
            var slots = ImmutableArray.CreateBuilder<StructuralInputSlot>();
            // The method body wraps raw values in parameter order after C# has evaluated every argument.
            foreach (var argument in call.Arguments.OrderBy(a => a.Parameter!.Ordinal))
            {
                int ordinal = argument.Parameter!.Ordinal;
                if (binding.ParameterRoles[ordinal].Role == ArgumentRole.RuntimeValue)
                {
                    fields[ordinal] = ParameterField(SqlTypes.Int32, slots.Count);
                    slots.Add(new(slots.Count, argument, SqlTypes.Int32.Descriptor, StructuralInputType.Int32));
                }
                else if (Read(argument.Value, argument.Parameter.Type) is Field<int> field) fields[ordinal] = field;
                else throw new Unproved(argument, "ORMPC004", "The series bound requires a closed integer field.");
            }
            CapturedSlots = slots.ToImmutable();
            result = fields.Length == 2 ? Sql.GenerateSeries(fields[0], fields[1]) : Sql.GenerateSeries(fields[0], fields[1], fields[2]);
            IncludesStructuralQuery = true;
        }
        else if (binding.ResultRuleId == "relation.closed-source" && id == binding.SemanticRecipeId &&
            id == "Korda.Orm." + method.ContainingType.Name + "." + method.Name)
        {
            var receiver = call.Instance is null ? null : Read(call.Instance, call.Instance.Type!);
            var args = ReadArguments();
            result = method.ContainingType.Name switch
            {
                nameof(SelectRelations) => StructuralTableOperations.SelectRelationsCall(method.Name, args),
                nameof(Table) when receiver is Table physical && method.Name == nameof(Table.As) && args is [string alias] =>
                    physical.As(alias),
                nameof(TableFunction) when receiver is TableFunction function => StructuralTableOperations.Function(function, method.Name, args),
                nameof(TableFunctionOperands) or nameof(TableModifierOperands) => StructuralTableOperations.FunctionOperand(method.Name, args),
                nameof(TableAliases) => StructuralTableOperations.TableAliasesCall(method.Name, args),
                nameof(TableSampling) => StructuralTableOperations.TableSamplingCall(method.Name, args),
                nameof(Sql) when method.Name is nameof(Sql.JsonEach) or nameof(Sql.JsonTree) && args is [IField document, null or Field<string>] =>
                    StructuralFieldDispatch.Visit(document, new JsonRowSource(method.Name, (Field<string>?)args[1]), call),
                nameof(Sql) => StructuralTableOperations.SqlCall(method.Name, args),
                nameof(SampleTable) when receiver is SampleTable sample => StructuralTableOperations.SampleTableCall(sample, method.Name, args),
                _ => throw new Unproved(call, "ORMPC004", "The table source requires a known receiver.")
            };
            IncludesStructuralQuery = true;
            recipes.Add(id);
            return true;
        }
        else if (binding.ResultRuleId == "query.closed-lock" && id == binding.SemanticRecipeId &&
            id == "Korda.Orm." + method.ContainingType.Name + "." + method.Name)
        {
            result = StructuralSelectOperations.ApplyLock(method.Name, ReadArguments());
            IncludesStructuralQuery = true;
        }
        else if (binding.ResultRuleId == "query.closed-filter" && id == binding.SemanticRecipeId &&
            id == "Korda.Orm." + method.ContainingType.Name + "." + method.Name)
        {
            result = StructuralSelectOperations.Apply(method.ContainingType.Name, method.Name, ReadArguments());
            IncludesStructuralQuery = true;
            recipes.Add(id);
            return true;
        }
        else if (binding.OperationId == "query.limit" && id == "Korda.Orm.QueryOperations.LimitLiteral" &&
            ReadArguments() is [Query<object> limited, int count])
            result = limited.LimitLiteral(count);
        else if (binding.ResultRuleId == "projection.page" && id == binding.SemanticRecipeId &&
            id is "Korda.Orm.FetchOperations.Limit" or "Korda.Orm.FetchOperations.Offset" &&
            method.Parameters is [_, { Type: INamedTypeSymbol { Name: nameof(Field<int>), ContainingAssembly.Name: "Korda.Orm.Contracts" } }])
        {
            bool offset = binding.OperationId == "query.offset";
            result = ReadArguments() switch
            {
                [Query<object> query, Field<int> size] => offset ? query.Offset(size) : query.Limit(size),
                [Query<object> query, Field<long> size] => offset ? query.Offset(size) : query.Limit(size),
                _ => null
            };
        }
        else if (binding.OperationId == "select.where" && id == "Korda.Orm.QueryOperations.Where" &&
            method.OriginalDefinition.GetDocumentationCommentId() == "M:Korda.Orm.QueryOperations.Where``1(Korda.Orm.Query{``0},Korda.Orm.Condition)")
        {
            var operands = new object?[2];
            foreach (var argument in call.Arguments)
                operands[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
            if (operands is [Query<object> filteredSelect, Condition predicate])
            {
                result = filteredSelect.Where(predicate);
                IncludesStructuralQuery = true;
            }
        }
        else if (binding.OperationId == "query.order" && id == "Korda.Orm.OrderFields.OrderBy" &&
            method.Parameters is [_, { Type: IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_Int32 } }])
        {
            var source = call.Arguments.Single(a => a.Parameter!.Ordinal == 0);
            var positions = call.Arguments.Single(a => a.Parameter!.Ordinal == 1);
            if (Read(source.Value, source.Parameter!.Type) is Query<object> ordered &&
                Elements(positions.Value) is { } indexes && indexes.All(i => i.ConstantValue is { HasValue: true, Value: int }))
                result = ordered.OrderBy(indexes.Select(i => (int)i.ConstantValue.Value!).ToArray());
        }
        else if (binding.OperationId == "query.order" && id == "Korda.Orm.QueryOperations.OrderBy" &&
            ReadArguments() is [Query<object> sorted, SortField[] order])
            result = QueryOperations.OrderBy(sorted, order);
        else if (binding.OperationId == "order.key" && method.ContainingType.Name == nameof(FieldOperations) &&
            id == "Korda.Orm.FieldOperations." + method.Name && method.Name is nameof(FieldOperations.Asc) or nameof(FieldOperations.Desc) &&
            ReadArguments() is [IField operand, NullOrder nulls])
            result = FieldOperations.Order(operand, method.Name == nameof(FieldOperations.Desc) ? SortDirection.Descending : SortDirection.Ascending, nulls);
        else if (binding.ResultRuleId == "relation.closed-join" && id == binding.SemanticRecipeId &&
            id == "Korda.Orm." + method.ContainingType.Name + "." + method.Name)
        {
            if (method.ContainingType.Name == nameof(JoinModel))
            {
                result = StructuralJoinOperations.Model(method.Name, ReadArguments());
                IncludesStructuralQuery = true;
                recipes.Add(id);
                return true;
            }
            if (call.Instance is { } receiver)
            {
                var stage = Read(receiver, receiver.Type!);
                var arguments = ReadArguments();
                result = stage switch
                {
                    JoinOnStep<Query<object>> q => StructuralJoinOperations.Complete(q, method.Name, arguments),
                    JoinOnStep<JoinedTable> t => StructuralJoinOperations.Complete(t, method.Name, arguments),
                    DivideByOnStep or DivideByCondition => StructuralJoinOperations.Division(stage, method.Name, arguments),
                    JoinedTable group when method.Name == nameof(JoinedTable.As) && arguments is [string alias, Projection<object> projection] =>
                        group.As(alias, projection),
                    _ => null
                };
            }
            else if (method.ContainingType.Name == nameof(JoinKindMetadata))
                result = StructuralJoinOperations.Kind(method.Name, ReadArguments());
            else if (method.ContainingType.Name is nameof(QueryOperations) or nameof(ExtendedRelationalOperations))
                result = StructuralJoinOperations.ApplyQuery(method.ContainingType.Name, method.Name, ReadArguments());
            else result = StructuralJoinOperations.Apply(method.Name, ReadArguments());
            if (result is null) throw new Unproved(call, "ORMPC004", "The join requires compatible structural operands.");
            IncludesStructuralQuery = true;
        }
        if (result is null) return false;
        recipes.Add(id!);
        return true;

        object?[] ReadArguments()
        {
            var values = new object?[method.Parameters.Length];
            foreach (var argument in call.Arguments)
                values[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
            return values;
        }
    }
}
