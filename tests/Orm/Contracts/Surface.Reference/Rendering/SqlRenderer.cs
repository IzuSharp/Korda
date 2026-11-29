namespace Korda.Orm;

public static class SqlRenderer
{
    public static RenderedTemplate<T> Render<T>(Query<T> query, SqlProfile profile, RenderShape? shape = null) => throw null!;
    public static BoundCommand<T> RenderAndBind<T>(Query<T> query, SqlProfile profile, ParameterValues? explicitValues = null) => throw null!;
    public static RenderedMutationTemplate Render(Mutation command, SqlProfile profile, RenderShape? shape = null) => throw null!;
    public static BoundMutation RenderAndBind(Mutation command, SqlProfile profile, ParameterValues? explicitValues = null) => throw null!;
    public static RenderedTemplate<T> Render<T>(ReturningMutation<T> command, SqlProfile profile, RenderShape? shape = null) => throw null!;
    public static BoundCommand<T> RenderAndBind<T>(ReturningMutation<T> command, SqlProfile profile, ParameterValues? explicitValues = null) => throw null!;
    public static RenderedMutationTemplate Render(DdlCommand command, SqlProfile profile, RenderShape? shape = null) => throw null!;
    public static BoundMutation RenderAndBind(DdlCommand command, SqlProfile profile, ParameterValues? explicitValues = null) => throw null!;
}

public static class TemplateBindingExtensions
{
    public static BoundCommand<T> Bind<T>(this RenderedTemplate<T> template, ParameterValues values) => throw null!;
}
