using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using Korda.Orm;
using Korda.Orm.Compiler.Metadata;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

internal static class ClrIdentityCases
{
    internal static void Verify(CSharpCompilation basis)
    {
        const string source = """
            [assembly:System.Reflection.AssemblyVersion("11.0.0.0")]
            namespace System { public class Uri { } }
            namespace Identities
            {
                public enum État : byte { Unknown }
                public class Outer<T> { public class Inner<U> { } public class Nested { } }
                public unsafe class Values
                {
                    public int Integer; public sbyte SignedByte; public byte Byte; public short Short; public ushort UShort;
                    public uint UInt; public ulong ULong; public long Long; public System.Int128 Wide; public System.UInt128 UWide;
                    public string? Text; public object Object; public dynamic Dynamic; public System.Guid Guid; public System.DateOnly Date;
                    public byte[] Binary; public int? Nullable; public int[,] Matrix; public int[][] Jagged;
                    public (int Id, string Label) Tuple; public nint Native; public nuint UnsignedNative;
                    public Outer<int>.Inner<string> NestedGeneric; public Outer<int>.Nested InheritedArguments;
                    public État State; public System.Uri ApplicationUri;
                    public delegate*<int,int> FunctionPointer; public int* Pointer;
                }
            }
            """;
        var options = basis.Options.WithAllowUnsafe(true).WithNullableContextOptions(NullableContextOptions.Enable);
        var input = CSharpCompilation.Create("System.IdentityFixture", [CSharpSyntaxTree.ParseText(source)], basis.References, options);
        var context = new AssemblyLoadContext("orm-type-identity-fixture", isCollectible: true);
        try
        {
            var image = Emit(input);
            using var stream = new MemoryStream(image);
            var runtime = context.LoadFromStream(stream);
            var runtimeFields = runtime.GetType("Identities.Values", throwOnError: true)!;
            var runtimeFolder = new DirectoryInfo(RuntimeEnvironment.GetRuntimeDirectory());
            var refFolder = Path.Combine(runtimeFolder.Parent!.Parent!.Parent!.FullName, "packs", "Microsoft.NETCore.App.Ref", "11.0.0", "ref", "net11.0");
            var referenceInput = input.WithReferences(Directory.EnumerateFiles(refFolder, "*.dll").Select(file => MetadataReference.CreateFromFile(file)));
            foreach (var compilation in new[] { input, referenceInput })
            {
                var fields = compilation.GetTypeByMetadataName("Identities.Values")!.GetMembers().OfType<IFieldSymbol>();
                foreach (var field in fields)
                {
                    var runtimeType = runtimeFields.GetField(field.Name)!.FieldType;
                    if (field.Name is "Pointer" or "FunctionPointer") Reject(field.Type, compilation, runtimeType);
                    else Compare(field.Type, compilation, runtimeType);
                }
            }
            if (referenceInput.GetTypeByMetadataName("System.Collections.Generic.ByteEqualityComparer") != null)
                throw new Exception("Expected a runtime-only public helper outside the .NET 11 reference pack.");

            var custom = input.GetTypeByMetadataName("System.Uri")!;
            var platform = basis.GetTypeByMetadataName("System.Uri")!;
            if (Compare(custom, input, runtime.GetType("System.Uri")!) == Compare(platform, basis, typeof(Uri)))
                throw new Exception("A platform-looking application assembly claimed the framework Uri identity.");
            foreach (var runtimeType in new[] { typeof(int).GetType(), typeof(object).Assembly.GetType("System.Collections.Generic.ByteEqualityComparer", true)! })
            {
                var symbol = basis.GetTypeByMetadataName(runtimeType.FullName!)!;
                if (Compare(symbol, basis, runtimeType).CanonicalName.Contains("@platform/", StringComparison.Ordinal))
                    throw new Exception("A type absent from the public reference pack received the shared platform identity.");
            }
            Reject(input.GetTypeByMetadataName("Identities.Outer`1")!, input, runtime.GetType("Identities.Outer`1")!);
            Reject(basis.GetTypeByMetadataName("System.Span`1")!.Construct(basis.GetSpecialType(SpecialType.System_Byte)), basis, typeof(Span<byte>));
            var reference = MetadataReference.CreateFromImage(image);
            var facade = CSharpCompilation.Create("IdentityFacade", [CSharpSyntaxTree.ParseText(
                "[assembly:System.Runtime.CompilerServices.TypeForwardedTo(typeof(Identities.État))]")], basis.References.Append(reference), options);
            var facadeImage = Emit(facade);
            var facadeReference = MetadataReference.CreateFromImage(facadeImage);
            var consumer = basis.AddReferences(reference, facadeReference);
            var assembly = (IAssemblySymbol)consumer.GetAssemblyOrModuleSymbol(facadeReference)!;
            using var forwarder = new MemoryStream(facadeImage);
            var runtimeEnum = context.LoadFromStream(forwarder).GetForwardedTypes().Single();
            var forwarded = Compare(assembly.ResolveForwardedType("Identities.État")!, consumer, runtimeEnum);
            if (forwarded != ClrTypeIdentity.FromRuntime(runtime.GetType("Identities.État")!))
                throw new Exception("The facade changed the forwarded enum's defining assembly.");
            CompareRankOneArray(basis, context);
        }
        finally { context.Unload(); }
    }

