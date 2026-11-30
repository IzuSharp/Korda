using System.Collections.Immutable;
using D = Korda.Orm.Ddl;

namespace Korda.Orm;

public static partial class DdlModel
{
    private static Privileges PrivilegeState<V>(DdlBuilder<V, D.PrivilegeTarget> b) => (Privileges)b.Node.Actions[0];
    private static DdlBuilder<V, D.PrivilegeTarget> PrivilegeState<V>(DdlBuilder<V, D.PrivilegeTarget> b, Privileges p) =>
        Copy(b, b.Node with { Actions = [p] });

    /// <summary>Gets the privileges in their declared order.</summary>
    public static ImmutableArray<SqlPrivilege> GetPrivileges<V>(this DdlBuilder<V, D.PrivilegeTarget> b) =>
        [.. PrivilegeState(b).PrivilegeList.Select(p => (SqlPrivilege)p)];

    /// <summary>Replaces the privileges without changing the target, recipient or grant option.</summary>
    public static DdlBuilder<V, D.PrivilegeTarget> WithPrivileges<V>(this DdlBuilder<V, D.PrivilegeTarget> b,
        IEnumerable<SqlPrivilege> privileges)
    {
        ArgumentNullException.ThrowIfNull(privileges);
        var input = DdlOperations.PrivilegeTarget<V>(b.Node.Verb, privileges.ToArray(), false);
        return PrivilegeState(b, PrivilegeState(b) with { PrivilegeList = PrivilegeState(input).PrivilegeList });
    }

    /// <summary>Gets the qualified target table identity when present.</summary>
    public static SqlName? GetOn<V>(this DdlBuilder<V, D.PrivilegeTarget> b) => b.Node.Name;

    /// <summary>Replaces or clears the target table of a privilege statement.</summary>
    public static DdlBuilder<V, D.PrivilegeTarget> WithOn<V>(this DdlBuilder<V, D.PrivilegeTarget> b, Table? table) =>
        Copy(b, b.Node with { Name = table is null ? null : DdlOperations.TableName(table) });

    private static SqlPrincipal? Role(Privileges p) => p.Principal is null ? null : new(p.Principal, p.PrincipalKind);
    private static bool Public(Privileges p) => p.AlsoPublic || p.PrincipalKind == DdlPrincipalKind.Public;

    private static Privileges Role(Privileges p, SqlPrincipal? role)
    {
        bool hasPublic = Public(p);
        return p with { Principal = role?.Name, PrincipalKind = role?.Kind ?? (hasPublic ? DdlPrincipalKind.Public : DdlPrincipalKind.Role),
            AlsoPublic = role is not null && hasPublic };
    }

    private static Privileges Public(Privileges p, bool chosen) => p.Principal is null
        ? p with { PrincipalKind = chosen ? DdlPrincipalKind.Public : DdlPrincipalKind.Role, AlsoPublic = false }
        : p with { AlsoPublic = chosen };

    /// <summary>Gets the named grant recipient, including its role or user identity.</summary>
    public static SqlPrincipal? GetTo(this DdlBuilder<D.Grant, D.PrivilegeTarget> b) => Role(PrivilegeState(b));

    /// <summary>Replaces the named grant recipient, preserving the independent PUBLIC flag.</summary>
    public static DdlBuilder<D.Grant, D.PrivilegeTarget> WithTo(this DdlBuilder<D.Grant, D.PrivilegeTarget> b, SqlPrincipal? role) =>
        PrivilegeState(b, Role(PrivilegeState(b), role));

    /// <summary>Gets the PUBLIC flag of a grant.</summary>
    public static bool GetToPublic(this DdlBuilder<D.Grant, D.PrivilegeTarget> b) => Public(PrivilegeState(b));

    /// <summary>Replaces the PUBLIC flag without replacing a named grant recipient.</summary>
    public static DdlBuilder<D.Grant, D.PrivilegeTarget> WithToPublic(this DdlBuilder<D.Grant, D.PrivilegeTarget> b, bool enabled) =>
        PrivilegeState(b, Public(PrivilegeState(b), enabled));

    /// <summary>Gets the named source of a revocation.</summary>
    public static SqlPrincipal? GetFrom(this DdlBuilder<D.Revoke, D.PrivilegeTarget> b) => Role(PrivilegeState(b));

    /// <summary>Replaces or clears the named source of a revocation.</summary>
    public static DdlBuilder<D.Revoke, D.PrivilegeTarget> WithFrom(this DdlBuilder<D.Revoke, D.PrivilegeTarget> b, SqlPrincipal? role) =>
        PrivilegeState(b, Role(PrivilegeState(b), role));

    /// <summary>Gets the PUBLIC flag of a revocation.</summary>
    public static bool GetFromPublic(this DdlBuilder<D.Revoke, D.PrivilegeTarget> b) => Public(PrivilegeState(b));

    /// <summary>Replaces the PUBLIC flag without replacing a named source.</summary>
    public static DdlBuilder<D.Revoke, D.PrivilegeTarget> WithFromPublic(this DdlBuilder<D.Revoke, D.PrivilegeTarget> b, bool enabled) =>
        PrivilegeState(b, Public(PrivilegeState(b), enabled));

    /// <summary>Gets the grant option.</summary>
    public static bool GetWithGrantOption(this DdlBuilder<D.Grant, D.PrivilegeTarget> b) => PrivilegeState(b).WithGrantOption;

    /// <summary>Replaces the grant option.</summary>
    public static DdlBuilder<D.Grant, D.PrivilegeTarget> WithGrantOption(this DdlBuilder<D.Grant, D.PrivilegeTarget> b, bool enabled) =>
        PrivilegeState(b, PrivilegeState(b) with { WithGrantOption = enabled });

    /// <summary>Gets whether the revocation only affects the grant option.</summary>
    public static bool GetGrantOptionFor(this DdlBuilder<D.Revoke, D.PrivilegeTarget> b) => PrivilegeState(b).WithGrantOption;

    /// <summary>Replaces whether the revocation only affects the grant option.</summary>
    public static DdlBuilder<D.Revoke, D.PrivilegeTarget> WithGrantOptionFor(this DdlBuilder<D.Revoke, D.PrivilegeTarget> b, bool enabled) =>
        PrivilegeState(b, PrivilegeState(b) with { WithGrantOption = enabled });
}
