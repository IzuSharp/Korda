using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Korda.Orm;

if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Native AOT required.");

if (args is ["--declared-ddl", var family, var directory, var suffix])
{
    DeclaredDdlCases.Render(Enum.Parse<DatabaseFamily>(family), directory, suffix);
    return;
}

FluentRenderCases.Run();
AdvancedRenderCases.Run();
ParameterAndShapeCases.Run();

var profile = new SqlProfile(DatabaseFamily.PostgreSql, new(18, 0), new(19, 0),
    PlaceholderStyle.Numbered, ImmutableDictionary<string, string>.Empty.Add("max_parameters", "2"));
var type = SqlTypes.Int64;
var result = ResultShape.Flat([new(0, "count", type.Descriptor)]);
var slot = Sql.Param("count", type);
var list = Sql.ListParam("ids", type);
var sql = "SELECT $1 + $2";
ImmutableArray<ListParameterShape> lists = [new(list.Id, type.Descriptor, 0)];
ImmutableArray<ParameterOccurrence> occurrences =
    [new(slot.Id, -1, 0, "", type.Descriptor),
     new(slot.Id, -1, 1, "", type.Descriptor) { Constraint = ParameterValueConstraint.NonNegativeInt64 }];

var declared = SqlTemplates.Declare<long>(sql, profile, occurrences, lists, result);
var missing = ParameterValues.Empty.With(slot, 2L);
Fails("KORM-BIND-001", () => declared.Bind(missing));
Fails("KORM-BIND-003", () => declared.Bind(missing.WithList(list, new long[] { 1 })));
Fails("KORM-BIND-005", () => declared.Bind(ParameterValues.Empty.With(slot, -1L).WithList(list, Array.Empty<long>())));
var values = missing.WithList(list, Array.Empty<long>());
var first = declared.Bind(values);
var second = declared.Bind(values);
Require(!ReferenceEquals(first, second) && ReferenceEquals(first.Template, second.Template) &&
    ReferenceEquals(first.Values, values) && declared.Parameters.Length == 2 &&
    declared.Parameters.All(p => p.Slot == slot.Id));
var unconstrained = occurrences.SetItem(1, occurrences[1] with { Constraint = ParameterValueConstraint.None });
Require(SqlTemplates.Declare<long>(sql, profile, unconstrained, lists, result).Id != declared.Id);
Require(SqlTemplates.Declare<long>(sql, profile, occurrences, result).Id != declared.Id);

var replacement = Sql.Param("count", type);
var replaced = occurrences.Select(p => p with { Slot = replacement.Id }).ToImmutableArray();
var replacementTemplate = SqlTemplates.Declare<long>(sql, profile, replaced, lists, result);
Require(replacementTemplate.Id == declared.Id);
Fails("KORM-BIND-001", () => replacementTemplate.Bind(values));
var twoSlots = occurrences.SetItem(1, occurrences[1] with { Slot = replacement.Id });
Require(SqlTemplates.Declare<long>(sql, profile, twoSlots, lists, result).Id != declared.Id);
var convertedResult = ResultShape.Flat([new(0, "count", type.Descriptor, "count.read")]);
Require(SqlTemplates.Declare<long>(sql, profile, occurrences, lists, convertedResult).Id != declared.Id);

var child = new NestedShapeDescriptor("child", result.Columns, result.Members,
    [new(0, "count", ResultMemberKind.Scalar, type.Descriptor, ConversionId: "child.read")],
    NestedPresencePolicy.Required, new(512, 3, 2), "child.mapping");
ResultShape NestedShape(NestedShapeDescriptor descriptor) =>
    new(result.Columns, [new("entry", 0, 1, ResultMemberKind.RequiredRow, type.Descriptor, descriptor)]);
var nested = SqlTemplates.Declare<long>(sql, profile, occurrences, lists, NestedShape(child));
Require(SqlTemplates.Declare<long>(sql, profile, occurrences, lists,
    NestedShape(child with { Budget = new(512, 4, 2) })).Id != nested.Id);
Require(SqlTemplates.Declare<long>(sql, profile, occurrences, lists,
    NestedShape(child with { JsonMembers = [child.JsonMembers[0] with { ConversionId = null }] })).Id != nested.Id);

var compiledId = new TemplateId(new string('a', 64));
var compiled = SqlTemplates.FromCompiled<long>(compiledId, sql, profile, occurrences, lists, result, "0.4.0");
Require(compiled.Id == compiledId && compiled.Bind(values).Template == compiled);
Require(compiled.Parameters.SequenceEqual(occurrences) && compiled.ListParameters.SequenceEqual(lists));
foreach (var malformed in new[]
{
    occurrences[1] with { Constraint = (ParameterValueConstraint)255 },
    occurrences[1] with { Type = SqlTypes.Int32.Descriptor }
})
{
    // Give the malformed occurrence its own slot so the Int32 case can only fail its constraint type.
    var layout = occurrences.SetItem(1, malformed with { Slot = replacement.Id });
    Fails("KORM-BIND-002", () => SqlTemplates.FromCompiled<long>(compiledId, sql, profile, layout, lists, result, "0.4.0"));
    Fails("KORM-BIND-002", () => SqlTemplates.FromCompiledCommand(compiledId, sql, profile, layout, lists, "0.4.0"));
}
var statement = SqlTemplates.FromCompiledCommand(compiledId, "SAVEPOINT x", profile, [], [], "0.4.0",
    StatementSessionRequirement.CallerSavepoints);
