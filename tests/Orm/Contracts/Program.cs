using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Korda.Orm.Contracts.Tests;

internal static class Program
{
    public static int Main()
    {
        if (RuntimeFeature.IsDynamicCodeSupported ||
            !OperatingSystem.IsLinux() || RuntimeInformation.ProcessArchitecture != Architecture.X64)
        {
            Console.Error.WriteLine("Contract verification requires the published Linux x64 Native AOT executable.");
            return 1;
        }

        IdentityChecks.Run();
        CarrierChecks.Run();
        HandleChecks.Run();
        ValueChecks.Run();
        ModelChecks.Run();
        Console.WriteLine("Shared ORM contracts passed on Linux x64 with dynamic code disabled.");
        return 0;
    }
}
