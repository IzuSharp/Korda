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
        if (RecordResult(operand, matcher, bindings) is { } recordResult) return recordResult;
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
                ImmutableArray<Cte> definitions => ItemOrLength(definitions),
                ImmutableArray<IField> fields => ItemOrLength(fields),
                _ => null
            };
        }
        if (method is null || matcher.Match(method).Binding is not { } binding) return null;
        if (binding.ResultRuleId == "metadata.column-declaration" && call is not null)
            return ColumnDeclaration(call, binding, matcher, bindings);
        if (binding.ResultRuleId == "metadata.record-shape")
            return RecordShape(operand, binding, matcher, bindings);
        if (binding.ResultRuleId == "metadata.cte-definition" && property?.Instance is { } clause)
        {
            if (Declaration(clause, matcher, bindings) is not WithClause<DynamicRecord> prefix) throw new UnprovenOperand();
            bindings.Add(binding);
            return prefix.Definition;
        }
        if (binding.ResultRuleId is "metadata.cte-declaration" or "metadata.cte-prefix" or "metadata.cte-list" && call is not null)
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
                nameof(Sql.Domain) => Sql.Domain(Identifier(args[0])),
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
                (SqlCatalog catalog, nameof(SqlCatalog.WithSchemas)) => catalog.WithSchemas(
                    Elements(args[0], "Korda.Orm.SqlSchema").Select(Require<SqlSchema>).ToArray()),
                (SqlCatalog catalog, nameof(SqlCatalog.GetSchema)) => method.Parameters[0].Type.SpecialType == SpecialType.System_String
                    ? catalog.GetSchema(Text(args[0])) : catalog.GetSchema(Identifier(args[0])),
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
