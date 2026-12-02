using System.Net;
using Korda.Orm;
using Korda.Orm.Execution;

internal static class OptionalNetworkChecks
{
    internal static void Verify(OrmSession session)
    {
        int reads = 0;
        foreach (var host in new SqlInet?[]
        {
            null, new SqlInet(IPAddress.Parse("192.0.2.19"), 24),
            new SqlInet(IPAddress.Parse("2001:db8:1::fab"), 64), new SqlInet(IPAddress.IPv6Loopback, 128)
        })
        {
            int before = reads;
            var actual = OptionalNetworks.Host(() => { reads++; return host; }, session);
            if (actual != host || reads != before + 1)
                throw new InvalidDataException("Nullable INET changed the host bits, prefix, SQL NULL or capture count.");
        }
        foreach (var network in new IPNetwork?[]
        {
            null, IPNetwork.Parse("192.0.2.0/24"), IPNetwork.Parse("2001:db8:1::/64"), IPNetwork.Parse("0.0.0.0/0")
        })
        {
            int before = reads;
            var actual = OptionalNetworks.Network(() => { reads++; return network; }, session);
            if (actual != network || reads != before + 1)
                throw new InvalidDataException("Nullable CIDR changed the address, prefix, SQL NULL or capture count.");
        }
    }
}
