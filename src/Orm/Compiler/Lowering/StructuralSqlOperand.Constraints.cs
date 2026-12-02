using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadConstraint(IOperation input, out object? result)
    {
        result = null;
        if (input is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { } binding)
            return false;
        var method = call.TargetMethod;
        bool factory = method.ReturnType.ToDisplayString() is "Korda.Orm.SqlConstraint" or "Korda.Orm.SqlConstraintName" &&
            method.ContainingType.Name is nameof(Sql) or nameof(SqlConstraintName) or nameof(DdlOperations) &&
            method.Name is nameof(Sql.Constraint) or nameof(Sql.PrimaryKey) or nameof(Sql.Unique) or nameof(Sql.Check);
        bool modifier = binding.ResultRuleId == "ddl.constraint-model" &&
            method.ContainingType.Name is nameof(DdlOperations) or nameof(DdlModel) &&
            method.Parameters.FirstOrDefault()?.Type.Name == nameof(SqlConstraint);
        if (!factory && !modifier || binding.ReplayRecipeId != binding.SemanticRecipeId)
            return false;
        int offset = call.Instance is null ? 0 : 1;
        var args = new object?[method.Parameters.Length + offset];
        if (call.Instance is { } instance) args[0] = Read(instance, instance.Type!);
        foreach (var argument in call.Arguments)
            args[offset + argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
        if (factory)
        {
            result = (method.Name, args) switch
            {
                (nameof(Sql.Constraint), []) => Sql.Constraint(),
                (nameof(Sql.Constraint), [string name]) => Sql.Constraint(name),
                (nameof(Sql.Constraint), [SqlName name]) => Sql.Constraint(name),
                (nameof(Sql.Constraint), [SqlName name, SqlConstraint c]) => Sql.Constraint(name, c),
                (nameof(Sql.Check), [Condition value]) => Sql.Check(value),
                (nameof(Sql.Check), [SqlConstraintName owner, Condition value]) => owner.Check(value),
                (nameof(Sql.PrimaryKey), [string[] names]) => Sql.PrimaryKey(names),
                (nameof(Sql.PrimaryKey), [SqlName[] names]) => Sql.PrimaryKey(names),
                (nameof(Sql.PrimaryKey), [IField[] fields]) => Sql.PrimaryKey(fields),
                (nameof(Sql.PrimaryKey), [IEnumerable<IField> fields]) => Sql.PrimaryKey(fields),
                (nameof(Sql.PrimaryKey), [SqlConstraintName owner, string[] names]) => owner.PrimaryKey(names),
                (nameof(Sql.PrimaryKey), [SqlConstraintName owner, SqlName[] names]) => owner.PrimaryKey(names),
                (nameof(Sql.PrimaryKey), [SqlConstraintName owner, IField[] fields]) => owner.PrimaryKey(fields),
                (nameof(Sql.PrimaryKey), [SqlConstraintName owner, IEnumerable<IField> fields]) => owner.PrimaryKey(fields),
                (nameof(Sql.Unique), [string[] names]) => Sql.Unique(names),
                (nameof(Sql.Unique), [SqlName[] names]) => Sql.Unique(names),
                (nameof(Sql.Unique), [IField[] fields]) => Sql.Unique(fields),
                (nameof(Sql.Unique), [IEnumerable<IField> fields]) => Sql.Unique(fields),
                (nameof(Sql.Unique), [SqlConstraintName owner, string[] names]) => owner.Unique(names),
                (nameof(Sql.Unique), [SqlConstraintName owner, SqlName[] names]) => owner.Unique(names),
                (nameof(Sql.Unique), [SqlConstraintName owner, IField[] fields]) => owner.Unique(fields),
                (nameof(Sql.Unique), [SqlConstraintName owner, IEnumerable<IField> fields]) => owner.Unique(fields),
                _ => null
            };
            if (result is null) return false;
        }
        else if (args.Length != 0 && args[0] is SqlConstraint c)
        {
            if (!binding.ReceiverOperations.IsEmpty)
                RecordReceiverOperation(binding, input, ConstraintModelReceiver.Kind(c));
            result = (method.Name, args.AsSpan(1).ToArray()) switch
            {
                (nameof(DdlOperations.Enforced), [bool value]) => c.Enforced(value),
                (nameof(DdlOperations.NotEnforced), []) => c.NotEnforced(),
                (nameof(DdlOperations.Deferrable), [bool value]) => c.Deferrable(value),
                (nameof(DdlModel.GetEnforced), []) => c.GetEnforced(),
                (nameof(DdlModel.WithEnforced), [bool value]) => c.WithEnforced(value),
                (nameof(DdlModel.GetName), []) => c.GetName(),
                (nameof(DdlModel.WithName), [null or SqlName]) => c.WithName((SqlName?)args[1]),
                (nameof(DdlModel.GetCondition), []) => c.GetCondition(),
                (nameof(DdlModel.WithCondition), [Condition value]) => c.WithCondition(value),
                (nameof(DdlModel.GetFields), []) => c.GetFields(),
                (nameof(DdlModel.WithFields), [IEnumerable<SqlKeyColumn> fields]) => c.WithFields(fields),
                (nameof(DdlModel.GetReferencesFields), []) => c.GetReferencesFields(),
                (nameof(DdlModel.WithReferencesFields), [IEnumerable<SqlKeyColumn> fields]) => c.WithReferencesFields(fields),
                (nameof(DdlModel.GetReferencesTable), []) => c.GetReferencesTable(),
                (nameof(DdlModel.WithReferencesTable), [null or Table]) => c.WithReferencesTable((Table?)args[1]),
                (nameof(DdlModel.GetDeleteRule), []) => c.GetDeleteRule(),
                (nameof(DdlModel.GetUpdateRule), []) => c.GetUpdateRule(),
                (nameof(DdlModel.WithDeleteRule), [null or ReferentialAction]) => c.WithDeleteRule((ReferentialAction?)args[1]),
                (nameof(DdlModel.WithUpdateRule), [null or ReferentialAction]) => c.WithUpdateRule((ReferentialAction?)args[1]),
                _ => throw new Unproved(input, "ORMPC004", "The constraint operands must have their declared SQL types.")
            };
        }
        else return false;
        recipes.Add(binding.ReplayRecipeId!);
        return true;
    }
}
