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
            // MySQL-family servers infer DOUBLE for an untyped prepared ABS(?) argument.
            bool castDecimal = exactDecimal && node.Left is ParameterNode &&
                writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
            writer.Write(node.Operation == ArithmeticKind.Abs ? "ABS(" : "(-");
            if (castDecimal) writer.Write("CAST(");
            writer.Visit(node.Left, 0);
            if (castDecimal) writer.Write(" AS DECIMAL(65,28))");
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
        writer.Visit(node.Left, 0);
        writer.Write(token);
        writer.Visit(node.Right!, 0);
        writer.Write(")");
    }
}
