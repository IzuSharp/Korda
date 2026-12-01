using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool readingLocatorDeclaration;

    private Table? ReadLocatorDeclaration(ILocalReferenceOperation local)
    {
        if (NameInspectionLiteral.UnchangedLocalInitializer(local) is not IInvocationOperation declaration ||
            !IsColumnDeclaration(declaration) && matcher.Match(declaration.TargetMethod).Binding?.ResultRuleId != "relation.physical-locator")
            return null;
        // The initializer stays in the caller. Reconstruct its shape with stable private table identities
        // and capture only the already-evaluated local when replaying the query.
        var initializer = new StructuralSqlOperand(matcher, ImmutableArray.CreateBuilder<string>()) { readingLocatorDeclaration = true };
        return initializer.Read(declaration, declaration.Type!) as Table;
    }

    private static bool IsColumnDeclaration(IInvocationOperation call) => call.TargetMethod.ContainingAssembly.Name == "Korda.Orm.Contracts" &&
        call.TargetMethod.OriginalDefinition.GetDocumentationCommentId() == "M:Korda.Orm.Table.WithColumns(Korda.Orm.IField[])";

    private bool DeclaresPostgresOid(IOperation value)
    {
        if (readingLocatorDeclaration && value is ILocalReferenceOperation local && NameInspectionLiteral.UnchangedLocalInitializer(local) is { } source)
            value = source;
        if (value is not IInvocationOperation { Arguments: [var argument] } factory ||
            Creation(argument.Value) is not { Initializer: null } descriptor ||
            factory.TargetMethod.OriginalDefinition.GetDocumentationCommentId() != "M:Korda.Orm.SqlTypes.Define``1(Korda.Orm.SqlTypeDescriptor)" ||
            factory.TargetMethod.ContainingAssembly.Identity.GetDisplayName() != typeof(SqlTypes).Assembly.FullName ||
            factory.TargetMethod.TypeArguments is not [{ SpecialType: SpecialType.System_UInt32 }] ||
            descriptor.Constructor?.GetDocumentationCommentId() != "M:Korda.Orm.SqlTypeDescriptor.#ctor(Korda.Orm.SqlTypeId,System.Type,Korda.Orm.SqlNullability,Korda.Orm.TypeFacets)") return false;
        var fields = descriptor.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
        return fields.Length == 4 &&
            Creation(fields[0].Value) is { Initializer: null, Arguments: [{ Value.ConstantValue: { HasValue: true, Value: "postgresql.oid" } }] } &&
            fields[1].Value is ITypeOfOperation { TypeOperand.SpecialType: SpecialType.System_UInt32 } &&
            fields[2].Value.ConstantValue is { HasValue: true, Value: (int)SqlNullability.NonNull } &&
            Creation(fields[3].Value) is { Initializer: null } facets && facets.Arguments.All(a => a.ArgumentKind == ArgumentKind.DefaultValue);

        static IObjectCreationOperation? Creation(IOperation operation) =>
            operation is IConversionOperation { IsImplicit: true, OperatorMethod: null, Operand: IObjectCreationOperation inner } conversion &&
            SymbolEqualityComparer.Default.Equals(conversion.Type, inner.Type) ? inner : operation as IObjectCreationOperation;
    }

    private bool TryReadLocator(IOperation value, out object? result)
    {
        result = null;
        if (value is not IInvocationOperation call) return false;
        if (IsColumnDeclaration(call) && call.Instance is { } instance && call.Arguments is [var list] &&
            Read(instance, instance.Type!) is Table physical && Read(list.Value, list.Parameter!.Type) is IField[] columns)
        {
            result = physical.WithColumns(columns);
            return true;
        }
        if (call.TargetMethod.ContainingType.Name != nameof(PhysicalRowLocators)) return false;
        var binding = matcher.Match(call.TargetMethod).Binding;
        if (binding?.ResultRuleId != "relation.physical-locator" || binding.ReplayRecipeId != binding.SemanticRecipeId ||
            binding.ReplayRecipeId != "Korda.Orm.PhysicalRowLocators." + call.TargetMethod.Name) return false;
        var operands = new object?[call.Arguments.Length];
        foreach (var argument in call.Arguments) operands[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
        result = (call.TargetMethod.Name, operands) switch
        {
            (nameof(PhysicalRowLocators.WithPostgresHeap), [Table t]) => t.WithPostgresHeap(),
            (nameof(PhysicalRowLocators.WithSqliteRowId), [Table t, bool present]) => t.WithSqliteRowId(present),
            (nameof(PhysicalRowLocators.PostgresOid), [Table t]) => PhysicalRowLocators.PostgresOid(t),
            (nameof(PhysicalRowLocators.SqliteRowId), [Table t]) => PhysicalRowLocators.SqliteRowId(t),
            (nameof(PhysicalRowLocators.RowId), [Table t, SqlTypeDescriptor type]) when type.ClrType == typeof(long) =>
                t.RowId(SqlTypes.Define(type, SqlTypes.Int64)),
            (nameof(PhysicalRowLocators.RowId), [Table t, SqlTypeDescriptor type]) when type.ClrType == typeof(SqlTupleId) =>
                t.RowId(SqlTypes.Define(type, SqlTypes.TupleId)),
            (nameof(PhysicalRowLocators.PostgresTupleId), [Table t, SqlTypeDescriptor type, string conversion]) when type.ClrType == typeof(SqlTupleId) =>
                t.PostgresTupleId(SqlTypes.Define(type, SqlTypes.TupleId), conversion),
            (nameof(PhysicalRowLocators.PostgresTupleId), [Table t, SqlTypeDescriptor type, string conversion]) when type.ClrType == typeof(byte[]) =>
                t.PostgresTupleId(SqlTypes.Define(type, SqlTypes.Binary), conversion),
            (nameof(PhysicalRowLocators.GetRowIdTable), [Field<long> f]) => f.GetRowIdTable(),
            (nameof(PhysicalRowLocators.GetRowIdTable), [Field<SqlTupleId> f]) => f.GetRowIdTable(),
            (nameof(PhysicalRowLocators.GetRowIdTable), [Field<byte[]> f]) => f.GetRowIdTable(),
            (nameof(PhysicalRowLocators.WithRowIdTable), [Field<long> f, Table t]) => f.WithRowIdTable(t),
            (nameof(PhysicalRowLocators.WithPostgresRowIdTable), [Field<SqlTupleId> f, Table t]) => f.WithPostgresRowIdTable(t),
            (nameof(PhysicalRowLocators.WithPostgresRowIdTable), [Field<byte[]> f, Table t]) => f.WithPostgresRowIdTable(t),
            _ => throw new Unproved(value, "ORMPC004", "The locator requires a closed physical table, SQL type and conversion.")
        };
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        return true;
    }
}
