using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

internal sealed class ProfileLoweringException(string code, string message) : Exception(message)
{
    internal string Code { get; } = code;
}

internal static class ProfileLowering
{
    internal static ImmutableArray<(ProfileCandidate Candidate, TTemplate Template)> Render<TTemplate>(
        ImmutableArray<ProfileCandidate> profiles, SqlProfile? known, Func<SqlProfile, TTemplate> render,
        ImmutableArray<RejectedProfile>.Builder rejected, CancellationToken token, string knownSource = "session")
    {
        var accepted = ImmutableArray.CreateBuilder<(ProfileCandidate, TTemplate)>();
        string? requiredFailure = null;
        foreach (var candidate in profiles)
        {
            token.ThrowIfCancellationRequested();
            try { accepted.Add((candidate, render(candidate.Profile))); }
            catch (KordaOrmException error) when (Unavailable(error))
            {
                rejected.Add(new(candidate, error.Operation));
                if (!candidate.Opportunistic || candidate.Profile == known) requiredFailure ??= error.Message;
            }
        }
        if (known is not null && !profiles.Any(p => p.Profile == known))
        {
            // A constant factory can select settings outside the installed template identities.
            token.ThrowIfCancellationRequested();
            try { render(known); }
            catch (KordaOrmException error) when (Unavailable(error))
            {
                rejected.Add(new(new(knownSource, known, knownSource), error.Operation));
                throw new ProfileLoweringException("ORMPC009", error.Message);
            }
        }
        if (requiredFailure is not null) throw new ProfileLoweringException("ORMPC009", requiredFailure);
        if (accepted.Count == 0)
            throw new ProfileLoweringException("ORMPC027", "No discovered profile can render the query.");
        return accepted.ToImmutable();
    }

    private static bool Unavailable(KordaOrmException error) => error.Code is "KORM-DIALECT-001" or "KORM-DIALECT-002" or "KORM-DIALECT-004" or "KORM-DIALECT-005" ||
        error is { Code: "KORM-DIALECT-006", Operation: "Scalar" or "Select.IsNull", Profile.Family: DatabaseFamily.Sqlite } or
            { Code: "KORM-NESTED-004", Operation: "MultisetAgg", Profile.Family: DatabaseFamily.MariaDb } or
            { Code: "KORM-TYPE-005", Operation: "Literal.Text" or "Sqlite.Literal" } or
            { Code: "KORM-TYPE-006", Operation: "Cast.Type" or "Literal.Temporal" } or
            { Code: "KORM-TYPE-004", Operation: "Sqlite.Decimal" };
}
