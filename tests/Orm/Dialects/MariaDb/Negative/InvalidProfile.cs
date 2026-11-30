using Korda.Orm;

internal static class InvalidProfile
{
    internal static SqlProfile Create() => MariaDbProfile.Create("1");
}
