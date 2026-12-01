using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compiler.Inputs;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Precompile.Protocol;
using Korda.Orm.Schema;

internal static partial class ArrayQueryCases
{
    private static void VerifyRoutineProfileIdentity(ImmutableArray<ProfileCandidate> profiles)
    {
        static SqlFunctionSignature<int> Signature(SqlName name, RoutineVolatility volatility, string capability,
            params SqlTypeDescriptor[] arguments) => new(name, SqlTypes.Int32, capability, volatility, arguments);
        var name = Sql.Name("inventory", "amount");
        var signature = Signature(name, RoutineVolatility.Immutable, "inventory.amount", SqlTypes.Int32.Descriptor, SqlTypes.Text.Descriptor);
        foreach (var candidate in profiles)
        {
            var baseline = candidate.Profile;
            var profile = baseline.WithScalarRoutine(signature);
            var key = profile.Settings.Keys.Except(baseline.Settings.Keys).Single();
            ProfileInput Input(SqlProfile source) => new(candidate.Name, source.Family.ToString(), source.MinimumVersion.ToString(),
                source.MaximumExclusive.ToString(), source.Placeholders.ToString(), source.Settings, "explicit-routines");
            SchemaProfile Schema(SqlProfile source) => new(candidate.Name, source.Family.ToString(), source.MinimumVersion.ToString(),
                [.. source.Settings.Select(pair => new SchemaSetting(pair.Key, pair.Value))]);

            if (ProfilesConfigurationReader.Bind(Input(profile)).Profile != profile ||
                ProfileResolver.Infer(Schema(profile)) != profile || profile.WithScalarRoutine(signature) != profile)
                throw new InvalidDataException("A complete routine declaration did not round-trip through the profile sources.");

            var distinct = profile.WithAggregateRoutine(signature, allowDistinct: true);
            var hashes = new HashSet<string>(distinct.Settings.Keys.Except(baseline.Settings.Keys), StringComparer.Ordinal);
            SqlProfile[] variants =
            [
                baseline.WithScalarRoutine(Signature(Sql.Name("amount", "inventory"), RoutineVolatility.Immutable,
                    "inventory.amount", SqlTypes.Int32.Descriptor, SqlTypes.Text.Descriptor)),
                baseline.WithScalarRoutine(Signature(name.UnquotedName(), RoutineVolatility.Immutable,
                    "inventory.amount", SqlTypes.Int32.Descriptor, SqlTypes.Text.Descriptor)),
                baseline.WithScalarRoutine(Signature(name, RoutineVolatility.StablePerStatement,
                    "inventory.amount", SqlTypes.Int32.Descriptor, SqlTypes.Text.Descriptor)),
                baseline.WithScalarRoutine(Signature(name, RoutineVolatility.Immutable,
                    "other.amount", SqlTypes.Int32.Descriptor, SqlTypes.Text.Descriptor)),
                baseline.WithScalarRoutine(Signature(name, RoutineVolatility.Immutable,
                    "inventory.amount", SqlTypes.Text.Descriptor, SqlTypes.Int32.Descriptor)),
                baseline.WithScalarRoutine(Signature(name, RoutineVolatility.Immutable,
                    "inventory.amount", SqlTypes.NullableInt32.Descriptor, SqlTypes.Text.Descriptor)),
                baseline.WithScalarRoutine(new SqlFunctionSignature<long>(name, SqlTypes.Int64, "inventory.amount",
                    RoutineVolatility.Immutable, SqlTypes.Int32.Descriptor, SqlTypes.Text.Descriptor))
            ];
            if (hashes.Count != 3 || variants.Any(p => !hashes.Add(p.Settings.Keys.Except(baseline.Settings.Keys).Single())))
                throw new InvalidDataException("Different routine signatures or operation categories shared a profile key.");

            var scalar = Sql.Select(Sql.Function(signature, Sql.One(), Sql.Literal("x", SqlTypes.Text)));
            var aggregate = Sql.Select(Sql.Aggregate(signature, Sql.One(), Sql.Literal("x", SqlTypes.Text)));
            var distinctAggregate = Sql.Select(Sql.AggregateDistinct(signature, Sql.One(), Sql.Literal("x", SqlTypes.Text)));
            var otherKey = key[..^1] + (key[^1] == '0' ? "1" : "0");
            var impostor = baseline with { Settings = baseline.Settings.Add(otherKey, "scalar") };
            var wrongKind = profile with { Settings = profile.Settings.SetItem(key, "aggregate") };
            RejectRoutine(scalar, impostor, "function.scalar");
            RejectRoutine(scalar, wrongKind, "function.scalar");
            RejectRoutine(aggregate, profile, "function.aggregate");
            RejectRoutine(distinctAggregate, profile.WithAggregateRoutine(signature), "function.aggregate-distinct");
            RejectRoutine(Sql.Select(Sql.Function(Signature(name, RoutineVolatility.Immutable,
                "declared-routine"), [])), baseline, "function.scalar");
            if (SqlRenderer.Render(scalar, profile).Id == SqlRenderer.Render(scalar, distinct).Id)
                throw new InvalidDataException("A routine declaration change left the template identity unchanged.");
            foreach (var pair in new[] { (key[..^1], "scalar"), (key, "other"), (key + "a", "scalar"), (key[..^1] + "F", "scalar") })
            {
                var malformed = baseline with { Settings = baseline.Settings.Add(pair.Item1, pair.Item2) };
                try { ProfilesConfigurationReader.Bind(Input(malformed)); }
                catch (InvalidDataException e) when (e.Message.Contains("ORMPC006", StringComparison.Ordinal))
                {
                    if (ProfileResolver.Infer(Schema(malformed)) is null) continue;
                }
                throw new InvalidDataException("A malformed routine profile setting was admitted.");
            }
        }
    }

    private static void RejectRoutine<T>(Query<T> query, SqlProfile profile, string expectedOperation)
    {
        try { SqlRenderer.Render(query, profile); }
        catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == expectedOperation) { return; }
        throw new InvalidDataException($"Expected the profile to reject {expectedOperation}.");
    }
}
