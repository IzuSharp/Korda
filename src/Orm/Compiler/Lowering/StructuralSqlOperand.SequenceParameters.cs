using System.Numerics;
using Korda.Orm.Compiler.Analysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private StructuralDdlBuilder.SequenceParameter ReadSequenceParameter(IOperation input)
    {
        var local = input as ILocalReferenceOperation;
        var source = local is null ? input : NameInspectionLiteral.UnchangedLocalInitializer(local);
        if (source is not IInvocationOperation factory || matcher.Match(factory.TargetMethod).Binding is not
            { DocumentationId: "M:Korda.Orm.Sql.Param``1(System.String,Korda.Orm.SqlType{``0})", OperationId: "atom.a02.param",
              ReplayRecipeId: "Korda.Orm.Sql.Param" } binding ||
            factory.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value.ConstantValue is not { HasValue: true, Value: string name })
            throw new Unproved(input, "ORMPC004", "The sequence option needs a declared parameter with a closed name and type.");

        var operand = factory.Arguments.Single(a => a.Parameter!.Ordinal == 1);
        if (Read(operand.Value, operand.Parameter!.Type) is not SqlTypeDescriptor type)
            throw new Unproved(operand.Value, "ORMPC004", "The sequence handle needs a known integral descriptor.");

        if (local is null) InlineParameters.Add(factory);
        else TableReads.Add(local);
        recipes.Add(binding.ReplayRecipeId);
        var id = new SlotId(-1L - factory.Syntax.SpanStart);
        if (type.ClrType == typeof(short)) return Make<short>();
        if (type.ClrType == typeof(int)) return Make<int>();
        if (type.ClrType == typeof(long)) return Make<long>();
        if (type.ClrType == typeof(sbyte)) return Make<sbyte>();
        if (type.ClrType == typeof(byte)) return Make<byte>();
        if (type.ClrType == typeof(ushort)) return Make<ushort>();
        if (type.ClrType == typeof(uint)) return Make<uint>();
        if (type.ClrType == typeof(ulong)) return Make<ulong>();
        if (type.ClrType == typeof(BigInteger)) return Make<BigInteger>();
        throw new Unproved(input, "ORMPC004", "The sequence parameter has no proved CLR integer carrier.");

        StructuralDdlBuilder.SequenceParameter Make<T>() where T : struct, IBinaryInteger<T> =>
            StructuralDdlBuilder.Parameter(new Param<T>(id, name, new SqlType<T>(type)));
    }
}
