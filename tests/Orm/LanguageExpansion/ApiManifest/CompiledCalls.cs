using System.Reflection;
using System.Reflection.Emit;

// Build-time reference inspection only. Resolve operands as metadata tokens, keeping overloads
// and assemblies distinct. Iterator bodies and cached function delegates are part of the graph.
internal sealed class CompiledCalls
{
    private readonly Dictionary<(Module, int), int> ordinals;
    internal string[] Names { get; }
    internal int[][] Children { get; }
    internal int Id(MethodBase method) => ordinals[(method.Module, method.MetadataToken)];

    internal CompiledCalls(Assembly[] assemblies)
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public |
            BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var members = assemblies.SelectMany(a => a.GetTypes()).SelectMany(t =>
            t.GetMethods(flags).Cast<MethodBase>().Concat(t.GetConstructors(flags))).ToArray();
        ordinals = members.Select((member, index) => (member, index))
            .ToDictionary(pair => (pair.member.Module, pair.member.MetadataToken), pair => pair.index);
        Names = members.Select(m => m.DeclaringType!.FullName + "." + m.Name).ToArray();
        Children = members.Select(ChildrenOf).ToArray();
    }

    private static readonly Dictionary<ushort, OperandType> Operands = typeof(OpCodes)
        .GetFields(BindingFlags.Static | BindingFlags.Public).Where(f => f.FieldType == typeof(OpCode))
        .Select(f => (OpCode)f.GetValue(null)!)
        .ToDictionary(op => unchecked((ushort)op.Value), op => op.OperandType);

    private int[] ChildrenOf(MethodBase member)
    {
        var bytes = member.GetMethodBody()?.GetILAsByteArray();
        if (bytes is null) return [];
        var children = new HashSet<int>();
        var declaring = member.DeclaringType;
        var ownerParameters = declaring is { IsGenericType: true } ? declaring.GetGenericArguments() : null;
        var methodParameters = member.IsGenericMethod ? member.GetGenericArguments() : null;
        for (int offset = 0; offset < bytes.Length;)
        {
            ushort code = bytes[offset++];
            if (code == 0xfe) code = (ushort)(0xfe00 | bytes[offset++]);
            var operand = Operands[code];
            if (operand == OperandType.InlineMethod)
            {
                var target = member.Module.ResolveMethod(BitConverter.ToInt32(bytes, offset), ownerParameters, methodParameters);
                if (target is not null && ordinals.TryGetValue((target.Module, target.MetadataToken), out int id))
                    children.Add(id);
            }
            offset += operand switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(bytes, offset),
                _ => 4
            };
        }
        return children.Order().ToArray();
    }
}