    private static void CompareRankOneArray(CSharpCompilation basis, AssemblyLoadContext context)
    {
        // C# cannot spell the CLI ARRAY signature of rank one. A vector uses SZARRAY.
        var metadata = new MetadataBuilder();
        var name = metadata.GetOrAddString("ArrayShapes");
        metadata.AddModule(0, name, metadata.GetOrAddGuid(new Guid("ad5bd267-cf7a-4904-baf7-bef3f91b6859")), default, default);
        metadata.AddAssembly(name, new Version(1, 0, 0, 0), default, default, 0, AssemblyHashAlgorithm.None);
        var core = typeof(object).Assembly.GetName();
        var reference = metadata.AddAssemblyReference(metadata.GetOrAddString(core.Name!), core.Version!, default,
            metadata.GetOrAddBlob(core.GetPublicKeyToken()!), 0, default);
        var parent = metadata.AddTypeReference(reference, metadata.GetOrAddString("System"), metadata.GetOrAddString("Object"));
        var firstField = MetadataTokens.FieldDefinitionHandle(1);
        var firstMethod = MetadataTokens.MethodDefinitionHandle(1);
        metadata.AddTypeDefinition(TypeAttributes.NotPublic, default, metadata.GetOrAddString("<Module>"), default, firstField, firstMethod);
        metadata.AddTypeDefinition(TypeAttributes.Public, default, name, parent, firstField, firstMethod);
        var signature = new BlobBuilder();
        new BlobEncoder(signature).FieldSignature().Array(element => element.Int32(), dimensions => dimensions.Shape(1, [], [0]));
        metadata.AddFieldDefinition(FieldAttributes.Public, metadata.GetOrAddString("NonVector"), metadata.GetOrAddBlob(signature));
        var image = new BlobBuilder();
        new ManagedPEBuilder(new PEHeaderBuilder(imageCharacteristics: Characteristics.ExecutableImage | Characteristics.Dll),
            new MetadataRootBuilder(metadata), new BlobBuilder()).Serialize(image);
        var bytes = image.ToArray();
        using var stream = new MemoryStream(bytes);
        var runtime = context.LoadFromStream(stream).GetType("ArrayShapes")!.GetField("NonVector")!.FieldType;
        var compilation = basis.AddReferences(MetadataReference.CreateFromImage(bytes));
        var field = compilation.GetTypeByMetadataName("ArrayShapes")!.GetMembers("NonVector").OfType<IFieldSymbol>().Single();
        if (runtime.IsSZArray || Compare(field.Type, compilation, runtime) == ClrTypeIdentity.FromRuntime(typeof(int[])))
            throw new Exception("A rank-one non-vector array compared equal to a vector.");
    }

    private static byte[] Emit(CSharpCompilation compilation)
    {
        using var image = new MemoryStream();
        var result = compilation.Emit(image);
        if (!result.Success) throw new Exception(string.Join("\n", result.Diagnostics));
        return image.ToArray();
    }

    private static ClrTypeIdentity Compare(ITypeSymbol symbol, CSharpCompilation compilation, Type type)
    {
        var actual = ClrIdentityBuilder.FromSymbol(symbol, compilation);
        if (actual != ClrTypeIdentity.FromRuntime(type)) throw new Exception($"CLR identity differs for {type}: {actual.CanonicalName}");
        return actual;
    }

    private static void Reject(ITypeSymbol symbol, CSharpCompilation compilation, Type type)
    {
        ExpectRejection(() => ClrIdentityBuilder.FromSymbol(symbol, compilation));
        ExpectRejection(() => ClrTypeIdentity.FromRuntime(type));

        static void ExpectRejection(Func<ClrTypeIdentity> read)
        {
            try { read(); }
            catch (ArgumentException) { return; }
            throw new Exception("An unsupported carrier received an identity.");
        }
    }
}
