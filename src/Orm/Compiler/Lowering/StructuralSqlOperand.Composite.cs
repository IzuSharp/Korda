using Korda.Orm.Compiler.Analysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadComposite(IOperation input, out object? value)
    {
        value = null;
        var method = input switch
        {
            IInvocationOperation call => call.TargetMethod,
            IPropertyReferenceOperation property => property.Property.GetMethod,
            _ => null
        };
        if (method is null) return false;
        var binding = matcher.Match(method).Binding;
        if (binding?.ResultRuleId == "composite.record-origin" && input is IPropertyReferenceOperation { Instance: { } receiver })
        {
            if (method.ContainingType.Name == nameof(SqlCompositeConstructor<int>) &&
                Read(receiver, receiver.Type!) is StructuralComposite.Constructor constructor)
                value = constructor.Declaration;
            else if (receiver is ILocalReferenceOperation record &&
                NameInspectionLiteral.UnchangedLocalInitializer(record) is IInvocationOperation { Instance: ILocalReferenceOperation schema } factory &&
                matcher.Match(factory.TargetMethod).Binding?.DocumentationId == "M:Korda.Orm.SqlTableRow`1.Record(Korda.Orm.DynamicRecord)" &&
                NameInspectionLiteral.ReadTableRowDeclaration(schema, matcher) is { } retained)
            {
                // The original record capture and its shape validation already ran before this read.
                TableReads.Add(record);
                value = retained.Relation;
            }
            else throw new Unproved(input, "ORMPC004", "The record origin requires a closed constructor or an unchanged captured table record.");
            IncludesStructuralQuery = true;
            recipes.Add(binding.ReplayRecipeId!);
            return true;
        }
        if (binding?.ResultRuleId is not ("composite.closed" or "composite.closed-path")) return false;
        if (input is IInvocationOperation invocation) value = ReadCompositeCall(invocation);
        else if (input is IPropertyReferenceOperation { Instance: { } instance })
        {
            var owner = Read(instance, instance.Type!);
            value = (owner, method.Name) switch
            {
                (StructuralComposite.Path path, "get_Field") => path.Field,
                (SqlCompositeQualifier qualifier, "get_Table") => qualifier.Table,
                (SqlCompositeQualifier qualifier, "get_Path") => qualifier.Path,
                (_, "get_Declaration") => StructuralComposite.Path.Unwrap(owner, input).Declaration,
                (_, "get_TableField") => StructuralComposite.Path.Unwrap(owner, input).TableField,
                (_, "get_ParentField") => StructuralComposite.Path.Unwrap(owner, input).ParentField,
                (_, "get_Qualifier") => StructuralComposite.Path.Unwrap(owner, input).Qualifier,
                (StructuralComposite.Constructor built, "get_Arguments") => built.Arguments,
                (StructuralComposite.Constructor built, "get_Field") => built.Field,
                (_, "get_Package") => StructuralComposite.GetDeclaration(owner, input).Package,
                (_, "get_Descriptor") => StructuralComposite.GetDeclaration(owner, input).Descriptor,
                (_, "get_IsSynthetic") => StructuralComposite.GetDeclaration(owner, input).IsSynthetic,
                (_, "get_IsSqlUsable") => StructuralComposite.GetDeclaration(owner, input).IsSqlUsable,
                _ => throw StructuralComposite.Unknown(input)
            };
            if (!binding.ReceiverOperations.IsEmpty && method.Name == "get_Qualifier" && value is SqlCompositeQualifier qualifierValue)
                RecordReceiverOperation(binding, input, qualifierValue.Path is null ? "table-field" : "path-field");
        }
        else return false;
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId!);
        return true;
    }

    private object? ReadCompositeCall(IInvocationOperation call)
    {
        var method = call.TargetMethod;
        var args = new object?[method.Parameters.Length];
        var instance = call.Instance is { } owner ? Read(owner, owner.Type!) : null;
        foreach (var argument in call.Arguments)
        {
            var parameter = argument.Parameter!;
            if (method.Name == nameof(Sql.CompositeHierarchy))
            {
                args[parameter.Ordinal] = ReadCompositeHierarchy(argument.Value);
                continue;
            }
            if (method.Name == nameof(Sql.Composite) && parameter.Ordinal == 1)
            {
                if (!IsIdentitySnapshot(argument.Value)) throw StructuralComposite.Unknown(argument);
                continue;
            }
            if (method.Name == nameof(Sql.CompositeAttribute) && parameter.Ordinal == 1 &&
                TryReadCompositeColumnType(argument.Value, out var nested))
                args[parameter.Ordinal] = nested;
            else args[parameter.Ordinal] = Read(argument.Value, parameter.Type);
        }
        return (method.Name, instance, args) switch
        {
            (nameof(Sql.CompositePath), null, [StructuralComposite declaration, TableLike table, var column]) =>
                declaration.BindPath(table, column, call),
            (nameof(SqlCompositePath<int>.AsQualifier), StructuralComposite.Path path, [var declaration]) =>
                path.AsQualifier(StructuralComposite.GetDeclaration(declaration, call), call),
            (nameof(SqlCompositePath<int>.Member), StructuralComposite.Path path, [var declaration, SqlCompositeAttribute attribute]) =>
                path.Member(StructuralComposite.GetDeclaration(declaration, call), attribute, call),
            (nameof(Sql.CompositeHierarchy), null, [SqlCompositeHierarchy hierarchy]) => hierarchy,
            (nameof(SqlCompositeHierarchy.ParentOf), SqlCompositeHierarchy hierarchy, [var type]) =>
                hierarchy.ParentOf(StructuralComposite.GetDeclaration(type, call)),
            (nameof(SqlCompositeHierarchy.SubtypesOf), SqlCompositeHierarchy hierarchy, [var type]) =>
                hierarchy.SubtypesOf(StructuralComposite.GetDeclaration(type, call)),
            (nameof(SqlCompositeHierarchy.IsAssignableFrom), SqlCompositeHierarchy hierarchy, [var type, var candidate]) =>
                hierarchy.IsAssignableFrom(StructuralComposite.GetDeclaration(type, call), StructuralComposite.GetDeclaration(candidate, call)),
            (nameof(Sql.Composite), null, [SqlName name, _, SqlCompositeAttribute[] attributes]) =>
                StructuralComposite.Create(method.TypeArguments[0], name, false, attributes, call),
            (nameof(Sql.Composite), null, [SqlName name, _, bool synthetic, SqlCompositeAttribute[] attributes]) =>
                StructuralComposite.Create(method.TypeArguments[0], name, synthetic, attributes, call),
            (nameof(Sql.CompositeAttribute), null, [string name, SqlTypeDescriptor descriptor, var conversion]) =>
                StructuralComposite.Attribute(name, descriptor, (string?)conversion, call),
            (nameof(Sql.CompositeAttribute), null, [string name, StructuralComposite nested, var conversion]) =>
                nested.Attribute(name, (string?)conversion),
            (nameof(SqlComposite<int>.Construct), StructuralComposite composite, [IField[] fields]) => composite.Construct(fields),
            (nameof(SqlComposite<int>.Constructor), StructuralComposite composite, [IField[] fields]) => composite.Inspect(fields),
            (nameof(SqlComposite<int>.Member), StructuralComposite composite, [var field, SqlCompositeAttribute attribute]) =>
                composite.Member(field, attribute, call),
            _ => throw StructuralComposite.Unknown(call)
        };
    }

    private bool TryReadCompositeColumnType(IOperation input, out StructuralComposite? type)
    {
        type = null;
        if (input is not IPropertyReferenceOperation { Instance: { } source, Property.GetMethod: { } getter } ||
            getter.OriginalDefinition.GetDocumentationCommentId() != "M:Korda.Orm.SqlComposite`1.get_Type" ||
            getter.ContainingAssembly.Identity.GetDisplayName() != typeof(SqlComposite<>).Assembly.FullName) return false;
        type = Read(source, source.Type!) as StructuralComposite ?? throw StructuralComposite.Unknown(source);
        return true;
    }

    private SqlCompositeHierarchy ReadCompositeHierarchy(IOperation input)
    {
        if (input is IConversionOperation { OperatorMethod: null, Operand: ICollectionExpressionOperation collection })
            input = collection;
        var elements = input switch
        {
            IArrayCreationOperation { Initializer: { } initializer } => initializer.ElementValues,
            ICollectionExpressionOperation sequence when sequence.Elements.All(item => item is not ISpreadOperation) => sequence.Elements,
            _ => throw StructuralComposite.Unknown(input)
        };
        var entries = new (SqlCompositeDeclaration Type, SqlCompositeDeclaration? Parent)[elements.Length];
        for (int i = 0; i < entries.Length; i++)
        {
            var element = elements[i];
            if (element is IConversionOperation { OperatorMethod: null, Operand: ITupleOperation } conversion)
                element = conversion.Operand;
            if (element is not ITupleOperation { Elements: [var type, var parent] }) throw StructuralComposite.Unknown(element);
            var declaration = StructuralComposite.GetDeclaration(Read(type, type.Type!), type);
            entries[i] = (declaration, parent.ConstantValue is { HasValue: true, Value: null } ? null :
                StructuralComposite.GetDeclaration(Read(parent, parent.Type!), parent));
        }
        return Sql.CompositeHierarchy(entries);
    }

    internal static bool IsIdentitySnapshot(IOperation argument) =>
        argument is IDelegateCreationOperation { Target: IAnonymousFunctionOperation lambda } &&
        !lambda.Symbol.IsAsync && lambda.Symbol.Parameters is [{ RefKind: RefKind.None } parameter] &&
        lambda.Body.Operations is [IReturnOperation { ReturnedValue: IParameterReferenceOperation value }] &&
        SymbolEqualityComparer.Default.Equals(parameter, value.Parameter) &&
        SymbolEqualityComparer.Default.Equals(parameter.Type, lambda.Symbol.ReturnType);
}
