using System.Collections.Concurrent;

namespace Korda.Orm.Execution;

/// <summary>Resolves statically generated captures by exact closed CLR type.</summary>
public static class RawParameterBindings
{
    private sealed record Binding(string Identity, Func<object, RawParameters> Capture);
    private static readonly ConcurrentDictionary<RuntimeTypeHandle, Binding> Bindings = new();

    /// <summary>Registers a closed capture delegate. The witness supplies type inference.</summary>
    public static void RegisterGenerated<TArgs>(string bindingIdentity, Func<TArgs> typeWitness, Func<TArgs, RawParameters> capture)
    {
        ArgumentNullException.ThrowIfNull(typeWitness);
        ArgumentNullException.ThrowIfNull(capture);
        if (bindingIdentity is not { Length: 64 } || bindingIdentity.Any(c => !(char.IsAsciiDigit(c) || c is >= 'a' and <= 'f')))
            throw new ArgumentException("Expected a lowercase SHA-256 digest.", nameof(bindingIdentity));
        var entry = Bindings.GetOrAdd(typeof(TArgs).TypeHandle, new Binding(bindingIdentity, value => capture((TArgs)value)));
        if (entry.Identity != bindingIdentity)
            throw new KordaOrmException("KORM-RAW-003", "Register", $"Conflicting Raw bindings {entry.Identity} and {bindingIdentity}.");
    }

    internal static RawParameters Capture(object? value) => value switch
    {
        null => RawParameters.Empty,
        RawParameters bag => bag.Completed(),
        _ when Bindings.TryGetValue(value.GetType().TypeHandle, out var binding) => binding.Capture(value).Completed(),
        _ => throw new KordaOrmException("KORM-RAW-001", "Capture", "No generated Raw parameter binder for this type.")
    };
}
