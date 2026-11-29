using System.Collections.Immutable;

namespace Korda.Orm;

public static class SqlTemplates
{
    public static RenderedTemplate<T> FromCompiled<T>(TemplateId id, string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters, ImmutableArray<ListParameterShape> listParameters,
        ResultShape result, string semanticVersion) => throw null!;
    public static RenderedMutationTemplate FromCompiledCommand(TemplateId id, string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters, ImmutableArray<ListParameterShape> listParameters,
        string semanticVersion) => throw null!;
    public static RenderedTemplate<T> Declare<T>(string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters, ResultShape result) => throw null!;
    public static RenderedTemplate<T> Declare<T>(string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters, ImmutableArray<ListParameterShape> listParameters,
        ResultShape result) => throw null!;
    public static RenderedMutationTemplate DeclareMutation(string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters) => throw null!;
    public static RenderedMutationTemplate DeclareMutation(string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters, ImmutableArray<ListParameterShape> listParameters) => throw null!;
}
