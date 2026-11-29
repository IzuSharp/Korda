using System.Reflection;

// Exercise the build-time classifier against real interface mappings and CLR operator signatures.
internal static class ClrMetadataCases
{
    private sealed class EqualityProbe : IEquatable<EqualityProbe>
    {
        public bool Equals(EqualityProbe? other) => ReferenceEquals(this, other);
        public bool Equals(int sqlOperand) => false;
        public bool Equals<T>(EqualityProbe? other) => false;
        public override bool Equals(object? other) => ReferenceEquals(this, other);
        public override int GetHashCode() => base.GetHashCode();
        public static bool operator ==(EqualityProbe? left, EqualityProbe? right) => ReferenceEquals(left, right);
        public static bool operator !=(EqualityProbe? left, EqualityProbe? right) => !ReferenceEquals(left, right);
        public static bool operator ==(EqualityProbe? left, int sqlOperand) => false;
        public static bool operator !=(EqualityProbe? left, int sqlOperand) => true;
    }

    private sealed class ExplicitProbe : IEquatable<ExplicitProbe>
    {
        bool IEquatable<ExplicitProbe>.Equals(ExplicitProbe? other) => ReferenceEquals(this, other);
        public bool Equals(ExplicitProbe? other) => false;
    }

    internal static void Verify(Func<MethodInfo, Type, bool> classify)
    {
        var owner = typeof(EqualityProbe);
        foreach (var method in owner.GetMethods(BindingFlags.Public | BindingFlags.Instance |
            BindingFlags.Static | BindingFlags.DeclaredOnly))
        {
            bool expected = !method.IsGenericMethod && !method.GetParameters().Any(p => p.ParameterType == typeof(int));
            if (classify(method, owner) != expected)
                throw new InvalidOperationException($"Incorrect CLR metadata classification for {method}.");
        }

        owner = typeof(ExplicitProbe);
        var lookalike = owner.GetMethod(nameof(object.Equals), [owner])!;
        if (classify(lookalike, owner))
            throw new InvalidOperationException("The public lookalike is distinct from the explicit IEquatable implementation.");
    }
}
