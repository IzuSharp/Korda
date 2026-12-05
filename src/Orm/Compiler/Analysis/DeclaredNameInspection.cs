using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static object? Declaration(IOperation operand, KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        if (operand is IConversionOperation { IsImplicit: true, OperatorMethod: null, Conversion.IsReference: true } conversion)
            operand = conversion.Operand;
        if (operand is ILocalReferenceOperation local && local.Type is INamedTypeSymbol { ContainingNamespace.Name: "Orm" } carrier &&
            carrier.ContainingAssembly.Name is "Korda.Orm.Contracts" or "Korda.Orm.Language" or "Korda.Orm.Types" &&
            carrier.Name is nameof(Table) or "Field" or "SqlTableRow" or nameof(SqlTableMetadata) or "TableIdentity" or "SqlEmbeddableType" or "SqlEnumLabels" or "SqlEnumLabel" or "SqlFieldBinding" or "StaticConversion" or "SqlColumnDefinition" or "SqlColumnGenerator" or "SqlGeneratorContext" or "DdlBuilder" or "SqlComposite" or nameof(SqlSchema) or nameof(SqlConstraint) or nameof(UpdateBuilder) or nameof(DeleteBuilder) or nameof(MergeBuilder) or nameof(MergeModelAction) or nameof(InsertBuilder) or nameof(WithClause) or nameof(ConflictBuilder) or nameof(InsertConflictOptions) or nameof(InsertSourceOptions) or nameof(InsertSetRows) or nameof(InsertConflictUpdate) or nameof(Asterisk) or
                nameof(RoutineParameter<int>) or nameof(RoutineParameterMetadata) or nameof(RoutineMetadata))
            return RetainedLocal(local, matcher, bindings);
        if (operand is IInvocationOperation factory && ConversionDeclaration(factory, matcher, bindings) is { } conversionValue) return conversionValue;
        if (operand is IObjectCreationOperation creation && (GeneratorConstruction(creation, matcher, bindings) ??
            RoutineConstruction(creation, matcher, bindings)) is { } declared) return declared;
        if (RoutineTypeId(operand, matcher, bindings) is { } typeId) return typeId;
        if (RecordResult(operand, matcher, bindings) is { } recordResult) return recordResult;
        if (operand is IInvocationOperation { TargetMethod.Name: nameof(Enumerable.Count), Arguments: [var source], SemanticModel: { } model } count &&
            SymbolEqualityComparer.Default.Equals(count.TargetMethod.ContainingType, model.Compilation.GetTypeByMetadataName("System.Linq.Enumerable")))
        {
            return Declaration(source.Value, matcher, bindings) switch
            {
                IEnumerable<IField> fields => fields.Count(),
                IEnumerable<SqlSchema> schemas => schemas.Count(),
                IEnumerable<DdlBuilder<Ddl.Create, Ddl.Index>> indexes => indexes.Count(),
                IEnumerable<SqlCompositeDeclaration> udts => udts.Count(),
                IEnumerable<SqlDomain> domains => domains.Count(),
                IEnumerable<SqlTableMetadata> tables => tables.Count(),
                IEnumerable<SqlConstraintMetadata> keys => keys.Count(),
                IEnumerable<RoutineParameterMetadata> parameters => parameters.Count(),
                IEnumerable<ISqlSequenceDeclaration> sequences => sequences.Count(),
                _ => null
            };
        }
        var call = operand as IInvocationOperation;
        var property = operand as IPropertyReferenceOperation;
        var method = call?.TargetMethod ?? property?.Property.GetMethod;
        if (property?.Instance is not null && property.Property.ContainingType.OriginalDefinition.ToDisplayString() == "System.Collections.Immutable.ImmutableArray<T>" &&
            property.Property.Name is "Length" or "this[]")
        {
            var collection = Declaration(property.Instance, matcher, bindings);
            return collection switch
            {
                ImmutableArray<SqlName> names => ItemOrLength(names),
                ImmutableArray<string> text => ItemOrLength(text),
                ImmutableArray<Cte> definitions => ItemOrLength(definitions),
                ImmutableArray<IField> fields => ItemOrLength(fields),
                ImmutableArray<SqlSchema> schemas => ItemOrLength(schemas),
                ImmutableArray<DdlBuilder<Ddl.Create, Ddl.Index>> indexes => ItemOrLength(indexes),
                ImmutableArray<SqlCompositeDeclaration> udts => ItemOrLength(udts),
                ImmutableArray<SqlDomain> domains => ItemOrLength(domains),
                ImmutableArray<SqlTableMetadata> tables => ItemOrLength(tables),
                ImmutableArray<SqlConstraintMetadata> keys => ItemOrLength(keys),
                ImmutableArray<SqlFieldOperand> operands => ItemOrLength(operands),
                ImmutableArray<SqlSortOperand> keys => ItemOrLength(keys),
                ImmutableArray<ISqlSequenceDeclaration> sequences => ItemOrLength(sequences),
                ImmutableArray<SqlConstraint> constraints => ItemOrLength(constraints),
                ImmutableArray<SqlKeyColumn> keyColumns => ItemOrLength(keyColumns),
                ImmutableArray<SqlIndexKey> indexKeys => ItemOrLength(indexKeys),
                ImmutableArray<MergeModelAction> actions => ItemOrLength(actions),
                ImmutableArray<MutationField> mutationFields => ItemOrLength(mutationFields),
                ImmutableArray<MutationAssignment> assignments => ItemOrLength(assignments),
                ImmutableArray<MutationRow> rows => ItemOrLength(rows),
                ImmutableArray<SqlTypeDescriptor> types => ItemOrLength(types),
                ImmutableArray<RoutineParameterMetadata> parameters => ItemOrLength(parameters),
                _ => null
            };
        }
        if (method is null || matcher.Match(method).Binding is not { } binding) return null;
        if (call is not null && (binding.ResultRuleId == "composite.closed" && method.Name == nameof(Sql.Composite) ||
            binding.OperationId == "d04.create-index.on"))
            return SchemaMemberDeclaration(call, binding, matcher, bindings);
        if (call is not null && (binding.ResultRuleId == "ddl.index-inspection" ||
            binding.OperationId is "d04.create-index-where.where" or "model.d04.createindex.WithTable"))
            return IndexMetadata(call, binding, matcher, bindings);
        if (binding.ResultRuleId == "metadata.named-type-member" && call is not null) return NamedTypeMember(call, binding, matcher, bindings);
        if (binding.ResultRuleId == "metadata.field-binding") return RegisteredBindingMember(operand, binding, matcher, bindings);
        if (binding.ResultRuleId == "metadata.generator") return GeneratorMember(operand, binding, matcher, bindings);
        if (binding.ResultRuleId == "metadata.embeddable") return EmbeddableMember(operand, binding, matcher, bindings);
        if (binding.ResultRuleId == "metadata.enum-label") return EnumLabelMember(operand, binding, matcher, bindings);
        if (binding.ResultRuleId == "metadata.routine") return RoutineMember(operand, binding, matcher, bindings);
        if (binding.ResultRuleId == "metadata.query-order") return QueryOrderMetadata(operand, binding, matcher, bindings);
        if (binding.ResultRuleId == "metadata.sort-inspection") return OrderMetadata(operand, binding, matcher, bindings);
        if (binding.ResultRuleId == "metadata.star")
            return Star(operand, matcher, bindings, binding);
        if (binding.ResultRuleId == "metadata.identifier-array" && call is not null)
        {
            var name = Name(call.Arguments.Single().Value, matcher, bindings) ?? throw new UnprovenOperand();
            bindings.Add(binding);
            return name.GetName();
        }
        if (binding.ResultRuleId == "metadata.identifier-equality" && call?.Instance is { } target)
        {
            var left = Name(target, matcher, bindings) ?? throw new UnprovenOperand();
            var arg = call.Arguments.Single().Value;
            var right = arg.ConstantValue is { HasValue: true, Value: null } ? null : Name(arg, matcher, bindings) ?? throw new UnprovenOperand();
            bindings.Add(binding);
            return left.Equals(right);
        }
        if (binding.ResultRuleId == "metadata.identifier-parts" && call is not null)
        {
            var name = Name(call.Arguments[0].Value, matcher, bindings) ?? throw new UnprovenOperand();
            bindings.Add(binding);
            return name.Parts();
        }
        if (call is not null && (binding.ResultRuleId == "insert.closed-rows" ||
            binding.OperationId == "insert.target" && method.ContainingType.Name == nameof(Sql) ||
            binding.OperationId == "insert.defaults" && method.ContainingType.Name == nameof(DmlOperations)))
            return DeclaredInsert(call, binding, matcher, bindings);
        if (binding.ResultRuleId == "insert.closed-model")
            return InsertModel(operand, binding, matcher, bindings);
        if (binding.ResultRuleId == "mutation.field-operand" && call is not null)
            return MutationOperandField(call, binding, matcher, bindings);
        if (call is not null && binding.ResultRuleId == "mutation.write-model")
            return GuardedModel(call, binding, matcher, bindings);
        if (call is not null && (binding.ResultRuleId == "mutation.guarded-write" ||
            binding.OperationId is "update.target" or "delete.target" or "update.confirm-all-rows"))
            return GuardedWrite(call, binding, matcher, bindings);
        if (call is not null && binding.OperationId == "delete.where" && binding.ResultRuleId != "mutation.condition")
            return PredicateStage(call, binding, matcher, bindings);
        if (binding.ResultRuleId == "mutation.condition" && call is not null)
            return PredicateStage(call, binding, matcher, bindings);
        if (binding.ResultRuleId == "mutation.captured-set" && call is not null)
            return CapturedAssignment(call, binding, matcher, bindings);
        if (binding.ResultRuleId == "mutation.assignment-stage" && call is not null)
            return AssignmentStage(call, binding, matcher, bindings);
        if (binding.ResultRuleId == "ddl.constraint-model")
            return ConstraintModel(operand, binding, matcher, bindings);
        if (binding.ResultRuleId == "merge.action-model" && call is not null)
            return DeclaredMergeModel(call, binding, matcher, bindings);
        if (binding.ResultRuleId == "merge.declaration" && call is not null)
            return StandardMerge(call, binding, matcher, bindings);
        if (binding.ResultRuleId == "metadata.cte-mutation" && call is not null)
            return CteMutation(call, binding, matcher, bindings);
        if (binding.ResultRuleId == "ddl.foreign-key" && call is not null)
            return DeclaredForeignKey(call, binding, matcher, bindings);
        if (binding.ResultRuleId == "metadata.table-shape" ||
            binding.ResultRuleId == "ddl.declaration" && method.ContainingType.Name == nameof(Sql) && method.Name is nameof(Sql.PrimaryKey) or nameof(Sql.Unique))
            return TableMetadata(operand, binding, matcher, bindings);
        if (binding.ResultRuleId == "metadata.table-options")
            return TableOptions(operand, binding, matcher, bindings);
        if (binding.ResultRuleId == "metadata.closed-field" && call is not null)
            return InspectField(call, binding, matcher, bindings);
        if (binding.ResultRuleId == "metadata.logical-type" && call is not null)
            return InspectLogicalType(call, binding, matcher, bindings);
        if (binding.ResultRuleId == "metadata.dialect-type" && call is not null)
            return InspectDialectType(call, binding, matcher, bindings);
        if (binding.ResultRuleId == "metadata.column-declaration" && call is not null)
            return ColumnDeclaration(call, binding, matcher, bindings);
        if (binding.ResultRuleId == "metadata.query-projection" && call is not null)
            return InspectProjection(call, binding, matcher, bindings);
        if (binding.ResultRuleId == "metadata.record-shape")
            return RecordShape(operand, binding, matcher, bindings);
        if (binding.ResultRuleId == "metadata.cte-definition" && property?.Instance is { } clause)
        {
            if (Declaration(clause, matcher, bindings) is not WithClause<DynamicRecord> prefix) throw new UnprovenOperand();
            bindings.Add(binding);
            return prefix.Definition;
        }
        if (call is not null && (binding.ResultRuleId is "metadata.cte-declaration" or "metadata.cte-prefix" or "metadata.cte-list" ||
            binding.ResultRuleId == "cte.query-model" && binding.OperationId is "cte.as" or "cte.replace-materialization"))
            return CteDeclaration(call, binding, matcher, bindings);
        if (binding.ResultRuleId != "metadata.named-declaration") return null;
        var args = call?.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray() ?? [];
        var receiver = call?.Instance ?? property?.Instance;
        object? result;
        if (method.ContainingType.Name == nameof(Sql))
        {
            result = method.Name switch
            {
                nameof(Sql.Comment) => Sql.Comment(Text(args[0])),
                nameof(Sql.Named) => Sql.Named(Identifier(args[0]), Require<SqlComment>(args[1])),
                nameof(Sql.Catalog) => Sql.Catalog(Identifier(args[0])),
                nameof(Sql.Schema) => Sql.Schema(Identifier(args[0])),
                nameof(Sql.CharacterSet) => Sql.CharacterSet(Identifier(args[0])),
                nameof(Sql.Domain) when method.Arity == 0 => Sql.Domain(Identifier(args[0])),
                nameof(Sql.Domain) when IsInt32() => Sql.Domain<int>(Identifier(args[0])),
                nameof(Sql.Sequence) when method.Arity == 0 => Sql.Sequence(Identifier(args[0])),
                nameof(Sql.Sequence) when IsInt32() => Sql.Sequence<int>(Identifier(args[0])),
                nameof(Sql.Type) when args.Length == 1 => Sql.Type(Identifier(args[0])),
                nameof(Sql.Type) => NamedType(Identifier(args[0]), ClosedDescriptor(args[1], matcher, bindings)),
                nameof(Sql.Keyword) => Sql.Keyword(Text(args[0])),
                nameof(Sql.Collation) => Sql.Collation(Identifier(args[0])),
                _ => throw new UnprovenOperand()
            };
        }
        else if (method.ContainingType.Name == nameof(SchemaMetadata))
        {
            result = method.Name switch
            {
                nameof(SchemaMetadata.GetName) => Require<Collation>(args[0]).GetName(),
                nameof(SchemaMetadata.GetSchema) => Require<SqlNamedDeclaration>(args[0]).GetSchema(),
                nameof(SchemaMetadata.GetCatalog) => Require<SqlNamedDeclaration>(args[0]).GetCatalog(),
                _ => throw new UnprovenOperand()
            };
        }
        else if (receiver is null) throw new UnprovenOperand();
        else
        {
            var owner = Declaration(receiver, matcher, bindings);
            result = (owner, method.Name) switch
            {
                (SqlNamedDeclaration obj, nameof(SqlNamedDeclaration.GetName)) => obj.GetName(),
                (SqlNamedDeclaration obj, nameof(SqlNamedDeclaration.GetQualifiedName) or "get_Name") => obj.Name,
                (SqlNamedDeclaration obj, nameof(SqlNamedDeclaration.GetUnqualifiedName)) => obj.GetUnqualifiedName(),
                (SqlNamedDeclaration obj, nameof(SqlNamedDeclaration.GetComment)) => obj.GetComment(),
                (SqlNamedDeclaration obj, nameof(SqlNamedDeclaration.GetCommentPart) or "get_Comment") => obj.Comment,
                (SqlComment comment, "get_Text") => comment.Text,
                (Collation collation, "get_Name") => collation.Name,
                (SqlCatalog catalog, nameof(SqlCatalog.WithSchemas)) => catalog.WithSchemas(
                    Elements(args[0], "Korda.Orm.SqlSchema").Select(Require<SqlSchema>).ToArray()),
                (SqlCatalog catalog, nameof(SqlCatalog.GetSchema)) => method.Parameters[0].Type.SpecialType == SpecialType.System_String
                    ? catalog.GetSchema(Text(args[0])) : catalog.GetSchema(Identifier(args[0])),
                (SqlCatalog catalog, nameof(SqlCatalog.GetSchemas)) => catalog.GetSchemas(),
                (SqlCatalog catalog, nameof(SqlCatalog.SchemaStream)) => catalog.SchemaStream(),
                (SqlDomain domain, "get_BaseType") => (object?)domain.BaseType ?? MissingMetadataMember.Value,
                (SqlDomain<int> domain, "get_Type") => domain.Type,
                (SqlDomain domain, nameof(SqlDomain.GetChecks)) => domain.GetChecks(),
                (SqlNamedType named, "get_Name") => named.Name,
                (SqlNamedType named, "get_DataType") => (object?)named.DataType ?? MissingMetadataMember.Value,
                (SqlSchema schema, nameof(SqlSchema.GetTable)) => (object?)(method.Parameters[0].Type.SpecialType == SpecialType.System_String
                    ? schema.GetTable(Text(args[0])) : schema.GetTable(Identifier(args[0]))) ?? MissingMetadataMember.Value,
                (SqlSchema schema, nameof(SqlSchema.GetTables)) => schema.GetTables(),
                (SqlSchema schema, nameof(SqlSchema.TableStream)) => schema.TableStream(),
                (SqlSchema schema, nameof(SqlSchema.GetPrimaryKeys)) => args.Length == 0 ? schema.GetPrimaryKeys() :
                    method.Parameters[0].Type.SpecialType == SpecialType.System_String ? schema.GetPrimaryKeys(Text(args[0])) : schema.GetPrimaryKeys(Identifier(args[0])),
                (SqlSchema schema, nameof(SqlSchema.GetUniqueKeys)) => args.Length == 0 ? schema.GetUniqueKeys() :
                    method.Parameters[0].Type.SpecialType == SpecialType.System_String ? schema.GetUniqueKeys(Text(args[0])) : schema.GetUniqueKeys(Identifier(args[0])),
                (SqlSchema schema, nameof(SqlSchema.PrimaryKeyStream)) => schema.PrimaryKeyStream(),
                (SqlSchema schema, nameof(SqlSchema.UniqueKeyStream)) => schema.UniqueKeyStream(),
                (SqlSchema schema, nameof(SqlSchema.ForeignKeyStream)) => schema.ForeignKeyStream(),
                (SqlSchema schema, nameof(SqlSchema.GetForeignKeys)) => args.Length == 0 ? schema.GetForeignKeys() :
                    schema.GetForeignKeys(Identifier(args[0])),
                (SqlSchema schema, nameof(SqlSchema.GetIndexes)) => args.Length == 0 ? schema.GetIndexes() :
                    method.Parameters[0].Type.SpecialType == SpecialType.System_String ? schema.GetIndexes(Text(args[0])) : schema.GetIndexes(Identifier(args[0])),
                (SqlSchema schema, nameof(SqlSchema.IndexStream)) => schema.IndexStream(),
                (SqlSchema schema, nameof(SqlSchema.GetUdts)) => schema.GetUdts(),
                (SqlSchema schema, nameof(SqlSchema.UdtStream)) => schema.UdtStream(),
                (SqlSchema schema, nameof(SqlSchema.GetUdt)) => (object?)(method.Parameters[0].Type.SpecialType == SpecialType.System_String
                    ? schema.GetUdt(Text(args[0])) : schema.GetUdt(Identifier(args[0]))) ?? MissingMetadataMember.Value,
                (SqlSchema schema, nameof(SqlSchema.GetDomains)) => schema.GetDomains(),
                (SqlSchema schema, nameof(SqlSchema.DomainStream)) => schema.DomainStream(),
                (SqlSchema schema, nameof(SqlSchema.GetSequences)) => schema.GetSequences(),
                (SqlSchema schema, nameof(SqlSchema.SequenceStream)) => schema.SequenceStream(),
                (SqlSchema schema, nameof(SqlSchema.GetSequence)) => (object?)(method.Parameters[0].Type.SpecialType == SpecialType.System_String
                    ? schema.GetSequence(Text(args[0])) : schema.GetSequence(Identifier(args[0]))) ?? MissingMetadataMember.Value,
                (SqlSchema schema, nameof(SqlSchema.GetCatalog)) => schema.GetCatalog(),
                (SqlSchema schema, nameof(SqlSchema.WithContents)) => schema.WithContents(
                    tables: CheckedItems<SqlTableMetadata>(0), domains: CheckedItems<SqlDomain>(1),
                    sequences: CheckedItems<ISqlSequenceDeclaration>(2), udts: CheckedItems<SqlCompositeDeclaration>(3)),
                (SqlSchema schema, nameof(SqlSchema.GetDomain)) => method.Parameters[0].Type.SpecialType == SpecialType.System_String
                    ? schema.GetDomain(Text(args[0])) : schema.GetDomain(Identifier(args[0])),
                _ => throw new UnprovenOperand()
            };
        }
        if (result is null) throw new UnprovenOperand();
        bindings.Add(binding);
        return result;

        static SqlNamedType NamedType(SqlName name, SqlTypeDescriptor descriptor)
        {
            if (descriptor.ClrType == typeof(int)) return Sql.Type(name, SqlTypes.Define(descriptor, SqlTypes.Int32));
            if (descriptor.ClrType == typeof(string)) return Sql.Type(name, SqlTypes.Define(descriptor, SqlTypes.Text));
            if (descriptor.ClrType == typeof(decimal)) return Sql.Type(name, SqlTypes.Define(descriptor, SqlTypes.Decimal));
            throw new UnprovenOperand();
        }

        bool IsInt32() => method.TypeArguments is [{ SpecialType: SpecialType.System_Int32 }] &&
            (args.Length == 1 || args[1].SemanticModel is { } model && ScalarExpressionPlanner.KnownDescriptor(model, args[1], nameof(SqlTypes.Int32)));

        object ItemOrLength<T>(ImmutableArray<T> items) where T : class
        {
            if (property!.Property.Name == "Length") return items.Length;
            if (property.Arguments.Single().Value.ConstantValue is not { HasValue: true, Value: int index } || (uint)index >= (uint)items.Length)
                throw new UnprovenOperand();
            return items[index];
        }

        SqlName Identifier(IOperation value) => value.Type?.SpecialType == SpecialType.System_String
            ? Sql.Name(Text(value)) : Name(value, matcher, bindings) ?? throw new UnprovenOperand();

        T Require<T>(IOperation value) => Declaration(value, matcher, bindings) is T known ? known : throw new UnprovenOperand();

        T[]? CheckedItems<T>(int ordinal) where T : class => args[ordinal].ConstantValue is { HasValue: true, Value: null }
            ? null : Elements(args[ordinal], "Korda.Orm." + typeof(T).Name).Select(Require<T>).ToArray();
    }
}
