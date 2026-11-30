using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

internal static partial class Program
{
    private static void VerifyAssemblyInputs(string path)
    {
        using var image = File.OpenRead(path);
        using var pe = new PEReader(image);
        var metadata = pe.GetMetadataReader();
        var names = metadata.AssemblyReferences
            .Select(handle => metadata.GetString(metadata.GetAssemblyReference(handle).Name))
            .ToHashSet(StringComparer.Ordinal);
        string[] required = ["Dapper.AOT", "Korda.Orm.Contracts", "Korda.Orm.Rendering", "Korda.Orm.SchemaModel"];
        Require(required.All(names.Contains), "The execution assembly is missing an expected runtime input.");
        var unexpected = names.Where(name => !name.StartsWith("System.", StringComparison.Ordinal) &&
            !required.Contains(name, StringComparer.Ordinal) && name is not ("Korda.Orm.Language" or "Korda.Orm.Types"));
        Require(!unexpected.Any(), "Unexpected execution assembly references: " + string.Join(", ", unexpected));
    }
}
