namespace Korda.Orm.Execution;

/// <summary>Validates captured arguments using only their declared use-site constraints.</summary>
public delegate void CompiledArgumentValidator<TArgs>(in TArgs args) where TArgs : struct;
