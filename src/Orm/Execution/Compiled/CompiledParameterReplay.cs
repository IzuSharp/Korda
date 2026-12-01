using System.ComponentModel;

namespace Korda.Orm.Execution;

/// <summary>Reconstructs a declared parameter from the snapshot held by a generated execution plan.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class CompiledParameterReplay
{
    /// <summary>Restores the declaration's original codec without invoking the value snapshot policy again.</summary>
    public static Field<T> FromCaptured<T>(PostgresTypeDeclaration<T> declaration, in CapturedParameter<T> value) =>
        Compilation.CompiledSqlValues.FromCaptured(declaration, in value);
}
