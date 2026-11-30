namespace Korda.Orm;

/// <summary>Binds frozen values to an already-rendered SQL layout.</summary>
public static class TemplateBindingExtensions
{
    /// <summary>Validates all used slots and creates an independently consumable invocation.</summary>
    public static BoundCommand<TRow> Bind<TRow>(this RenderedTemplate<TRow> template, ParameterValues values) =>
        new(template, values);
}
