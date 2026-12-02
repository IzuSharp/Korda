using D = Korda.Orm.Ddl;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial record StructuralDdlBuilder
{
    private static object? Model<V, O>(DdlBuilder<V, O> builder, string method, object?[] args) =>
        (method, builder, args) switch
        {
            (nameof(DdlModel.GetIfExists), DdlBuilder<D.Alter, O> alter, []) => alter.GetIfExists(),
            (nameof(DdlModel.GetIfExists), DdlBuilder<D.Drop, O> drop, []) => drop.GetIfExists(),
            (nameof(DdlModel.WithIfExists), DdlBuilder<D.Alter, O> alter, [bool enabled]) => Bind(alter.WithIfExists(enabled)),
            (nameof(DdlModel.WithIfExists), DdlBuilder<D.Drop, O> drop, [bool enabled]) => Bind(drop.WithIfExists(enabled)),
            (nameof(DdlModel.GetIfNotExists), DdlBuilder<D.Create, O> create, []) => create.GetIfNotExists(),
            (nameof(DdlModel.WithIfNotExists), DdlBuilder<D.Create, O> create, [bool enabled]) => Bind(create.WithIfNotExists(enabled)),
            (nameof(DdlModel.GetDatabase), DdlBuilder<V, D.Database> database, []) => database.GetDatabase(),
            (nameof(DdlModel.WithDatabase), DdlBuilder<V, D.Database> database, [SqlName name]) => Bind(database.WithDatabase(name)),
            (nameof(DdlModel.GetSchema), DdlBuilder<V, D.Schema> schema, []) => schema.GetSchema(),
            (nameof(DdlModel.WithSchema), DdlBuilder<V, D.Schema> schema, [SqlName name]) => Bind(schema.WithSchema(name)),
            (nameof(DdlModel.GetDomain), DdlBuilder<V, D.Domain> domain, []) => domain.GetDomain(),
            (nameof(DdlModel.WithDomain), DdlBuilder<V, D.Domain> domain, [SqlDomainDeclaration value]) => Bind(domain.WithDomain(value)),
            (nameof(DdlModel.GetIndex), DdlBuilder<V, D.Index> index, []) => index.GetIndex(),
            (nameof(DdlModel.WithIndex), DdlBuilder<V, D.Index> index, [SqlIndex or null]) => Bind(index.WithIndex((SqlIndex?)args[0])),
            (nameof(DdlModel.GetView), DdlBuilder<V, D.View> view, []) => view.GetView(),
            (nameof(DdlModel.GetView), DdlBuilder<V, D.MaterializedView> view, []) => view.GetView(),
            (nameof(DdlModel.WithView), DdlBuilder<V, D.View> view, [Table table]) => Bind(view.WithView(table)),
            (nameof(DdlModel.WithView), DdlBuilder<V, D.MaterializedView> view, [Table table]) => Bind(view.WithView(table)),
            (nameof(DdlModel.GetMaterialized), DdlBuilder<V, D.View> view, []) => view.GetMaterialized(),
            (nameof(DdlModel.GetMaterialized), DdlBuilder<V, D.MaterializedView> view, []) => view.GetMaterialized(),
            (nameof(DdlModel.WithMaterialized), DdlBuilder<V, D.View> view, [bool enabled]) => Bind(view.WithMaterialized(enabled)),
            (nameof(DdlModel.WithMaterialized), DdlBuilder<V, D.MaterializedView> view, [bool enabled]) => Bind(view.WithMaterialized(enabled)),
            (nameof(DdlModel.GetPrivileges), DdlBuilder<V, D.PrivilegeTarget> target, []) => target.GetPrivileges(),
            (nameof(DdlModel.WithPrivileges), DdlBuilder<V, D.PrivilegeTarget> target, [IEnumerable<SqlPrivilege> privileges]) => Bind(target.WithPrivileges(privileges)),
            (nameof(DdlModel.GetOn), DdlBuilder<V, D.PrivilegeTarget> target, []) => target.GetOn(),
            (nameof(DdlModel.WithOn), DdlBuilder<V, D.PrivilegeTarget> target, [Table or null]) => Bind(target.WithOn((Table?)args[0])),
            (nameof(DdlModel.GetSequence), DdlBuilder<V, D.Sequence> sequence, [SqlTypeDescriptor type]) => ReadSequence(sequence, type),
            (nameof(DdlModel.WithSequence), DdlBuilder<V, D.Sequence> sequence, [ISqlSequenceDeclaration target]) => ReplaceSequence(sequence, target),
            _ => throw new ArgumentException("The operands do not belong to the declared DDL model method.")
        };
}
