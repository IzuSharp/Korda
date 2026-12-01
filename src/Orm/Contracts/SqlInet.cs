using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace Korda.Orm;

/// <summary>A PostgreSQL inet host address and prefix length, including any bits outside the prefix.</summary>
public readonly record struct SqlInet
{
    private readonly UInt128 bits;
    private readonly bool ipv6;

    /// <summary>The prefix length in bits.</summary>
    public byte PrefixLength { get; }

    /// <summary>Gets an independently owned address, preserving its IPv4 or IPv6 family.</summary>
    public IPAddress Address
    {
        get
        {
            Span<byte> bytes = stackalloc byte[16];
            if (ipv6)
            {
                BinaryPrimitives.WriteUInt128BigEndian(bytes, bits);
                return new IPAddress(bytes);
            }
            BinaryPrimitives.WriteUInt32BigEndian(bytes, (uint)bits);
            return new IPAddress(bytes[..4]);
        }
    }

    /// <summary>Captures the complete address and validates its prefix against the address family.</summary>
    public SqlInet(IPAddress address, byte prefixLength)
    {
        ArgumentNullException.ThrowIfNull(address);
        ipv6 = address.AddressFamily == AddressFamily.InterNetworkV6;
        if (ipv6 && address.ScopeId != 0)
            throw Diagnostics.Argument("KORM-TYPE-001", nameof(address), "An inet address cannot carry an IPv6 scope ID.");
        if (prefixLength > (ipv6 ? 128 : 32))
            throw Diagnostics.Range("KORM-TYPE-001", nameof(prefixLength), "The prefix exceeds this address family's width.");
        PrefixLength = prefixLength;
        Span<byte> bytes = stackalloc byte[16];
        address.TryWriteBytes(bytes, out _);
        bits = ipv6 ? BinaryPrimitives.ReadUInt128BigEndian(bytes) : BinaryPrimitives.ReadUInt32BigEndian(bytes);
    }
}
