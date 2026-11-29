using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Korda.Orm;

internal static class StatementCases
{
    internal static void Run(SqlProfile postgres, SqlProfile mysql)
    {
        var first = new RoutineParameterMetadata(new(["a"]), SqlTypes.Int32.Descriptor, RoutineParameterMode.Input, true, false);
        var input = Sql.In(new SqlName(["a"]), SqlTypes.Int32);
        var output = Sql.Out("out", SqlTypes.Int32);
        var both = Sql.InOut("b", SqlTypes.Text);
        Check(input.Mode == RoutineParameterMode.Input && output.Mode == RoutineParameterMode.Output &&
            both.Mode == RoutineParameterMode.InputOutput && output.Type == SqlTypes.Int32);
        var unnamed = new RoutineParameterMetadata(null, SqlTypes.NullableText.Descriptor, RoutineParameterMode.Input, false, true);
        var result = new RoutineParameterMetadata(new(["r"]), SqlTypes.Int64.Descriptor, RoutineParameterMode.Input, false, false);
        var items = new[] { first, both.Metadata, unnamed, result };
        var metadata = new RoutineMetadata(ImmutableCollectionsMarshal.AsImmutableArray(items), [0, 1], [1, 2], 3);
        items[0] = unnamed;
        Check(metadata.Parameters[0] == first && first.IsDefaulted && !first.IsUnnamed && !both.IsDefaulted && !both.IsUnnamed);
        Check(metadata.InParameters.SequenceEqual([first, both.Metadata]) && metadata.OutParameters.SequenceEqual([both.Metadata, unnamed]));
        Check(metadata.OutParameters[1].Mode == RoutineParameterMode.Input && unnamed.IsUnnamed && unnamed.Name is null);
        Check(ReferenceEquals(metadata.ReturnParameter, result) && !metadata.OutParameters.Contains(result));
        var synthetic = new RoutineParameterMetadata(new(["anon_1"]), SqlTypes.Int16.Descriptor, RoutineParameterMode.Output, false, true);
        Check(new RoutineMetadata([synthetic], [], [0], null).ReturnParameter is null && synthetic.Name is not null && synthetic.IsUnnamed);
        Rejected(() => new RoutineParameterMetadata(null, SqlTypes.Int64.Descriptor, RoutineParameterMode.Input, false, false));
        Rejected(() => new RoutineParameterMetadata(null, SqlTypes.Int64.Descriptor, (RoutineParameterMode)100, false, true));
        Rejected(() => new RoutineMetadata([first], [], [], null));
        Rejected(() => new RoutineMetadata([first], [0, 0], [], null));
        Rejected(() => new RoutineMetadata([first], [0], [], 0));
        Rejected(() => new RoutineMetadata([first], [-1], [], null));
        Rejected(() => new RoutineMetadata([first], [], [], 1));
        Rejected(() => new RoutineMetadata(default, [], [], null));

        var save = Sql.Savepoint("sp");
        var local = Sql.SetLocal(new SqlName(["application_name"]), Sql.Literal("app", SqlTypes.Text));
        var source = new SqlStatement[] { local, save };
        var block = Sql.Begin(source);
        source[0] = Sql.Commit();
        Check(block.Statements.SequenceEqual([local, save]) && ReferenceEquals(block.Statements[1], save));
        Check(Requirement(block) == StatementSessionRequirement.CallerSavepoints);
        Check(Requirement(Sql.Begin(block, Sql.Begin(Sql.Commit()))) == StatementSessionRequirement.DriverOnly);
        Check(Requirement(Sql.Begin(Sql.NullStatement())) == StatementSessionRequirement.None);
        Check(Requirement(Sql.StartTransaction()) == StatementSessionRequirement.DriverOnly);
        Check(Requirement(Sql.Rollback()) == StatementSessionRequirement.DriverOnly);
        Check(Requirement(Sql.Rollback().ToSavepoint("sp")) == StatementSessionRequirement.CallerSavepoints);
        Check(Requirement(Sql.ReleaseSavepoint("sp")) == StatementSessionRequirement.CallerSavepoints);
        Check(Requirement(local) == StatementSessionRequirement.CallerTransaction);
        Check(Requirement(Sql.Set(new SqlName(["application_name"]), Sql.Literal("app", SqlTypes.Text))) == StatementSessionRequirement.None);
        Check(StatementSessionPolicy.Classify(Sql.Set(new SqlName(["autocommit"]), Sql.Literal(1, SqlTypes.Int32)).Node, mysql) ==
            StatementSessionRequirement.DriverOnly);
        Check(Requirement(Sql.Set(new SqlName(["standard_conforming_strings"]), Sql.Literal("off", SqlTypes.Text))) == StatementSessionRequirement.DriverOnly);

        var id = new TemplateId(new string('a', 64));
        var template = new RenderedMutationTemplate(id, "SAVEPOINT sp", postgres, [], [], Requirement(save));
        Check(template.Bind(ParameterValues.Empty).Template.SessionRequirement == StatementSessionRequirement.CallerSavepoints);
        Check(new RenderedMutationTemplate(id, "ddl", postgres, []).SessionRequirement == StatementSessionRequirement.None);
        RejectUnknownRequirement(id, postgres);
        using var bytes = new MemoryStream();
        using (var writer = new BinaryWriter(bytes, System.Text.Encoding.UTF8, true))
            StatementSessionPolicy.WriteFingerprintSuffix(writer, Requirement(save));
        Check(Convert.ToHexStringLower(bytes.ToArray()) == "1400000073746174656d656e742d73657373696f6e2d763102");

        StatementSessionRequirement Requirement(SqlStatement statement) => StatementSessionPolicy.Classify(statement.Node, postgres);
    }

    private static void RejectUnknownRequirement(TemplateId id, SqlProfile profile)
    {
        try { _ = new RenderedMutationTemplate(id, "invalid", profile, [], [], (StatementSessionRequirement)9); }
        catch (KordaOrmException error) when (error.Code == "KORM-BIND-002") { return; }
        throw new InvalidOperationException("Unknown admission metadata accepted.");
    }

    private static void Check(bool ok)
    {
        if (!ok) throw new InvalidOperationException("Routine metadata or statement admission mismatch.");
    }

    private static void Rejected(Action call)
    {
        try { call(); }
        catch (ArgumentException error) when (Equals(error.Data["KordaCode"], "KORM-TYPE-001")) { return; }
        throw new InvalidOperationException("Invalid routine registration accepted.");
    }
}
