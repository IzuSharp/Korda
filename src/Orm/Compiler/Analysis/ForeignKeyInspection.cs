using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    internal static SqlConstraint? ReadForeignKey(IInvocationOperation expression, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        try { return Declaration(expression, matcher, bindings) as SqlConstraint; }
        catch (UnprovenOperand) { return null; }
    }

    private static object DeclaredForeignKey(IInvocationOperation call, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        var method = call.TargetMethod;
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        object result = method.Name switch
        {
            nameof(Sql.Constraint) when args.Length == 2 => Sql.Constraint(Identifier(args[0]), Known<SqlConstraint>(args[1])),
            nameof(Sql.Constraint) when args.Length == 1 => Sql.Constraint(Identifier(args[0])),
            nameof(Sql.Constraint) => Sql.Constraint(),
            nameof(Sql.ForeignKey) => ForeignKey(),
            nameof(DdlOperations.References) => References(),
            nameof(SqlConstraintMetadata.GetInverseKey) => Known<SqlConstraintMetadata>(call.Instance!).GetInverseKey(),
            nameof(JoinOperations.Inverse) => Known<SqlConstraint>(args[0]).Inverse(),
            _ => ReferentialRule()
        };
        bindings.Add(binding);
        return result;

        T Known<T>(IOperation value) where T : class => Declaration(value, matcher, bindings) as T ?? throw new UnprovenOperand();
        SqlName Identifier(IOperation value) => value.Type?.SpecialType == SpecialType.System_String ? Sql.Name(Text(value)) :
            Name(value, matcher, bindings) ?? throw new UnprovenOperand();
        IField Field(IOperation value) => ClosedField(value, matcher, bindings);

        SqlConstraint ForeignKey()
        {
            int first = method.IsExtensionMethod ? 1 : 0;
            var name = call.Instance is { } owner ? Known<SqlConstraintName>(owner) :
                first == 0 ? Sql.Constraint() : Known<SqlConstraintName>(args[0]);
            if (method.IsGenericMethod)
                return name.ForeignKey((IEnumerable<IField>)args.Skip(first).Select(Field).ToArray());
            var list = args[first];
            var element = Element(method.Parameters[first].Type);
            return element == "string" ? name.ForeignKey(Elements(list, "string").Select(Text).ToArray()) :
                element == "Korda.Orm.SqlName" ? name.ForeignKey(Elements(list, element).Select(Identifier).ToArray()) :
                element == "Korda.Orm.IField" ? name.ForeignKey((IEnumerable<IField>)Elements(list, element).Select(Field).ToArray()) :
                throw new UnprovenOperand();
        }

        SqlConstraint References()
        {
            var key = Known<SqlConstraint>(args[0]);
            var target = args[1];
            if (method.Parameters[1].Type.Name == nameof(Table))
            {
                var table = Known<Table>(target);
                if (args.Length == 2) return key.References(table);
                var columns = method.Parameters[2].Type.Name == "Field" ? args.Skip(2).Select(Field) :
                    Elements(args[2], "Korda.Orm.IField").Select(Field);
                return key.References(table, (IEnumerable<IField>)columns.ToArray());
            }
            var tableName = Identifier(target);
            if (args.Length == 2) return key.References(tableName);
            var element = Element(method.Parameters[2].Type);
            var names = Elements(args[2], element).Select(Identifier).ToArray();
            // The typed name overload assigns an empty column array to the implicit primary key.
            return names.Length == 0 && method.IsGenericMethod ? key.References(tableName) : key.References(tableName, names);
        }

        SqlConstraint ReferentialRule()
        {
            var key = Known<SqlConstraint>(args[0]);
            var action = args.Length == 2 && args[1].ConstantValue is { HasValue: true, Value: int value } ? (ReferentialAction)value :
                method.Name switch
                {
                    nameof(DdlOperations.OnDeleteNoAction) or nameof(DdlOperations.OnUpdateNoAction) => ReferentialAction.NoAction,
                    nameof(DdlOperations.OnDeleteRestrict) or nameof(DdlOperations.OnUpdateRestrict) => ReferentialAction.Restrict,
                    nameof(DdlOperations.OnDeleteCascade) or nameof(DdlOperations.OnUpdateCascade) => ReferentialAction.Cascade,
                    nameof(DdlOperations.OnDeleteSetDefault) or nameof(DdlOperations.OnUpdateSetDefault) => ReferentialAction.SetDefault,
                    nameof(DdlOperations.OnDeleteSetNull) or nameof(DdlOperations.OnUpdateSetNull) => ReferentialAction.SetNull,
                    _ => throw new UnprovenOperand()
                };
            return method.Name.StartsWith("OnUpdate", StringComparison.Ordinal) ? key.OnUpdate(action) : key.OnDelete(action);
        }

        static string Element(ITypeSymbol type) => type switch
        {
            IArrayTypeSymbol a => a.ElementType.ToDisplayString(),
            INamedTypeSymbol { TypeArguments: [var item] } => item.ToDisplayString(),
            _ => throw new UnprovenOperand()
        };
    }
}
