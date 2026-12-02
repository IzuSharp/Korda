using System.Collections.Immutable;
using System.Security.Cryptography;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Generation.Emission;
using Korda.Orm.Precompile.Protocol;
using Korda.Orm.Schema;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;

internal static class SchemaCases
{
    internal static void Run(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var file = Path.Combine(AppContext.BaseDirectory, "Archive.korda-schema.json");
        var snapshot = SchemaSnapshotCodec.Read(File.ReadAllBytes(file)).Snapshot!;
        var sources = SchemaSourceEmitter.GenerateDeclarations(snapshot);
        var producer = basis.WithAssemblyName("Model").AddSyntaxTrees(
            sources.Select(s => CSharpSyntaxTree.ParseText(s.Text, path: s.HintName)));
        string id = "korda-schema-v1:" + snapshot.Generation.Namespace;
        string hash = SchemaSnapshotCodec.Fingerprint(snapshot);
        var original = new SchemaInput(id, hash, new(new(file, "Archive.korda-schema.json", hash),
            ImmutableDictionary<string, string>.Empty), ImmutableDictionary<string, string>.Empty);
        var source = CompiledSchemaReader.Read(producer, [], [original], default).Single();
        if (source.Evidence.ReferenceHash != "source" || source.Evidence.AdditionalFileIdentity != original.Original.File.LogicalPath)
            throw new InvalidOperationException("Missing source schema origin.");

        var first = Reference(producer);
        var second = Reference(producer.WithAssemblyName("AnotherModel"), ["alternate"]);
        var consumer = basis.AddReferences(first.Reference, second.Reference);
        var models = CompiledSchemaReader.Read(consumer, [first.Input, second.Input], [], default);
        if (models.Length != 2 || models[0].Evidence.DefiningAssemblyIdentity == models[1].Evidence.DefiningAssemblyIdentity ||
            models.Any(m => m.Evidence.CanonicalHash != hash || m.Evidence.AdditionalFileIdentity is not null ||
                m.Members.Keys.OfType<IPropertySymbol>().Count(p => p.Name == "Id") != 1))
            throw new InvalidOperationException("Reference-only schema binding lost an exact defining assembly.");
        var fromReference = models.Single(m => m.Evidence.DefiningAssemblyIdentity == source.Evidence.DefiningAssemblyIdentity);
        if (fromReference.Evidence.MemberMapHash != source.Evidence.MemberMapHash ||
            fromReference.Evidence.ReferenceHash != first.Input.File.Sha256)
            throw new InvalidOperationException("Member map differs between source and metadata.");

        const string query = """
            using Korda.Orm; using Korda.Orm.Execution; using Example.Archive;
            class ReadModel {
                object Read(OrmSession s) => Sql.Select(Tables.Archive.Id).From(Tables.Archive.Table).First(s);
            }
            """;
        var queryTree = CSharpSyntaxTree.ParseText(query, path: "src/ReadModel.cs");
        void At((PortableExecutableReference Reference, ReferenceInput Input) model, bool hasFingerprint, string fragment)
        {
            var checkedCompilation = basis.AddReferences(model.Reference).AddSyntaxTrees(queryTree);
            try { CompiledSchemaReader.Read(checkedCompilation, hasFingerprint ? [model.Input] : [], [], default); }
            catch (InvalidDataException error) when (error.Message.StartsWith("ORMPC007", StringComparison.Ordinal))
            {
                var diagnostic = SchemaDiagnosticSource.Describe(error, checkedCompilation, [("src/ReadModel.cs", queryTree)], default);
                if (diagnostic.Source is { LogicalPath: "src/ReadModel.cs", StartLine: 3 } range &&
                    query.Substring(range.Start, range.Length) == fragment) return;
                throw new Exception("The rejected schema was not located at its original reader: " + diagnostic);
            }
            throw new Exception("A mismatched generated schema reached query rendering.");
        }
        At(first, false, "Tables.Archive");
        At(Replaced(hash, new string('0', 64)), true, "Tables.Archive");
        var wrapper = producer.SyntaxTrees.Single(t => t.GetText().ToString().Contains(
            "public global::Korda.Orm.Field<global::System.Int64> Id { get; }", StringComparison.Ordinal));
        var changedCarrier = wrapper.GetText().ToString().Replace("global::System.Int64", "global::System.Int32", StringComparison.Ordinal)
            .Replace("global::Korda.Orm.SqlTypes.Int64", "global::Korda.Orm.SqlTypes.Int32", StringComparison.Ordinal);
        At(Reference(producer.ReplaceSyntaxTree(wrapper, CSharpSyntaxTree.ParseText(changedCarrier))), true, "Tables.Archive.Id");
        var missingProperty = wrapper.GetText().ToString().Replace(" Id { get; }", " Renamed { get; }", StringComparison.Ordinal)
            .Replace("this.Id", "this.Renamed", StringComparison.Ordinal);
        At(Reference(producer.ReplaceSyntaxTree(wrapper, CSharpSyntaxTree.ParseText(missingProperty))), true, "Tables.Archive.Id");
        string unknown = query.Replace("Tables.Archive.Id", "Tables.Archive.Unknown", StringComparison.Ordinal);
        var unknownTree = CSharpSyntaxTree.ParseText(unknown, path: "src/ReadModel.cs");
        var unknownCompilation = basis.AddReferences(first.Reference).AddSyntaxTrees(unknownTree);
        var actualModel = CompiledSchemaReader.Read(unknownCompilation, [first.Input], [], default);
        var semantic = unknownCompilation.GetSemanticModel(unknownTree);
        var problem = SchemaDiagnosticSource.UnknownMember(semantic, "src/ReadModel.cs", FluentFrontend.MissingSymbols(semantic, default), actualModel, default);
        if (problem?.Source is not { LogicalPath: "src/ReadModel.cs", StartLine: 3 } unknownSpan ||
            unknown.Substring(unknownSpan.Start, unknownSpan.Length) != "Tables.Archive.Unknown")
            throw new Exception("A missing generated schema column was assigned to an unrelated generator or source position.");
        VerifyChunkGroups(basis, producer, original, snapshot, source);
        ProfileCases.Verify(source, fromReference);
        SchemaProjectionCases.Verify(producer, [], [original], profiles);
        SchemaCommandCases.Verify(producer, [], [original], profiles);
        SchemaReturningCases.Verify(producer, [], [original], profiles);
        SchemaComparisonCases.Verify(producer, [], [original], profiles, "long", SqlTypes.Int64, 17L);
        SchemaProjectionCases.Carriers(basis, snapshot, original, profiles);
        SchemaProjectionCases.Verify(consumer, [first.Input, second.Input], [], profiles);
        SchemaCommandCases.Verify(consumer, [first.Input, second.Input], [], profiles);
        SchemaReturningCases.Verify(consumer, [first.Input, second.Input], [], profiles);
        SchemaComparisonCases.Verify(consumer, [first.Input, second.Input], [], profiles, "long", SqlTypes.Int64, 17L);

        Reject(Replaced("public global::Korda.Orm.Field<global::System.Int64> Id { get; }",
            "public global::Korda.Orm.Field<global::System.Int64> Id { get; set; }"));
        Reject(Replaced("Archive { get; } = new(global::Korda.Orm.Table.Define(",
            "Archive { get; set; } = new(global::Korda.Orm.Table.Define("));
        Reject(Replaced(" As(string alias) => new(Table.As(alias));", " As(object alias) => new(Table.As((string)alias));"));
        Reject(Replaced(hash, new string('0', 64)));

        (PortableExecutableReference Reference, ReferenceInput Input) Replaced(string before, string after)
        {
            var originalTree = producer.SyntaxTrees.Single(t => t.GetText().ToString().Contains(before, StringComparison.Ordinal));
            var changed = CSharpSyntaxTree.ParseText(originalTree.GetText().ToString().Replace(before, after, StringComparison.Ordinal));
            return Reference(producer.ReplaceSyntaxTree(originalTree, changed));
        }

        void Reject((PortableExecutableReference Reference, ReferenceInput Input) bad)
        {
            try { CompiledSchemaReader.Read(basis.AddReferences(bad.Reference), [bad.Input], [], default); }
            catch (InvalidDataException e) when (e.Message.StartsWith("ORMPC007", StringComparison.Ordinal)) { return; }
            throw new InvalidOperationException("Invalid present schema contract survived inspection.");
        }
    }

