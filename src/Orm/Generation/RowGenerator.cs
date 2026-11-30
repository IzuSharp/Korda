using Korda.Orm.Generation.Discovery;
using Korda.Orm.Generation.Emission;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Generation;

/// <summary>Generates static ORM mappings and roots the registrars required by the consumer.</summary>
[Generator(LanguageNames.CSharp)]
public sealed partial class RowGenerator : IIncrementalGenerator
{
    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var registrations = context.CompilationProvider.Select(
            static (compilation, cancellation) => ReferencedMappingResolver.Resolve(compilation, cancellation));

        context.RegisterSourceOutput(registrations, static (output, resolved) =>
        {
            foreach (var error in resolved.Errors)
                output.ReportDiagnostic(error);
            if (!resolved.Registrars.IsEmpty)
                output.AddSource("KordaOrm.Registration.g.cs", RegistrationWriter.Emit(resolved.Registrars));
        });

        InitializeRaw(context);
    }

    static partial void InitializeRaw(IncrementalGeneratorInitializationContext context);
}
