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
            writer.Write(node.Operation == ArithmeticKind.Abs ? "ABS(" : "(-");
            writer.Visit(node.Left, 0);
            writer.Write(")");
            return;
        }
        var token = node.Operation switch
        {
            ArithmeticKind.Add => " + ",
            ArithmeticKind.Subtract => " - ",
            ArithmeticKind.Multiply => " * ",
            ArithmeticKind.Divide => " / ",
            ArithmeticKind.IntegerDivide when writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb => " DIV ",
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
