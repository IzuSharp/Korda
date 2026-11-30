// Adapted from jOOQ 3.21.10 SampleTable and QOM.SampleTable (Apache-2.0).
namespace Korda.Orm;

/// <summary>Sampling algorithm requested by an SQL table reference.</summary>
public enum SampleMethod
{
    /// <summary>Sample each eligible row independently.</summary>
    Bernoulli,
    /// <summary>Sample engine-managed groups of rows.</summary>
    System
}

/// <summary>The declared unit of a table sample size.</summary>
public enum SampleSizeType
{
    /// <summary>An absolute number of rows.</summary>
    Rows,
    /// <summary>A percentage of the source.</summary>
    Percent
}
