namespace Korda.Orm.ScalarTests;

internal static partial class Program
{
    private static void VerifyVendorArguments<T>(string sourceId, Field<T> field, SqlNode?[] originalFields)
    {
        if (field.Node is not FunctionNode f || f.Arguments.Length != originalFields.Length)
            throw new InvalidOperationException(sourceId);
        var slots = new HashSet<SlotId>();
        for (int i = 0; i < f.Arguments.Length; i++)
        {
            if (f.Arguments[i] is not ParameterNode p || p.Type != SqlTypes.Binary.Descriptor || !slots.Add(p.Slot) ||
                originalFields[i] is { } original && !ReferenceEquals(original, p))
                throw new InvalidOperationException("Invalid binary argument source for " + sourceId);
            var visitor = new BinaryVisitor();
            field.Captured.Accept(new ParameterOccurrence(p.Slot, -1, i, "arg", p.Type), visitor);
            ReadOnlySpan<byte> expected = i == 0 ? [0, 255] : [1, 2, 3];
            if (visitor.Value is null || !visitor.Value.AsSpan().SequenceEqual(expected))
                throw new InvalidOperationException("Reordered or unfrozen binary payload for " + sourceId);
        }
    }

    private sealed class BinaryVisitor : IParameterValueVisitor
    {
        internal byte[]? Value { get; private set; }
        public void Visit<T>(SqlType<T> type, T value, ParameterOccurrence occurrence) => Value = value as byte[];
    }
}
