using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal abstract partial class StructuralComposite
{
    internal abstract SqlCompositeDeclaration Declaration { get; }
    internal abstract SqlCompositeAttribute Attribute(string name, string? conversion);
    internal abstract IField Column(Table table, string name);
    internal abstract Path BindPath(TableLike table, object? column, IOperation at);
    internal abstract IField Construct(IField[] fields);
    internal abstract Constructor Inspect(IField[] fields);
    internal abstract IField Member(object? source, SqlCompositeAttribute attribute, IOperation at);

    internal sealed record Constructor(SqlCompositeDeclaration Declaration, ImmutableArray<IField> Arguments, IField Field);

    internal static StructuralComposite Create(ITypeSymbol carrier, SqlName name, bool synthetic,
        SqlCompositeAttribute[] attributes, IOperation at) => carrier.SpecialType switch
    {
        SpecialType.System_Int32 => Create<int>(name, synthetic, attributes),
        SpecialType.System_Int64 => Create<long>(name, synthetic, attributes),
        SpecialType.System_String => Create<string>(name, synthetic, attributes),
        _ when carrier is INamedTypeSymbol { IsTupleType: true, TupleElements: [var n, var s] } &&
            n.Type.SpecialType == SpecialType.System_Int32 && s.Type.SpecialType == SpecialType.System_String =>
                Create<(int, string)>(name, synthetic, attributes),
        _ => throw Unknown(at)
    };

    private static StructuralComposite Create<T>(SqlName name, bool synthetic, SqlCompositeAttribute[] attributes) =>
        new DeclarationOf<T>(Sql.Composite<T>(name, static value => value, synthetic, attributes));

    internal static SqlCompositeAttribute Attribute(string name, SqlTypeDescriptor type, string? conversion, IOperation at)
    {
        if (type == SqlTypes.Int32.Descriptor) return Sql.CompositeAttribute(name, SqlTypes.Int32, conversion);
        if (type == SqlTypes.NullableInt32.Descriptor) return Sql.CompositeAttribute(name, SqlTypes.NullableInt32, conversion);
        if (type == SqlTypes.Int64.Descriptor) return Sql.CompositeAttribute(name, SqlTypes.Int64, conversion);
        if (type == SqlTypes.NullableInt64.Descriptor) return Sql.CompositeAttribute(name, SqlTypes.NullableInt64, conversion);
        if (type == SqlTypes.Text.Descriptor) return Sql.CompositeAttribute(name, SqlTypes.Text, conversion);
        if (type == SqlTypes.NullableText.Descriptor) return Sql.CompositeAttribute(name, SqlTypes.NullableText, conversion);
        throw Unknown(at);
    }

    internal static SqlCompositeDeclaration GetDeclaration(object? input, IOperation at) => input switch
    {
        StructuralComposite composite => composite.Declaration,
        SqlCompositeDeclaration declaration => declaration,
        _ => throw Unknown(at)
    };

    internal static StructuralSqlOperand.Unproved Unknown(IOperation at) =>
        new(at, "ORMPC004", "The composite requires a known carrier, an identity snapshot and closed declared attributes.");

    private sealed class DeclarationOf<T>(SqlComposite<T> type) : StructuralComposite
    {
        internal override SqlCompositeDeclaration Declaration => type;
        internal override SqlCompositeAttribute Attribute(string name, string? conversion) => Sql.CompositeAttribute(name, type.Type, conversion);
        internal override IField Column(Table table, string name) => table.Column(name, type.Type);
        internal override Path BindPath(TableLike table, object? column, IOperation at) =>
            column is Field<T> field ? new PathOf<T>(Sql.CompositePath(type, table, field)) : throw Unknown(at);
        internal override IField Construct(IField[] fields) => type.Construct(fields);
        internal override Constructor Inspect(IField[] fields)
        {
            var constructor = type.Constructor(fields);
            return new(constructor.Declaration, constructor.Arguments, constructor.Field);
        }
        internal override IField Member(object? source, SqlCompositeAttribute attribute, IOperation at)
        {
            if (source is not Field<T> field) throw Unknown(at);
            return attribute switch
            {
                SqlCompositeAttribute<int> a => type.Member(field, a),
                SqlCompositeAttribute<int?> a => type.Member(field, a),
                SqlCompositeAttribute<long> a => type.Member(field, a),
                SqlCompositeAttribute<long?> a => type.Member(field, a),
                SqlCompositeAttribute<string> a => type.Member(field, a),
                SqlCompositeAttribute<(int, string)> a => type.Member(field, a),
                _ => throw Unknown(at)
            };
        }
    }
}