    private static void VerifyChunkGroups(CSharpCompilation basis, CSharpCompilation producer, SchemaInput original,
        SchemaSnapshot snapshot, CompiledSchemaModel expected)
    {
        var metadata = producer.SyntaxTrees.Single(t => t.GetText().ToString().Contains("[assembly: global::Korda.Orm.CompiledSchemaAttribute", StringComparison.Ordinal));
        var declared = Korda.Orm.Schema.SchemaMetadata.Create(snapshot).Single();
        string json = declared.CanonicalJsonChunk;
        int split = json.Length / 2;
        var first = declared with { ChunkIndex = 0, ChunkCount = 2, CanonicalJsonChunk = json[..split] };
        var last = declared with { ChunkIndex = 1, ChunkCount = 2, CanonicalJsonChunk = json[split..] };
        var reversed = Reference(With(last, first), ["schemaAlias"]);
        var read = CompiledSchemaReader.Read(basis.AddReferences(reversed.Reference), [reversed.Input], [], default).Single();
        if (read.Evidence.CanonicalHash != expected.Evidence.CanonicalHash || read.Evidence.MemberMapHash != expected.Evidence.MemberMapHash)
            throw new InvalidOperationException("Reordered schema chunks changed the verified reference contract.");

        Reject(first);
        Reject(first, first);
        Reject(first, last with { ChunkCount = 3 });
        Reject(first, last with { CanonicalHash = new string('0', 64) });
        string changed = json.Replace("\"formatVersion\": 1", "\"formatVersion\": 2", StringComparison.Ordinal);
        if (changed == json) throw new InvalidOperationException("The version change did not modify the canonical input.");
        Reject(declared with { CanonicalJsonChunk = changed, CanonicalHash = Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(changed))) });
        // Inspect this one as source so Roslyn supplies the actual unpaired UTF-16 code unit.
        var malformed = With(first with { CanonicalJsonChunk = "\uD800" }, last);
        bool rejectedUnicode = false;
        try { CompiledSchemaReader.Read(malformed, [], [original], default); }
        catch (InvalidDataException e) when (e.Message.StartsWith("ORMPC007", StringComparison.Ordinal)) { rejectedUnicode = true; }
        if (!rejectedUnicode) throw new InvalidOperationException("Malformed UTF-16 survived schema inspection.");

        const string lookalike = """
            [assembly: Korda.Orm.CompiledSchemaAttribute("untrusted", "broken", 0, 1, "bad")]
            namespace Korda.Orm {
                [System.AttributeUsage(System.AttributeTargets.Assembly)]
                public sealed class CompiledSchemaAttribute(string id, string hash, int index, int count, string json) : System.Attribute { }
            }
            """;
        var fake = Reference(basis.WithAssemblyName("SchemaLookalike").AddSyntaxTrees(CSharpSyntaxTree.ParseText(lookalike)), ["fake"]);
        var onlyReal = CompiledSchemaReader.Read(basis.AddReferences(fake.Reference, reversed.Reference), [fake.Input, reversed.Input], [], default);
        if (onlyReal is not [var verified] || verified.Evidence != read.Evidence)
            throw new InvalidOperationException("An unrelated attribute was admitted as ORM schema metadata.");

        CSharpCompilation With(params SchemaMetadataChunk[] chunks)
        {
            static string Literal(string value) => SymbolDisplay.FormatLiteral(value, true);
            var attributes = string.Join("\n", chunks.Select(c => $"[assembly: global::Korda.Orm.CompiledSchemaAttribute({Literal(c.SchemaId)}, {Literal(c.CanonicalHash)}, {c.ChunkIndex}, {c.ChunkCount}, {Literal(c.CanonicalJsonChunk)})]"));
            return producer.ReplaceSyntaxTree(metadata, CSharpSyntaxTree.ParseText(attributes, path: metadata.FilePath));
        }

        void Reject(params SchemaMetadataChunk[] chunks)
        {
            var bad = Reference(With(chunks));
            try { CompiledSchemaReader.Read(basis.AddReferences(bad.Reference), [bad.Input], [], default); }
            catch (InvalidDataException e) when (e.Message.StartsWith("ORMPC007", StringComparison.Ordinal)) { return; }
            throw new InvalidOperationException("Invalid referenced schema chunks survived inspection.");
        }
    }

    private static (PortableExecutableReference Reference, ReferenceInput Input) Reference(CSharpCompilation producer, ImmutableArray<string> aliases = default)
    {
        using var stream = new MemoryStream();
        var result = producer.Emit(stream, options: new EmitOptions(metadataOnly: true, includePrivateMembers: true));
        if (!result.Success) throw new InvalidOperationException(string.Join("\n", result.Diagnostics));
        var bytes = stream.ToArray();
        var reference = MetadataReference.CreateFromImage(bytes, new MetadataReferenceProperties(aliases: aliases));
        string name = producer.AssemblyName + ".dll";
        return (reference, new(new(name, name, Convert.ToHexStringLower(SHA256.HashData(bytes))),
            producer.Assembly.Identity.GetDisplayName(), aliases.IsDefault ? [] : aliases, false, null));
    }
}
