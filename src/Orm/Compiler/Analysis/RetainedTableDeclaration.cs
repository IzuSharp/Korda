using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    internal static Table? ReadRetainedPhysicalTable(ILocalReferenceOperation local, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        try { return RetainedLocal(local, matcher, bindings, physicalDefinitionOnly: true) as Table; }
        catch (UnprovenOperand) { return null; }
    }

    internal static IField? ReadRetainedPhysicalColumn(ILocalReferenceOperation local, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        if (UnchangedLocalInitializer(local) is not IInvocationOperation column) return null;
        try { return PhysicalColumn(column, matcher, bindings); }
        catch (UnprovenOperand) { return null; }
    }

    internal static IOperation? UnchangedLocalInitializer(ILocalReferenceOperation local, IMethodSymbol? readOnlyMethod = null)
    {
        if (local.SemanticModel is not { } model || local.Local.RefKind != RefKind.None ||
            local.Local.DeclaringSyntaxReferences is not [var reference] || reference.SyntaxTree != local.Syntax.SyntaxTree ||
            reference.GetSyntax() is not VariableDeclaratorSyntax { Initializer: { } initializer, Parent.Parent.Parent: BlockSyntax block } ||
            initializer.Span.End > local.Syntax.SpanStart || !block.Span.Contains(local.Syntax.Span)) return null;
        foreach (var name in block.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (name.Identifier.ValueText != local.Local.Name || !SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(name).Symbol, local.Local))
                continue;
            if (name.Ancestors().TakeWhile(n => n != block).Any(n => n is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax) ||
                model.GetOperation(name) is not ILocalReferenceOperation use) return null;
            IOperation read = use;
            while (read.Parent is IConversionOperation { IsImplicit: true, OperatorMethod: null, Conversion.IsReference: true } conversion) read = conversion;
            if (read.Parent is IArgumentOperation { Parameter.RefKind: RefKind.None } ||
                readOnlyMethod is not null && read.Parent is IArgumentOperation { Parameter.RefKind: RefKind.In, Parent: IInvocationOperation caller } &&
                    SymbolEqualityComparer.Default.Equals(caller.TargetMethod.OriginalDefinition, readOnlyMethod.OriginalDefinition) ||
                read.Parent is IInvocationOperation { Instance: { } receiver } && receiver == read ||
                read.Parent is IPropertyReferenceOperation { Instance: { } owner } && owner == read ||
                read.Parent is IArrayInitializerOperation or ICollectionExpressionOperation) continue;
            return null;
        }
        return model.GetOperation(initializer.Value);
    }

    private static object? RetainedLocal(ILocalReferenceOperation local, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings, bool physicalDefinitionOnly = false)
    {
        var value = UnchangedLocalInitializer(local) ?? throw new UnprovenOperand();
        var model = local.SemanticModel!;
        var reference = local.Local.DeclaringSyntaxReferences[0];
        if (value is IInvocationOperation factory && ReadDefinition(factory) is { } definition) return definition;
        Table? ReadDefinition(IInvocationOperation declaration)
        {
            if (declaration.TargetMethod is not { Name: nameof(Table.Define), IsStatic: true, ContainingAssembly.Name: "Korda.Orm.Contracts" } ||
                !SymbolEqualityComparer.Default.Equals(declaration.TargetMethod.ContainingType, model.Compilation.GetTypeByMetadataName("Korda.Orm.Table")) ||
                declaration.Arguments.Length is not (1 or 2) ||
                Name(declaration.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value, matcher, bindings) is not { } identifier) return null;
            var keys = declaration.Arguments.Length == 1 ? [] : ReadDeclaredKeys(declaration.Arguments.Single(a => a.Parameter!.Ordinal == 1).Value, model.Compilation);
            return new Table(new RelationId(-1L - reference.Span.Start), identifier, null, keys);
        }
        if (value is IInvocationOperation named && matcher.Match(named.TargetMethod).Binding is
            { OperationId: "relation.physical", ReplayRecipeId: "Korda.Orm.Sql.NamedTable" } binding)
        {
            var comment = named.Arguments.Single(a => a.Parameter!.Ordinal == 1).Value.ConstantValue;
            if (!comment.HasValue || comment.Value is not (null or string)) throw new UnprovenOperand();
            var name = Name(named.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value, matcher, bindings)
                ?? throw new UnprovenOperand();
            bindings.Add(binding);
            var table = new Table(new RelationId(-1L - reference.Span.Start), name, null, []);
            return new Table(table.Node with { DeclaredComment = (string?)comment.Value });
        }
        if (value is IInvocationOperation { Instance: { } receiver,
                Arguments: [{ Value.ConstantValue: { HasValue: true, Value: string alias } }] } aliasCall &&
            matcher.Match(aliasCall.TargetMethod).Binding is { ReplayRecipeId: "Korda.Orm.Table.As" } aliasBinding &&
            (receiver switch
            {
                ILocalReferenceOperation source => RetainedLocal(source, matcher, bindings, physicalDefinitionOnly: true) as Table,
                IInvocationOperation inline => ReadDefinition(inline),
                _ => null
            }) is { } underlying)
        {
            bindings.Add(aliasBinding);
            return underlying.WithAlias(alias, new RelationId(-1L - reference.Span.Start));
        }
        if (value is IInvocationOperation { Instance: ILocalReferenceOperation original } declaration &&
            declaration.TargetMethod.ContainingAssembly.Identity.GetDisplayName() == typeof(Table).Assembly.FullName &&
            declaration.TargetMethod.ContainingType.ToDisplayString() == "Korda.Orm.Table" &&
            declaration.TargetMethod.Name is nameof(Table.WithColumns) or nameof(Table.WithFinalRowImage) &&
            RetainedLocal(original, matcher, bindings, physicalDefinitionOnly: true) is Table physical)
        {
            if (declaration.TargetMethod.Name == nameof(Table.WithColumns) && declaration.Arguments is [var fields])
                return physical.WithColumns([.. Elements(fields.Value, "Korda.Orm.IField").Select(field => ClosedField(field, matcher, bindings))]);
            if (declaration.TargetMethod.Name == nameof(Table.WithFinalRowImage) && declaration.Arguments.Length == 2)
            {
                var flags = declaration.Arguments.OrderBy(arg => arg.Parameter!.Ordinal).Select(arg => arg.Value.ConstantValue).ToArray();
                if (flags is [{ HasValue: true, Value: bool insert }, { HasValue: true, Value: bool update }])
                    return physical.WithFinalRowImage(insert, update);
            }
        }
        if (physicalDefinitionOnly) throw new UnprovenOperand();
        if (value is IInvocationOperation generated && matcher.Match(generated.TargetMethod).Binding is { ResultRuleId: "metadata.retained-column" } raw)
            return RetainedRawColumn(generated, raw, matcher, bindings);
        if (value is IInvocationOperation { TargetMethod.Name: "Bind" } bound && matcher.Match(bound.TargetMethod).Binding is { ResultRuleId: "metadata.field-binding" } bindingRead)
            return RegisteredBindingMember(bound, bindingRead, matcher, bindings, retained: true);
        if (value.Type is INamedTypeSymbol { Name: "Field" }) return ClosedField(value, matcher, bindings);
        return Declaration(value, matcher, bindings);
    }

    private static IField PhysicalColumn(IInvocationOperation call, KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        if (call.SemanticModel is not { } model || call.TargetMethod.ContainingAssembly.Name != "Korda.Orm.Contracts" ||
            !SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, model.Compilation.GetTypeByMetadataName("Korda.Orm.Table")) ||
            call.TargetMethod.Name != nameof(Table.Column) || call.Instance is not ILocalReferenceOperation local ||
            RetainedLocal(local, matcher, bindings) is not Table table) throw new UnprovenOperand();
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        if (args.Length is not (2 or 3)) throw new UnprovenOperand();
        string? conversion = args.Length == 2 || Null(args[2]) ? null : Text(args[2]);
        string name = Text(args[0]);
        if (args[1] is IInvocationOperation { Arguments: [], TargetMethod.TypeArguments: [var carrier] } witness &&
            matcher.Match(witness.TargetMethod).Binding is { OperationId: "metadata.a01.type.closed", ReplayRecipeId: "Korda.Orm.Sql.GetDataType" } binding &&
            DocumentScalar.Find(carrier) is { } document)
        {
            bindings.Add(binding);
            if (document.Descriptor == Sql.JsonType.Descriptor) return table.Column(name, Sql.JsonType, conversion);
            if (document.Descriptor == Sql.NullableJsonType.Descriptor) return table.Column(name, Sql.NullableJsonType, conversion);
            if (document.Descriptor == Sql.JsonbType.Descriptor) return table.Column(name, Sql.JsonbType, conversion);
            if (document.Descriptor == Sql.NullableJsonbType.Descriptor) return table.Column(name, Sql.NullableJsonbType, conversion);
            throw new UnprovenOperand();
        }
        var descriptor = ClosedDescriptor(args[1], matcher, bindings);
        return descriptor.ClrType == typeof(int) ? table.Column(name, SqlTypes.Define(descriptor, SqlTypes.Int32), conversion) :
            descriptor.ClrType == typeof(int?) ? table.Column(name, SqlTypes.Define(descriptor, SqlTypes.NullableInt32), conversion) :
            descriptor.ClrType == typeof(long) ? table.Column(name, SqlTypes.Define(descriptor, SqlTypes.Int64), conversion) :
            descriptor.ClrType == typeof(bool) ? table.Column(name, SqlTypes.Define(descriptor, SqlTypes.Boolean), conversion) :
            descriptor.ClrType == typeof(bool?) ? table.Column(name, SqlTypes.Define(descriptor, SqlTypes.NullableBoolean), conversion) :
            descriptor.ClrType == typeof(decimal) ? table.Column(name, SqlTypes.Define(descriptor, SqlTypes.Decimal), conversion) :
            descriptor.ClrType == typeof(decimal?) ? table.Column(name, SqlTypes.Define(descriptor, SqlTypes.NullableDecimal), conversion) :
            descriptor.ClrType == typeof(string) ? table.Column(name, SqlTypes.Define(descriptor, SqlTypes.Text), conversion) :
            descriptor.ClrType == typeof(byte[]) ? table.Column(name, SqlTypes.Define(descriptor, SqlTypes.Binary), conversion) : throw new UnprovenOperand();
    }

    private static object TableMetadata(IOperation operand, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        var call = operand as IInvocationOperation;
        var property = operand as IPropertyReferenceOperation;
        var method = call?.TargetMethod ?? property?.Property.GetMethod ?? throw new UnprovenOperand();
        var args = call?.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray() ?? [];
        var receiver = call?.Instance ?? property?.Instance;
        object? result;
        if (method.ContainingType.Name == nameof(Sql))
        {
            if (method.Name == nameof(Sql.TableRow))
            {
                var owner = Known<Table>(args[0]);
                if (args[1] is not IPropertyReferenceOperation { Property.Name: nameof(Query<int>.Projection), Instance: IInvocationOperation select } ||
                    matcher.Match(select.TargetMethod).Binding is not { OperationId: "select.projection" } selectBinding)
                    throw new UnprovenOperand();
                IField[] fields = select.TargetMethod.Name switch
                {
                    nameof(Sql.SelectDynamic) when select.Arguments is [var sequence] => Fields(sequence.Value),
                    nameof(Sql.Select) when select.Arguments.Length is >= 1 and <= 22 &&
                        select.TargetMethod.Parameters.All(p => p.Type.Name == "Field") => [.. select.Arguments.OrderBy(a => a.Parameter!.Ordinal)
                            .Select(a => ClosedField(a.Value, matcher, bindings))],
                    _ => throw new UnprovenOperand()
                };
                var projection = select.TargetMethod.Name == nameof(Sql.Select) && select.TargetMethod.Arity > 1
                    ? QueryProjection.Create<DynamicRecord>(fields, ordinalAliases: true) : Sql.SelectDynamic(fields).Projection;
                bindings.Add(selectBinding);
                result = Sql.TableRow(owner, projection);
            }
            else
            {
                bool primary = method.Name == nameof(Sql.PrimaryKey);
                if (!primary && method.Name != nameof(Sql.Unique)) throw new UnprovenOperand();
                var arg = args[0];
                if (method.Parameters[0].Type is IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_String })
                {
                    var names = Elements(arg, "string").Select(Text).ToArray();
                    result = primary ? Sql.PrimaryKey(names) : Sql.Unique(names);
                }
                else if (method.Parameters[0].Type is IArrayTypeSymbol { ElementType.Name: nameof(SqlName) })
                {
                    var names = Elements(arg, "Korda.Orm.SqlName").Select(v => Name(v, matcher, bindings) ?? throw new UnprovenOperand()).ToArray();
                    result = primary ? Sql.PrimaryKey(names) : Sql.Unique(names);
                }
                else
                {
                    var fields = Fields(arg);
                    result = primary ? Sql.PrimaryKey(fields) : Sql.Unique(fields);
                }
            }
        }
        else if (method.ContainingType.Name == nameof(DmlOperations) && method.Name == nameof(DmlOperations.Identity))
            result = StructuralFieldDispatch.Visit(ClosedField(args[1], matcher, bindings),
                new DeclareTableIdentity(Known<Table>(args[0])), operand);
        else if (method.Name == nameof(SchemaMetadata.Describe))
        {
            var row = Known<SqlTableRow<DynamicRecord>>(args[0]);
            var constraints = IsNull(args[1]) ? [] : Elements(args[1], "Korda.Orm.SqlConstraint").Select(Known<SqlConstraint>).ToArray();
            var indexes = IsNull(args[2]) ? [] : Elements(args[2], "Korda.Orm.DdlBuilder<Korda.Orm.Ddl.Create, Korda.Orm.Ddl.Index>")
                .Select(Known<DdlBuilder<Ddl.Create, Ddl.Index>>).ToArray();
            result = row.Describe(constraints, indexes, identity: OptionalField(args[3]), recordVersion: OptionalField(args[4]),
                recordTimestamp: OptionalField(args[5]), options: IsNull(args[6]) ? null : Known<SqlTableOptions>(args[6]), comment: Text(args[7]));
        }
        else if (method.Name == nameof(SchemaMetadata.GetTable) && method.ContainingType.Name == nameof(SchemaMetadata))
            result = ClosedField(args[0], matcher, bindings) is Field<int> field ? field.GetTable() : throw new UnprovenOperand();
        else if (receiver is null) throw new UnprovenOperand();
        else
        {
            var owner = Declaration(receiver, matcher, bindings);
            if (!binding.ReceiverOperations.IsEmpty && owner is SqlConstraintMetadata constraint)
            {
                string kind = constraint.Constraint.Node.Kind == DdlConstraintKind.Check ? "check" : "key";
                var selected = binding.ReceiverOperations.SingleOrDefault(route => route.ReceiverKind == kind)
                    ?? throw new UnprovenOperand();
                binding = binding with { OperationId = selected.OperationId, AvailabilityId = selected.AvailabilityId };
            }
            result = (owner,method.Name) switch
            {
                (SqlTableMetadata t, "get_Table") => t.Table,
                (SqlTableMetadata t, "get_Identity") => t.Identity,
                (SqlTableMetadata t, "get_Options") => t.Options,
                (SqlTableMetadata t, "get_RecordTimestamp") => t.RecordTimestamp,
                (SqlTableMetadata t, "get_RecordType") => t.RecordType,
                (SqlTableMetadata t, "get_RecordVersion") => t.RecordVersion,
                (SqlTableMetadata t, nameof(SqlTableMetadata.GetChecks)) => t.GetChecks(),
                (SqlTableMetadata t, nameof(SqlTableMetadata.GetIndexes)) => t.GetIndexes(),
                (SqlConstraintMetadata key, nameof(SqlConstraintMetadata.Condition)) => key.Condition(),
                (SqlTableMetadata t, nameof(SqlTableMetadata.GetTableType)) => t.GetTableType(),
                (SqlTableMetadata t, nameof(SqlTableMetadata.GetPrimaryKey)) => t.GetPrimaryKey(),
                (SqlTableMetadata t, nameof(SqlTableMetadata.GetUniqueKeys)) => t.GetUniqueKeys(),
                (SqlTableMetadata t, nameof(SqlTableMetadata.GetKeys)) => t.GetKeys(),
                (ITableIdentity identity, "get_Table") => identity.Table,
                (ITableIdentity identity, "get_Field") => identity.Field,
                (SqlIdentity identity, "get_Field") => identity.Field,
                (SqlIdentity identity, "get_Table") => identity.Table,
                (SqlTableMetadata t, nameof(SqlTableMetadata.GetReferences)) => t.GetReferences(),
                (SqlTableMetadata t, nameof(SqlTableMetadata.GetReferencesTo)) => t.GetReferencesTo(Known<Table>(args[0])),
                (SqlTableMetadata t, nameof(SqlTableMetadata.GetReferencesFrom)) => t.GetReferencesFrom(Known<SqlTableMetadata>(args[0])),
                (SqlConstraintMetadata key, nameof(SqlConstraintMetadata.GetKey)) => key.GetKey(Known<SqlTableMetadata>(args[0])),
                (SqlConstraintMetadata key, nameof(SqlConstraintMetadata.GetKeyFields)) => key.GetKeyFields(Known<SqlTableMetadata>(args[0])),
                (SqlConstraintMetadata key, nameof(SqlConstraintMetadata.GetKeyFieldsArray)) => key.GetKeyFieldsArray(Known<SqlTableMetadata>(args[0])),
                (SqlConstraintMetadata key, nameof(SqlConstraintMetadata.GetReferences)) => key.GetReferences(Known<SqlSchema>(args[0])),
                (SqlConstraintMetadata key, nameof(SqlConstraintMetadata.Unique)) => key.Unique(),
                (SqlConstraintMetadata key, nameof(SqlConstraintMetadata.GetDeleteRule)) => key.GetDeleteRule(),
                (SqlConstraintMetadata key, nameof(SqlConstraintMetadata.GetUpdateRule)) => key.GetUpdateRule(),
                (InverseForeignKey key, nameof(InverseForeignKey.GetForeignKey)) => key.GetForeignKey(),
                (InverseForeignKey key, nameof(InverseForeignKey.GetForeignKeyFields)) => key.GetForeignKeyFields(),
                (InverseForeignKey key, nameof(InverseForeignKey.GetForeignKeyFieldsArray)) => key.GetForeignKeyFieldsArray(),
                (SqlConstraintMetadata key, "get_Constraint") => key.Constraint,
                (SqlConstraintMetadata key, "get_Name") => key.Name,
                (SqlConstraintMetadata key, nameof(SqlConstraintMetadata.GetTable)) => key.GetTable(),
                (SqlConstraintMetadata key, nameof(SqlConstraintMetadata.Enforced)) => key.Enforced(),
                (SqlConstraintMetadata key, nameof(SqlConstraintMetadata.Nullable)) => key.Nullable(),
                (SqlConstraintMetadata key, nameof(SqlConstraintMetadata.IsPrimary)) => key.IsPrimary(),
                (SqlConstraintMetadata key, nameof(SqlConstraintMetadata.GetFields)) => key.GetFields(),
                (SqlConstraintMetadata key, nameof(SqlConstraintMetadata.GetFieldsArray)) => key.GetFieldsArray(),
                _ => throw new UnprovenOperand()
            };
        }
        bindings.Add(binding);
        return result ?? MissingMetadataMember.Value;

        static bool IsNull(IOperation v) => v.ConstantValue is { HasValue: true, Value: null };
        IField? OptionalField(IOperation v) => IsNull(v) ? null : ClosedField(v, matcher, bindings);
        IField[] Fields(IOperation v) => Elements(v, "Korda.Orm.IField").Select(f => ClosedField(f, matcher, bindings)).ToArray();
        T Known<T>(IOperation v) where T : class => Declaration(v, matcher, bindings) as T ?? throw new UnprovenOperand();
    }
}
