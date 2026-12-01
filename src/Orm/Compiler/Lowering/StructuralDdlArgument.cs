using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed class StructuralDdlArgument(KnownMethodMatcher matcher, ImmutableArray<string>.Builder recipes)
{
    internal List<IInvocationOperation> Tables { get; } = [];

    private sealed class Unproved(IOperation input, string code, string detail) : Exception(detail)
    {
        internal ScalarProblem Problem { get; } = new(input, code, detail);
    }

    internal bool TryRead(IArgumentOperation argument, out object? value, out ScalarProblem? problem)
    {
        try
        {
            value = Read(argument.Value, argument.Parameter!.Type);
            if (value is null && argument.Parameter.NullableAnnotation != NullableAnnotation.Annotated)
                throw new Unproved(argument.Value, "ORMPC008", "The DDL argument must be non-null.");
            problem = null;
            return true;
        }
        catch (Unproved failure) { problem = failure.Problem; }
        catch (Exception error) when (error is KordaOrmException or ArgumentException)
        {
            problem = new(argument.Value, "ORMPC008", error.Message);
        }
        value = null;
        return false;
    }

    private object? Read(IOperation input, ITypeSymbol type)
    {
        if (input.ConstantValue is { HasValue: true } constant)
        {
            if (constant.Value is null) return null;
            if (type.SpecialType is SpecialType.System_String or SpecialType.System_Int64 or SpecialType.System_Boolean)
                return constant.Value;
            if (type.TypeKind == TypeKind.Enum && type.ContainingAssembly.Name == "Korda.Orm.Language" && constant.Value is int number)
            {
                return type.ToDisplayString() switch
                {
                    "Korda.Orm.SqlPrivilege" when Enum.IsDefined((SqlPrivilege)number) => (SqlPrivilege)number,
                    "Korda.Orm.SqlDependencyMode" when Enum.IsDefined((SqlDependencyMode)number) => (SqlDependencyMode)number,
                    _ => throw new Unproved(input, "ORMPC008", "Invalid structural DDL enum value.")
                };
            }
        }
        if (type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString() == "Korda.Orm.SqlName")
        {
            var bindings = ImmutableArray.CreateBuilder<MethodBinding>();
            var name = NameInspectionLiteral.ReadIdentifier(input, matcher, bindings, out var reason)
                ?? throw new Unproved(input, reason, "The DDL name requires a structural identifier.");
            recipes.AddRange(bindings.Select(b => b.ReplayRecipeId!));
            return name;
        }
        if (type is IArrayTypeSymbol { Rank: 1 } array)
            return ReadArray(input, array.ElementType, enumerable: false);
        if (type is INamedTypeSymbol { TypeArguments: [var element], OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T })
        {
            if (input is IConversionOperation { OperatorMethod: null, Operand.Type: IArrayTypeSymbol, Conversion.IsReference: true } cast)
                input = cast.Operand;
            return ReadArray(input, element, enumerable: true);
        }
        if (type.ToDisplayString() == "Korda.Orm.SqlTypeDescriptor" && input is IPropertyReferenceOperation
            { Property.Name: nameof(SqlType<int>.Descriptor), Instance: { } instance } property &&
            property.Property.ContainingType.OriginalDefinition.ToDisplayString() == "Korda.Orm.SqlType<T>" &&
            property.Property.ContainingAssembly.Name == "Korda.Orm.Contracts")
            return Read(instance, instance.Type!);
        if (type is INamedTypeSymbol { OriginalDefinition.Name: "SqlType" } && type.ContainingAssembly.Name == "Korda.Orm.Contracts")
        {
            var bindings = ImmutableArray.CreateBuilder<MethodBinding>();
            var descriptor = TypeInspectionLiteral.Descriptor(input, matcher, bindings, out var diagnostic)
                ?? throw new Unproved(input, diagnostic ?? "ORMPC004", "The DDL SQL type requires a known descriptor.");
            recipes.AddRange(bindings.Select(b => b.ReplayRecipeId!));
            return descriptor;
        }
        if (input is IInvocationOperation sql && matcher.Match(sql.TargetMethod).Binding is { } operation &&
            operation.ReplayRecipeId == "Korda.Orm.Sql." + sql.TargetMethod.Name)
        {
            if (sql.Arguments.IsEmpty && operation.OperationId is "atom.a02.zero" or "atom.a02.one" or "atom.a02.two")
            {
                recipes.Add(operation.ReplayRecipeId);
                return operation.OperationId == "atom.a02.one" ? Sql.One() : operation.OperationId == "atom.a02.two" ? Sql.Two() : Sql.Zero();
            }
            if (sql.TargetMethod.Name == nameof(Sql.Select) && sql.Arguments.Length is 1 or 2)
            {
                var fields = sql.Arguments.OrderBy(a => a.Parameter!.Ordinal)
                    .Select(a => Read(a.Value, a.Parameter!.Type)).ToArray();
                IStatementPart? query = fields switch
                {
                    [Field<int> first] => Sql.Select(first),
                    [Field<int> first, Field<int> second] => Sql.Select(first, second),
                    _ => null
                };
                if (query is not null)
                {
                    recipes.Add(operation.ReplayRecipeId);
                    return query;
                }
            }
        }
        if (input is IInvocationOperation condition && condition.Arguments.IsEmpty &&
            matcher.Match(condition.TargetMethod).Binding is { } truth && truth.ReplayRecipeId == "Korda.Orm.Sql." + condition.TargetMethod.Name &&
            truth.OperationId is "atom.a04.true" or "atom.a04.false" or "atom.a04.unknown")
        {
            recipes.Add(truth.ReplayRecipeId);
            return truth.OperationId switch
            {
                "atom.a04.true" => Sql.True(),
                "atom.a04.false" => Sql.False(),
                _ => Sql.Unknown()
            };
        }
        if (input is IInvocationOperation call && matcher.Match(call.TargetMethod).Binding is { } binding &&
            binding.ResultRuleId is "ddl.declaration" or "metadata.named-declaration" or "metadata.column-declaration" &&
            binding.ReplayRecipeId == binding.SemanticRecipeId &&
            binding.ReplayRecipeId == call.TargetMethod.ContainingType.ToDisplayString() + "." + call.TargetMethod.Name)
        {
            var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal)
                .Select(a => Read(a.Value, a.Parameter!.Type)).ToArray();
            var result = Declaration(binding, args);
            if (result is not null)
            {
                if (result is Table) Tables.Add(call);
                recipes.Add(binding.ReplayRecipeId);
                return result;
            }
        }
        throw new Unproved(input, "ORMPC004", "DDL requires a closed structural declaration.");
    }

    private object ReadArray(IOperation input, ITypeSymbol element, bool enumerable)
    {
        var source = input switch
        {
            IArrayCreationOperation { Initializer: { } initializer } => initializer.ElementValues,
            ICollectionExpressionOperation collection => collection.Elements,
            _ => throw new Unproved(input, "ORMPC004", "The DDL collection must have explicit, ordered elements.")
        };
        var values = source.Select(item => Read(item, element));
        object Materialize<T>()
        {
            var items = values.Cast<T>().ToArray();
            return enumerable ? Array.AsReadOnly(items) : items;
        }
        return element.ToDisplayString() switch
        {
            "string" => Materialize<string>(),
            "Korda.Orm.SqlName" => Materialize<SqlName>(),
            "Korda.Orm.Table" => Materialize<Table>(),
            "Korda.Orm.SqlTypeDescriptor" => Materialize<SqlTypeDescriptor>(),
            "Korda.Orm.SqlPrivilege" => Materialize<SqlPrivilege>(),
            "Korda.Orm.SqlConstraint" => Materialize<SqlConstraint>(),
            "Korda.Orm.SqlColumnDefinition" => Materialize<SqlColumnDefinition>(),
            _ => throw new Unproved(input, "ORMPC004", "The DDL collection has no structural element recipe.")
        };
    }

    private static object? Declaration(MethodBinding binding, object?[] args) => (binding.ReplayRecipeId, args) switch
    {
        ("Korda.Orm.Sql.NamedTable", [SqlName name, string comment]) => Sql.NamedTable(name, comment),
        ("Korda.Orm.Sql.NamedTable", [SqlName name, null]) => Sql.NamedTable(name),
        ("Korda.Orm.Sql.Column", [SqlName name, SqlTypeDescriptor type]) => Sql.DeclareColumn(name, type),
        ("Korda.Orm.Sql.Comment", [string text]) => Sql.Comment(text),
        ("Korda.Orm.Sql.Privilege", [string keyword]) => Sql.Privilege(keyword),
        ("Korda.Orm.Sql.Index", [SqlName name]) => Sql.Index(name),
        ("Korda.Orm.Sql.User", [SqlName name]) => Sql.User(name),
        ("Korda.Orm.Sql.User", [string name]) => Sql.User(name),
        ("Korda.Orm.Sql.Role", [SqlName name]) => Sql.Role(name),
        ("Korda.Orm.Sql.Role", [string name]) => Sql.Role(name),
        ("Korda.Orm.Sql.PrimaryKey", [SqlName[] names]) => Sql.PrimaryKey(names),
        ("Korda.Orm.Sql.PrimaryKey", [string[] names]) => Sql.PrimaryKey(names),
        ("Korda.Orm.Sql.Unique", [SqlName[] names]) => Sql.Unique(names),
        ("Korda.Orm.Sql.Unique", [string[] names]) => Sql.Unique(names),
        ("Korda.Orm.Sql.Check", [Condition condition]) => Sql.Check(condition),
        ("Korda.Orm.Sql.Constraint", [SqlName name, SqlConstraint constraint]) => Sql.Constraint(name, constraint),
        _ => null
    };
}
