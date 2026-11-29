namespace Korda.Orm;

/// <summary>A PostgreSQL tuple location, consisting of a block number and an offset within the block.</summary>
/// <param name="BlockNumber">The unsigned 32-bit block number.</param>
/// <param name="OffsetNumber">The unsigned 16-bit offset number.</param>
public readonly record struct SqlTupleId(uint BlockNumber, ushort OffsetNumber);
