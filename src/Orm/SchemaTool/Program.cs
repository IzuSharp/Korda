using Korda.Orm.Schema;
using Korda.Orm.SchemaTool;

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancellation.Cancel(); };
return await SchemaCli.Run(args, cancellation.Token, AcquireCommand.Run);

internal static class SchemaCli
{
    internal static async Task<int> Run(string[] args, CancellationToken token, Func<AcquireOptions, CancellationToken, Task<int>> acquire)
    {
        try
        {
            if (args is ["--version"])
            {
                Console.WriteLine(typeof(Program).Assembly.GetName().Version);
                return 0;
            }
            if (args is ["--help"])
            {
                Console.WriteLine("""
                    korda-orm-schema acquire --provider FAMILY --profile ID --connection-env NAME --output FILE
                        [--include JSON] [--exclude JSON] [--overrides FILE] [--unresolved error|record]
                        [--namespace NAME] [--rows true|false] [--mappings true|false]
                    korda-orm-schema validate --input FILE
                    korda-orm-schema generate --input FILE --output DIR [--mappings true|false] [--mapping-compilation FILE]

                    Acquire and review the snapshot explicitly. Validate and generate offline, then compile, publish and run the consumer.
                    """);
                return 0;
            }
            if (args.FirstOrDefault() == "acquire") return await acquire(AcquireOptions.Parse(args), token);
            if (args.Length == 0 || args[0] is not ("validate" or "generate") || args.Length % 2 == 0)
                throw new ArgumentException();
            var options = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 1; i < args.Length; i += 2)
            {
                if (!(args[i] == "--input" || args[0] == "generate" &&
                    args[i] is "--output" or "--mapping-compilation" or "--mappings") ||
                    string.IsNullOrWhiteSpace(args[i + 1]) || args[i + 1].StartsWith("--", StringComparison.Ordinal) ||
                    !options.TryAdd(args[i], args[i + 1])) throw new ArgumentException();
            }
            if (!options.TryGetValue("--input", out var input) || args[0] == "generate" && !options.ContainsKey("--output"))
                throw new ArgumentException();
            var result = SchemaSnapshotCodec.Read(await File.ReadAllBytesAsync(input, token));
            foreach (var diagnostic in result.Diagnostics.OrderBy(d => d.JsonPointer, StringComparer.Ordinal).ThenBy(d => d.Code, StringComparer.Ordinal))
                Console.Error.WriteLine($"{diagnostic.Code} {diagnostic.JsonPointer}");
            if (result.Snapshot is not { } snapshot) return 2;
            if (args[0] == "generate")
            {
                bool mappings = options.GetValueOrDefault("--mappings") switch
                {
                    "true" => true, "false" => false, null => snapshot.Generation.GenerateMappings, _ => throw new ArgumentException()
                };
                string? response = options.GetValueOrDefault("--mapping-compilation");
                if (mappings != (response != null) || mappings && !snapshot.Generation.GenerateRows) throw new ArgumentException();
                var effective = snapshot with { Generation = snapshot.Generation with { GenerateMappings = mappings } };
                GenerateCommand.Run(effective, response, options["--output"], input, token);
            }
            Console.WriteLine(args[0] == "validate" ? "Valid schema." : "Generated schema sources.");
            return 0;
        }
        catch (OperationCanceledException) { return 130; }
        catch (SchemaGenerationException error) { Console.Error.WriteLine(error.Code); return 2; }
        catch (SchemaValidationException error)
        {
            foreach (var diagnostic in error.Diagnostics) Console.Error.WriteLine($"{diagnostic.Code} {diagnostic.JsonPointer}");
            return error.Diagnostics.Any(d => d.Code == "ORMSCHEMA008") ? 3 : 2;
        }
        catch (Exception error) when (error is ArgumentException or IOException or UnauthorizedAccessException or InvalidOperationException or System.Text.Json.JsonException or BadImageFormatException)
        {
            Console.Error.WriteLine("Invalid command, schema input, mapping compilation or output destination.");
            return 2;
        }
    }
}
