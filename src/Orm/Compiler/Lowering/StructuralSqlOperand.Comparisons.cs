using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadComparison(IOperation input, out object? result)
    {
        if (TryCaptureComparison(input, out result) || TryReadPredicateProperty(input, out result)) return true;
        if (input is IConversionOperation { OperatorMethod: null, Type.SpecialType: SpecialType.System_Int32,
                Operand.Type: { } enumType, Operand: var operand } && enumType.TypeKind == TypeKind.Enum &&
            (enumType.ToDisplayString() == typeof(Quantifier).FullName && enumType.ContainingAssembly.Identity.GetDisplayName() == typeof(Quantifier).Assembly.FullName ||
             enumType.ToDisplayString() == typeof(SqlComparator).FullName && enumType.ContainingAssembly.Identity.GetDisplayName() == typeof(SqlComparator).Assembly.FullName))
        {
            result = Convert.ToInt32(Read(operand, enumType), System.Globalization.CultureInfo.InvariantCulture);
            return true;
        }
        if (input is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { } binding) return false;
        var method = call.TargetMethod;
        string owner = method.ContainingType.Name;
        if (binding.ResultRuleId == "subquery.record-comparison" && (ReferenceEquals(call, CapturedCall) || ReferenceEquals(call, CapturedRecordLower)) &&
            binding.SemanticRecipeId == $"Korda.Orm.{owner}.{method.Name}")
        {
            result = ReadRecordSubquery(call, binding);
            IncludesStructuralQuery = true;
            recipes.Add(binding.ReplayRecipeId!);
            return true;
        }
        if (binding.ReplayRecipeId != binding.SemanticRecipeId ||
            binding.ReplayRecipeId != $"Korda.Orm.{owner}.{method.Name}") return false;

        if (owner == nameof(ConditionOperations) && binding.ResultRuleId == "condition.three-valued" &&
            method.Parameters.All(p => p.Type.ToDisplayString() == typeof(Condition).FullName) &&
            binding.OperationId is "atom.a04.and" or "atom.a04.or" or "atom.a04.xor" or "atom.a04.not")
        {
            var terms = new Condition[call.Arguments.Length];
            foreach (var argument in call.Arguments)
                terms[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type) as Condition ?? throw ComparisonFailure(call);
            result = binding.OperationId switch
            {
                "atom.a04.and" => terms[0].And(terms[1]),
                "atom.a04.or" => terms[0].Or(terms[1]),
                "atom.a04.xor" => terms[0].Xor(terms[1]),
                _ => terms[0].Not()
            };
            recipes.Add(binding.ReplayRecipeId);
            return true;
        }

        if (binding.OperationId == "row.quantified" && owner == nameof(ExtendedRowOperations))
        {
            result = ReadQuantifiedRow(call);
            IncludesStructuralQuery = true;
        }
        else if (binding.ResultRuleId == "subquery.field-metadata" && owner == nameof(QueryFieldMetadata))
        {
            var arguments = call.Arguments.OrderBy(arg => arg.Parameter!.Ordinal).ToArray();
            var query = arguments[0];
            if (Read(query.Value, query.Parameter!.Type) is not Query<object> declaration || declaration.Projection.Fields is not [var output])
                throw ComparisonFailure(call);
            var fieldResult = ScalarField(declaration, output, call);
            result = fieldResult;
            if (arguments.Length == 2)
            {
                var alias = arguments[1];
                string resolved = alias.Value switch
                {
                    IDelegateCreationOperation naming when ReadProjectionName(naming) is Func<IField, string> choose => choose(fieldResult),
                    { ConstantValue: { HasValue: true, Value: string name } } => name,
                    _ => throw new Unproved(alias.Value, "ORMPC004", "A query field alias requires a closed string or pure naming expression.")
                };
                result = StructuralFieldDispatch.Visit(fieldResult, new FieldAlias(resolved), call);
            }
            IncludesStructuralQuery = true;
        }
        else if (binding.ResultRuleId == "subquery.scalar-field" && call.Arguments is [var body] &&
            Read(body.Value, body.Parameter!.Type) is Query<object> scalar && scalar.Projection.Fields is [var column])
        {
            result = ScalarField(scalar, column, call);
            IncludesStructuralQuery = true;
        }
        else if (binding.ResultRuleId == "subquery.closed-comparison" ||
            binding.ResultRuleId == "subquery.captured-comparison" && ReferenceEquals(call, CapturedCall))
        {
            result = ReadSubqueryComparison(call);
            IncludesStructuralQuery = true;
        }
        else if (binding.OperationId == "atom.a01.field.condition" && call.Arguments is [var condition] &&
            Read(condition.Value, condition.Parameter!.Type) is Condition predicate) result = Sql.Field(predicate);
        else if (binding.OperationId == "comparison.quantified" && owner == nameof(Sql) &&
            call.Arguments is [var queryArgument] && Read(queryArgument.Value, queryArgument.Parameter!.Type) is Query<object> source)
            result = method.Name == nameof(Sql.Any) ? Sql.Any(source) : Sql.All(source);
        else if (owner == nameof(Sql) && binding.OperationId is "atom.a05.exists" or "atom.a05.notExists" or "atom.a05.unique" &&
            call.Arguments is [var sourceArgument] && Read(sourceArgument.Value, sourceArgument.Parameter!.Type) is Query<object> predicateQuery)
        {
            result = method.Name switch
            {
                nameof(Sql.Exists) => Sql.Exists(predicateQuery),
                nameof(Sql.NotExists) => Sql.NotExists(predicateQuery),
                nameof(Sql.Unique) => Sql.Unique(predicateQuery),
                _ => throw ComparisonFailure(call)
            };
            IncludesStructuralQuery = true;
        }
        else if (binding.ResultRuleId == "comparison.closed" || AreClosedFields() || windowHandles is not null && binding.ResultRuleId == "comparison.parameter" ||
            windowInput is not null && binding.ResultRuleId == "comparison.mixed")
        {
            object? receiver = call.Instance is { } instance ? Read(instance, instance.Type!) : null;
            var args = new object?[method.Parameters.Length];
            foreach (var argument in call.Arguments)
                args[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
            result = args switch
            {
                [SqlTypeDescriptor element, IField[] fields] when owner == nameof(Sql) =>
                    StructuralArrayType.Create(element, call).Quantify(call, fields),
                [StructuralArrayType type, IField field] when owner == nameof(Sql) => type.Quantify(call, field),
                [StructuralQuantifiedArray model, ..] when owner == nameof(PredicateModel) => model.Inspect(method.Name, args, call),
                [IField field, StructuralQuantifiedArray quantified] => quantified.Compare(field, method.Name, null, call),
                [IField field, SqlComparator comparator, StructuralQuantifiedArray quantified] =>
                    quantified.Compare(field, method.Name, comparator, call),
                [SqlComparator op] when owner == nameof(OperatorMetadata) => method.Name switch
                {
                    nameof(OperatorMetadata.ToSql) => op.ToSql(), nameof(OperatorMetadata.ToKeyword) => op.ToKeyword(),
                    nameof(OperatorMetadata.Inverse) => op.Inverse(), nameof(OperatorMetadata.Mirror) => op.Mirror(),
                    nameof(OperatorMetadata.SupportsQuantifier) => op.SupportsQuantifier(),
                    nameof(OperatorMetadata.SupportsSubselect) => op.SupportsSubselect(),
                    nameof(OperatorMetadata.SupportsNulls) => op.SupportsNulls(), _ => throw ComparisonFailure(call)
                },
                [QuantifiedQuery<object> quantified, ..] when owner == nameof(PredicateModel) => (method.Name, args) switch
                {
                    (nameof(PredicateModel.GetQuantifier), [_]) => quantified.GetQuantifier(),
                    (nameof(PredicateModel.GetQuery), [_]) => quantified.GetQuery(),
                    (nameof(PredicateModel.WithQuantifier), [_, Quantifier replacement]) => quantified.WithQuantifier(replacement),
                    (nameof(PredicateModel.WithQuery), [_, Query<object> replacement]) => quantified.WithQuery(replacement),
                    _ => throw ComparisonFailure(call)
                },
                [Query<object> query] when owner == nameof(SelectNullTests) =>
                    method.Name == nameof(SelectNullTests.IsNull) ? query.IsNull() : query.IsNotNull(),
                [Condition model, ..] when owner == nameof(PredicateModel) => (method.Name, args) switch
                {
                    (nameof(PredicateModel.GetInField), [_]) => model.GetInField(),
                    (nameof(PredicateModel.GetInList), [_]) => model.GetInList(),
                    (nameof(PredicateModel.GetNullTestQuery), [_]) => model.GetNullTestQuery(),
                    (nameof(PredicateModel.GetExistsQuery), [_]) => model.GetExistsQuery(),
                    (nameof(PredicateModel.GetUniqueQuery), [_]) => model.GetUniqueQuery(),
                    (nameof(PredicateModel.WithExistsQuery), [_, Query<object> query]) => model.WithExistsQuery(query),
                    (nameof(PredicateModel.WithUniqueQuery), [_, Query<object> query]) => model.WithUniqueQuery(query),
                    (nameof(PredicateModel.GetSymmetric), [_]) => model.GetSymmetric(),
                    (nameof(PredicateModel.WithSymmetric), [_, bool symmetric]) => model.WithSymmetric(symmetric),
                    (nameof(PredicateModel.GetNullTestField), [_]) => model.GetNullTestField(),
                    (nameof(PredicateModel.WithNullTestField), [_, IField field]) => model.WithNullTestField(field),
                    _ => throw ComparisonFailure(call)
                },
                [IField field, ..] => StructuralFieldDispatch.Visit(field, new ClosedComparison(method.Name, args, receiver, call), call),
                _ => throw ComparisonFailure(call)
            };
            IncludesStructuralQuery = true;
        }
        else return false;
        recipes.Add(binding.ReplayRecipeId);
        return true;

        bool AreClosedFields() =>
            binding.ResultRuleId == "condition.three-valued" && owner == nameof(FieldOperations) &&
            method.Name is nameof(FieldOperations.Eq) or nameof(FieldOperations.Ne) or nameof(FieldOperations.Gt) or nameof(FieldOperations.Ge)
                or nameof(FieldOperations.Lt) or nameof(FieldOperations.Le) &&
            method.Parameters.Length == 2 && method.Parameters.All(p => p.Type is INamedTypeSymbol { Name: nameof(Field<int>), Arity: 1 });
    }

    private sealed record ClosedComparison(string Name, object?[] Arguments, object? Receiver, IOperation At) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field)
        {
            if (Receiver is BetweenAndStep<T> lower && Name == nameof(BetweenAndStep<T>.And)) return lower.And(field);
            if (Arguments.Length == 1) return Name switch
            {
                nameof(FieldOperations.IsNull) => field.IsNull(),
                nameof(FieldOperations.IsNotNull) => field.IsNotNull(),
                _ => throw ComparisonFailure(At)
            };
            if (Arguments is [_, Field<T> low, Field<T> high])
                return Name switch
                {
                    nameof(FieldOperations.Between) => field.Between(low, high),
                    nameof(FieldOperations.NotBetween) => field.NotBetween(low, high),
                    nameof(ExtendedRowOperations.BetweenSymmetric) => field.BetweenSymmetric(low, high),
                    nameof(ExtendedRowOperations.NotBetweenSymmetric) => field.NotBetweenSymmetric(low, high),
                    _ => throw ComparisonFailure(At)
                };
            if (Arguments is [_, Field<T> bound] && Name is nameof(ExtendedRowOperations.Between) or
                nameof(ExtendedRowOperations.NotBetween) or nameof(ExtendedRowOperations.BetweenSymmetric) or nameof(ExtendedRowOperations.NotBetweenSymmetric))
                return Name switch
                {
                    nameof(ExtendedRowOperations.Between) => field.Between(bound),
                    nameof(ExtendedRowOperations.NotBetween) => field.NotBetween(bound),
                    nameof(ExtendedRowOperations.BetweenSymmetric) => field.BetweenSymmetric(bound),
                    nameof(ExtendedRowOperations.NotBetweenSymmetric) => field.NotBetweenSymmetric(bound),
                    _ => throw ComparisonFailure(At)
                };
            if (Arguments is [_, IField[] members] && members.All(member => member is Field<T>))
            {
                var fields = members.Cast<Field<T>>().ToArray();
                return Name == nameof(FieldOperations.In) ? field.In(fields) : field.NotIn(fields);
            }
            if (Arguments[^1] is Query<object> query)
            {
                var typed = Typed<T>(query);
                return (Name, Arguments) switch
                {
                    (nameof(FieldOperations.In), _) => field.In(typed),
                    (nameof(FieldOperations.NotIn), _) => field.NotIn(typed),
                    (nameof(FieldOperations.CompareWith), [_, SqlComparator comparator, _]) => field.CompareWith(comparator, typed),
                    (nameof(FieldOperations.Compare), [_, ComparisonKind comparison, _]) => field.Compare(comparison, typed),
                    _ => field.Compare(Operator(), typed)
                };
            }
            if (Arguments[^1] is QuantifiedQuery<object> quantified)
            {
                var typed = quantified.GetQuantifier() == Quantifier.Any ? Sql.Any(Typed<T>(quantified.GetQuery())) : Sql.All(Typed<T>(quantified.GetQuery()));
                return (Name, Arguments) switch
                {
                    (nameof(FieldOperations.CompareWith), [_, SqlComparator comparator, _]) => field.CompareWith(comparator, typed),
                    (nameof(FieldOperations.Compare), [_, ComparisonKind comparison, _]) => field.Compare(comparison, typed),
                    _ => field.Compare(Operator(), typed)
                };
            }
            return Arguments switch
            {
                [_, Field<T> right] => field.Compare(Operator(), right),
                [_, ComparisonKind comparison, Field<T> right] => field.Compare(comparison, right),
                [_, SqlComparator comparator, Field<T> right] => field.CompareWith(comparator, right),
                _ => throw ComparisonFailure(At)
            };
        }

        private ComparisonKind Operator() => Name switch
        {
            nameof(FieldOperations.Eq) => ComparisonKind.Eq, nameof(FieldOperations.Ne) => ComparisonKind.Ne,
            nameof(FieldOperations.Lt) => ComparisonKind.Lt, nameof(FieldOperations.Le) => ComparisonKind.Le,
            nameof(FieldOperations.Gt) => ComparisonKind.Gt, nameof(FieldOperations.Ge) => ComparisonKind.Ge,
            nameof(FieldOperations.IsDistinctFrom) => ComparisonKind.IsDistinctFrom,
            nameof(FieldOperations.IsNotDistinctFrom) => ComparisonKind.IsNotDistinctFrom,
            _ => throw ComparisonFailure(At)
        };

        private static Query<T> Typed<T>(Query<object> query) =>
            new(new(query.Projection.Shape, query.Projection.Fields), query.Node, query.Captured);
    }

    private static Unproved ComparisonFailure(IOperation at) =>
        new(at, "ORMPC004", "The comparison requires its original operands, closed operator and compatible scalar projection.");
}
