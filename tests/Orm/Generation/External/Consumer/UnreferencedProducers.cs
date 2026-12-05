using System.Runtime.CompilerServices;
using Korda.Orm;
using Korda.Orm.Execution;
using ModelLibrary;

if (RuntimeFeature.IsDynamicCodeSupported) throw new Exception("Native AOT required.");
bool expected = args switch
{
    ["library-only"] => false,
    ["consumer-roots"] => true,
    _ => throw new ArgumentException("Expected library-only or consumer-roots.")
};

// Referencing either producer's helper here would root it independently of the generator.
bool registered;
try
{
    var mapping = Mapping<ExternalRow>.Get();
    if (mapping.Members is not [{ Alias: "Id" }]) throw new Exception("The external row mapping changed.");
    registered = true;
}
catch (KordaOrmException error) when (error.Code == "KORM-MAP-001")
{
    registered = false;
}
if (registered != expected)
    throw new Exception($"Expected external row registration {expected}, observed {registered}.");
Console.WriteLine($"External row registered: {registered}");