Require(statement.Bind(ParameterValues.Empty).Template.SessionRequirement == StatementSessionRequirement.CallerSavepoints);
Fails("KORM-MODEL-001", () => SqlTemplates.FromCompiledCommand(default, sql, profile, [], [], "0.4.0"));
Fails("KORM-MODEL-001", () => SqlTemplates.FromCompiledCommand(compiledId, sql, profile, [], [], "0.3.0"));
Fails("KORM-BIND-002", () => SqlTemplates.FromCompiledCommand(compiledId, sql, profile, [], [], "0.4.0",
    (StatementSessionRequirement)255));
Fails("KORM-BIND-002", () => SqlTemplates.FromCompiled<long>(compiledId, sql, profile,
    occurrences.SetItem(1, occurrences[1] with { Ordinal = 2 }), lists, result, "0.4.0"));
Fails("KORM-BIND-002", () => SqlTemplates.DeclareMutation(sql, profile,
    [new(list.Id, 0, 0, "", type.Descriptor)]));
var limited = profile with { Settings = profile.Settings.SetItem("max_parameters", "1") };
foreach (var error in new[] {
    Fails("KORM-DIALECT-002", () => SqlTemplates.Declare<long>(sql, limited, occurrences, result)),
    Fails("KORM-DIALECT-002", () => SqlTemplates.FromCompiled<long>(compiledId, sql, limited, occurrences, lists, result, "0.4.0")) })
    Require(error.Profile == limited && error.ExpressionPath == "Parameters[1]" &&
        error.Message == "Parameter count 2 exceeds profile limit 1.");
foreach (var (invalid, path) in new (SqlProfile, string)[]
{
    (profile with { Family = (DatabaseFamily)255 }, "Profile.Family"),
    (profile with { MinimumVersion = null! }, "Profile.MinimumVersion"),
    (profile with { MaximumExclusive = null! }, "Profile.MaximumExclusive"),
    (profile with { MaximumExclusive = new(18, 0, 0) }, "Profile.MaximumExclusive"),
    (profile with { MinimumVersion = new(18, 0, 0), MaximumExclusive = new(18, 0, 0, 0) }, "Profile.MaximumExclusive"),
    (profile with { Placeholders = PlaceholderStyle.Named }, "Profile.Placeholders"),
    (profile with { Settings = profile.Settings.Add("", "missing name") }, "Profile.Settings"),
    (profile with { Settings = profile.Settings.SetItem("max_parameters", "2x") }, "Profile.Settings.max_parameters"),
    (profile with { Family = DatabaseFamily.MariaDb, Placeholders = PlaceholderStyle.Named }, "Profile.Settings.command_transport")
})
{
    foreach (var error in new[] {
        Fails("KORM-DIALECT-001", () => SqlTemplates.Declare<long>(sql, invalid, occurrences, result)),
        Fails("KORM-DIALECT-001", () => SqlTemplates.FromCompiled<long>(compiledId, sql, invalid, occurrences, lists, result, "0.4.0")) })
        Require(error.Profile == invalid && error.Operation == "Template" && error.ExpressionPath == path &&
            error.Message == $"Feature '{path}' is not supported by profile '{invalid.Family}'.");
}
var adjacent = profile with { MaximumExclusive = new(18, 0, 0, 1) };
Require(SqlTemplates.Declare<long>(sql, adjacent, occurrences, result).Profile == adjacent &&
    SqlTemplates.FromCompiled<long>(compiledId, sql, adjacent, occurrences, lists, result, "0.4.0").Profile == adjacent);

Fails("KORM-BIND-002", () => SqlTemplates.FromCompiled<long>(compiledId, sql, profile, occurrences, lists,
    NestedShape(child with { RowColumns = [.. child.RowColumns, new(1, "extra", type.Descriptor)] }), "0.4.0"));
Console.WriteLine("Native declared SQL, repeated binding, list arity, structural identity and compiled restoration passed.");

static void Require(bool value)
{
    if (!value) throw new InvalidOperationException("Rendering assertion failed.");
}

static KordaOrmException Fails(string code, Action action)
{
    try { action(); }
    catch (KordaOrmException error) when (error.Code == code) { return error; }
    throw new InvalidOperationException($"Expected {code}.");
}
