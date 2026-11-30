using System.Collections.Immutable;

namespace Korda.Orm.Execution;

/// <summary>The frozen arguments and ordered physical occurrences of a validated command.</summary>
public sealed record BoundArguments(TemplateId TemplateId, ImmutableArray<ParameterOccurrence> Occurrences,
    ParameterValues Values);
