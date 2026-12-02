namespace Korda.Orm;

internal static class ArithmeticScalarWriter
{
    internal static void Write(ArithmeticNode node, ISqlWriter writer)
    {
        bool unary = node.Operation is ArithmeticKind.Negate or ArithmeticKind.Abs;
        if (unary != (node.Right is null))
            throw new KordaOrmException("KORM-QUERY-002", "Arithmetic", "Invalid operand count for the arithmetic operation.");
        if (unary)
        {
            bool exactDecimal = node.Operation == ArithmeticKind.Abs && node.ResultType.Id == SqlTypes.Decimal.Descriptor.Id;
            if (exactDecimal && writer.Profile.Family == DatabaseFamily.Sqlite)
                throw ExpansionSelect.Unsupported(writer.Profile, "sqlite.arithmetic.decimal-abs.no-exact-numeric");
            if (node.Operation == ArithmeticKind.Negate && node.ResultType.Id == SqlTypes.Int64.Descriptor.Id &&
                writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
            {
                // Unary minus can expose DECIMAL on the text protocol. Signed multiplication keeps BIGINT
                // on both transports and still raises the database overflow for Int64.MinValue.
                writer.Write("(CAST(-1 AS SIGNED) * CAST(");
                writer.Visit(node.Left, 0);
                writer.Write(" AS SIGNED))");
                return;
            }
            writer.Write(node.Operation == ArithmeticKind.Abs ? "ABS(" : "(-");
            WriteOperand(node.Left, writer);
            writer.Write(")");
            return;
        }
        if (node.Operation == ArithmeticKind.IntegerDivide && writer.Profile.Family == DatabaseFamily.MySql)
        {
            // MySQL's signed BIGINT division rejects even Int64.MinValue DIV 1. The DECIMAL overload
            // handles the full input range and still reports overflow when the quotient exceeds Int64.
            writer.Write("(CAST(");
            writer.Visit(node.Left, 0);
            writer.Write(" AS DECIMAL(20,0)) DIV ");
            writer.Visit(node.Right!, 0);
            writer.Write(")");
            return;
        }
        var token = node.Operation switch
        {
            ArithmeticKind.Add => " + ",
            ArithmeticKind.Subtract => " - ",
            ArithmeticKind.Multiply => " * ",
            ArithmeticKind.Divide => " / ",
            ArithmeticKind.IntegerDivide when writer.Profile.Family == DatabaseFamily.MariaDb => " DIV ",
            ArithmeticKind.IntegerDivide => " / ",
            ArithmeticKind.Modulo => " % ",
            _ => throw new KordaOrmException("KORM-QUERY-002", "Arithmetic", "Unknown arithmetic operation.")
        };
        writer.Write("(");
        WriteOperand(node.Left, writer);
        writer.Write(token);
        WriteOperand(node.Right!, writer);
        writer.Write(")");
    }

    private static void WriteOperand(SqlNode operand, ISqlWriter writer)
    {
        // A prepared parameter or a text-protocol NULL otherwise loses its DECIMAL result metadata.
        if (operand is ParameterNode { Type.Id.Value: "decimal" } &&
            writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
        {
            writer.Write("CAST(");
            writer.Visit(operand, 0);
            writer.Write(" AS DECIMAL(65,28))");
            return;
        }
        writer.Visit(operand, 0);
    }
}
