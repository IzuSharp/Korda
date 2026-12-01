using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal abstract partial class StructuralComposite
{
    internal abstract class Path
    {
        internal abstract SqlCompositePath Value { get; }
        internal abstract IField Field { get; }
        internal abstract SqlCompositeQualifier AsQualifier(SqlCompositeDeclaration declaration, IOperation at);
        internal abstract Path Member(SqlCompositeDeclaration declaration, SqlCompositeAttribute attribute, IOperation at);

        internal static SqlCompositePath Unwrap(object? source, IOperation at) => source switch
        {
            Path path => path.Value,
            SqlCompositePath path => path,
            _ => throw Unknown(at)
        };
    }

    private sealed class PathOf<T>(SqlCompositePath<T> path) : Path
    {
        internal override SqlCompositePath Value => path;
        internal override IField Field => path.Field;
        internal override SqlCompositeQualifier AsQualifier(SqlCompositeDeclaration declaration, IOperation at) =>
            declaration is SqlComposite<T> type ? path.AsQualifier(type) : throw Unknown(at);

        internal override Path Member(SqlCompositeDeclaration declaration, SqlCompositeAttribute attribute, IOperation at)
        {
            if (declaration is not SqlComposite<T> type) throw Unknown(at);
            Path Read<TMember>(SqlCompositeAttribute<TMember> member) => new PathOf<TMember>(path.Member(type, member));
            return attribute switch
            {
                SqlCompositeAttribute<int> member => Read(member),
                SqlCompositeAttribute<int?> member => Read(member),
                SqlCompositeAttribute<long> member => Read(member),
                SqlCompositeAttribute<long?> member => Read(member),
                SqlCompositeAttribute<string> member => Read(member),
                SqlCompositeAttribute<(int, string)> member => Read(member),
                _ => throw Unknown(at)
            };
        }
    }
}
