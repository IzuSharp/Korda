using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

// This type deliberately has the same metadata name as a framework type in another assembly.
// Obtain the real framework Type through UriBuilder so both carriers are accessible in Native AOT.
namespace System { internal sealed class Uri; }

namespace Korda.Orm.Contracts.Tests
{
    internal static class IdentityChecks
    {
        private const string Platform = "N17:@platform/net11.00:0:0:";
        private const string Int32 = Platform + "12:System.Int320;";
        private const string Text = Platform + "13:System.String0;";

        public static void Run()
        {
            CheckDescriptor();
            CheckRuntimeVectors();
            CheckNominalIdentity();
        }

        private static void CheckDescriptor()
        {
            var facets = new TypeFacets(Length: 20, ElementType: new("text"), Domain: "name");
            var descriptor = new SqlTypeDescriptor(new("text"), typeof(string), SqlNullability.Nullable, facets);
            var identity = new ClrTypeIdentity("clr1;" + Text);
            var metadata = SqlTypeDescriptor.FromMetadata(new("text"), identity, SqlNullability.Nullable, facets);
            Equal(descriptor, metadata);
            Equal(metadata, descriptor);
            Equal(descriptor.GetHashCode(), metadata.GetHashCode());
            Equal(descriptor.ToString(), metadata.ToString());
            if (!metadata.ToString().Contains(identity.CanonicalName, StringComparison.Ordinal))
                throw new InvalidOperationException("Missing metadata identity in descriptor display.");
            Equal(metadata, metadata with { });
            if (metadata == metadata with { Facets = facets with { Domain = "different" } } ||
                metadata == metadata with { Nullability = SqlNullability.Unknown })
                throw new InvalidOperationException("Facet or nullability ignored by equality.");
            Throws<InvalidOperationException>(() => _ = metadata.ClrType);
            Throws<ArgumentException>(() => _ = new SqlType<string>(metadata));
            Throws<ArgumentException>(() => _ = new SqlType<int>(descriptor));
            Throws<ArgumentException>(() => _ = metadata with { Id = default });
            Throws<ArgumentException>(() => _ = new SqlTypeId("text") with { Value = "" });
            Throws<ArgumentException>(() => _ = metadata with { Nullability = (SqlNullability)42 });
            Throws<ArgumentException>(() => _ = new TypeFacets(Length: -1));
        }

        private static void CheckRuntimeVectors()
        {
            Vector(typeof(int), "clr1;" + Int32);
            Vector(typeof(byte[]), "clr1;S1;" + Platform + "11:System.Byte0;");
            Vector(typeof(string), "clr1;" + Text);
            Vector(typeof(Guid), "clr1;" + Platform + "11:System.Guid0;");
            Vector(typeof(DateOnly), "clr1;" + Platform + "15:System.DateOnly0;");
            Vector(typeof(int?), "clr1;" + Platform + "17:System.Nullable`11;" + Int32);
            Vector(typeof(int[,]), "clr1;A2;" + Int32);
            Vector(typeof((int A, string B)), "clr1;" + Platform + "19:System.ValueTuple`22;" + Int32 + Text);
            Vector(typeof(nint), "clr1;" + Platform + "13:System.IntPtr0;");
            Vector(typeof(nuint), "clr1;" + Platform + "14:System.UIntPtr0;");
            Vector(typeof(Outer<int>.Inner<string>), Custom("Korda.Orm.Contracts.Tests.IdentityChecks+Outer`1+Inner`1", 2) + Int32 + Text);
            Vector(typeof(Outer<int>.NoOwnArguments), Custom("Korda.Orm.Contracts.Tests.IdentityChecks+Outer`1+NoOwnArguments", 1) + Int32);
            Vector(typeof(État), Custom("Korda.Orm.Contracts.Tests.IdentityChecks+État", 0));
            Throws<ArgumentException>(() => ClrTypeIdentity.FromRuntime(typeof(Dictionary<,>)));
            Throws<ArgumentException>(() => ClrTypeIdentity.FromRuntime(typeof(Span<byte>)));
        }

        private static void CheckNominalIdentity()
        {
            Type frameworkUri = new UriBuilder("https", "example.test").Uri.GetType();
#pragma warning disable CS0436 // This fixture requires two assembly-qualified identities named System.Uri.
            Type applicationUri = typeof(global::System.Uri);
#pragma warning restore CS0436
            Equal(frameworkUri.FullName, applicationUri.FullName);
            Vector(frameworkUri, "clr1;" + Platform + "10:System.Uri0;");
            Vector(applicationUri, Custom("System.Uri", 0));
            if (ClrTypeIdentity.FromRuntime(frameworkUri) == ClrTypeIdentity.FromRuntime(applicationUri))
                throw new InvalidOperationException("Equal metadata names in different assemblies collapsed.");

            const string runtime = "System.Private.CoreLib";
            const string token = "7cec85d7bea7798e";
            Equal(true, PlatformAssemblyIdentityCatalog.Contains(runtime, "11.0.0.0", "", token, "System.Int32"));
            Equal(true, PlatformAssemblyIdentityCatalog.Contains("System.Runtime", "11.0.0.0", "", "b03f5f7f11d50a3a", "System.Int32"));
            Equal(true, PlatformAssemblyIdentityCatalog.Contains("mscorlib", "4.0.0.0", "", "b77a5c561934e089", "System.Int32"));
            Equal(false, PlatformAssemblyIdentityCatalog.Contains(runtime, "11.0.0.0", "", token, "System.RuntimeType"));
            var internalCarrier = typeof(int).GetType();
            if (ClrTypeIdentity.FromRuntime(internalCarrier).CanonicalName.StartsWith("clr1;" + Platform, StringComparison.Ordinal))
                throw new InvalidOperationException("The internal CLR Type implementation was treated as a platform alias.");
            Equal(false, PlatformAssemblyIdentityCatalog.Contains(runtime, "11.0.0.0", "", token, "System.Collections.Generic.ByteEqualityComparer"));
            Equal(false, PlatformAssemblyIdentityCatalog.Contains("System.Platform.Lookalike", "11.0.0.0", "", token, "System.Int32"));
            Equal(false, PlatformAssemblyIdentityCatalog.Contains(runtime, "10.0.0.0", "", token, "System.Int32"));
            Equal(false, PlatformAssemblyIdentityCatalog.Contains(runtime, "11.0.0.0", "", "", "System.Int32"));
        }

        private static string Custom(string metadataName, int arity)
        {
            var asm = typeof(IdentityChecks).Assembly.GetName();
            // Test consumers may choose their version and name; every other byte is fixed.
            return "clr1;N" + Frame(asm.Name!) + Frame(asm.Version!.ToString(4)) + "0:0:" +
                Frame(metadataName) + arity.ToString(CultureInfo.InvariantCulture) + ";";
        }

        private static string Frame(string value) => Encoding.UTF8.GetByteCount(value).ToString(CultureInfo.InvariantCulture) + ":" + value;
        private static void Vector(Type type, string expected) => Equal(expected, ClrTypeIdentity.FromRuntime(type).CanonicalName);

        private static void Equal<T>(T expected, T actual)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new InvalidOperationException($"Expected '{expected}', got '{actual}'.");
        }

        private static void Throws<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T error)
            {
                if (error is ArgumentException)
                    Equal("KORM-TYPE-001", error.Data["KordaCode"] as string);
                return;
            }
            throw new InvalidOperationException($"Expected {typeof(T).Name}.");
        }

        private class Outer<T>
        {
            internal class Inner<U>;
            internal class NoOwnArguments;
        }
        private enum État { Initial }
    }
}
