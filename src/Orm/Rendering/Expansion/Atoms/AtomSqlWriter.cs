namespace Korda.Orm;

// Pattern grammar and escaped LIKE content follow Like, Contains, StartsWith, EndsWith and
// RegexpLike at the reviewed jOOQ pin. Every user operand is emitted through the active visitor.
internal static partial class AtomSqlWriter
{
    internal static bool TryWrite(SqlNode node, ISqlWriter w)
    {
        if (node is LiteralNode literal && (IntegerLiteralWriter.TryWrite(literal, w) || DocumentLiteralWriter.TryWrite(literal, w) || TemporalLiteralWriter.TryWrite(literal, w))) return true;
        if (ScalarPredicateWriter.TryWrite(node, w) || WriteConditional(node, w) || WriteFunction(node, w) || WriteRange(node, w)) return true;
        if (node is NoConditionNode) { w.Write("TRUE"); return true; }
        if (node is CollatedNode collation)
        {
            if (w.Profile.Family != DatabaseFamily.PostgreSql && collation.Collation.Segments.Length != 1)
                throw Unsupported(w, "collation.qualification");
            w.Write("(("); w.Visit(collation.Value, 0); w.Write(") COLLATE " + w.Identifier(collation.Collation) + ")");
            return true;
        }
        if (node is DefaultNode)
        {
            if (w.Profile.Family == DatabaseFamily.Sqlite) throw Unsupported(w, "value.default");
            w.Write("DEFAULT");
            return true;
        }
        if (node is TryCastNode cast)
        {
            if (w.Profile.Family != DatabaseFamily.PostgreSql || w.Profile.MinimumVersion.Major < 16)
                throw Unsupported(w, "cast.try");
            string target = cast.ResultType.Id.Value switch
            {
                "int16" => "smallint", "int32" => "integer", "int64" => "bigint",
                _ => throw Unsupported(w, "cast.try")
            };
            SqlSemanticBuilder.RequireDuplicable(cast.Value, "cast.try.repeat", w.Profile);
            w.Write("CAST(CASE WHEN pg_catalog.pg_input_is_valid("); w.Visit(cast.Value, 0);
            w.Write(", '" + target + "') THEN CAST("); w.Visit(cast.Value, 0);
            w.Write(" AS text) END AS " + target + ")");
            return true;
        }
        if (node is LikeNode like)
        {
            WritePattern(new(like.Negated ? PredicateOperation.NotLike : PredicateOperation.Like, [like.Value, like.Pattern],
                PatternQuantifier.One, like.Escape), w);
            return true;
        }
        if (node is not PredicateNode p) return false;
        switch (p.Operation)
        {
            case PredicateOperation.Xor:
                w.Write("((NOT ("); w.Visit(p.Arguments[0], 0); w.Write(")) <> (NOT ("); w.Visit(p.Arguments[1], 0); w.Write(")))");
                return true;
            case PredicateOperation.Like:
            case PredicateOperation.NotLike:
            case PredicateOperation.BinaryLike:
            case PredicateOperation.BinaryNotLike:
            case PredicateOperation.LikeIgnoreCase:
            case PredicateOperation.Similar:
            case PredicateOperation.NotSimilar:
            case PredicateOperation.Regex:
            case PredicateOperation.Contains:
            case PredicateOperation.StartsWith:
            case PredicateOperation.EndsWith:
            case PredicateOperation.ContainsIgnoreCase:
            case PredicateOperation.StartsWithIgnoreCase:
            case PredicateOperation.EndsWithIgnoreCase:
            case PredicateOperation.EqualIgnoreCase:
                WritePattern(p, w);
                return true;
            default:
                return false;
        }
    }

    private static void WritePattern(PredicateNode p, ISqlWriter w)
    {
        var profile = w.Profile.Family;
        bool postgres = profile == DatabaseFamily.PostgreSql;
        bool mysql = profile is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        var op = p.Operation;
        bool contains = op is PredicateOperation.Contains or PredicateOperation.ContainsIgnoreCase;
        bool starts = op is PredicateOperation.StartsWith or PredicateOperation.StartsWithIgnoreCase;
        bool ends = op is PredicateOperation.EndsWith or PredicateOperation.EndsWithIgnoreCase;
        bool folded = op is PredicateOperation.ContainsIgnoreCase or PredicateOperation.StartsWithIgnoreCase
            or PredicateOperation.EndsWithIgnoreCase or PredicateOperation.LikeIgnoreCase or PredicateOperation.EqualIgnoreCase;
        if (op is PredicateOperation.BinaryLike or PredicateOperation.BinaryNotLike && !postgres && !mysql)
            throw Unsupported(w, "pattern.binary");
        if (op is PredicateOperation.Similar or PredicateOperation.NotSimilar && !postgres)
            throw Unsupported(w, "pattern.similar");
        if (op == PredicateOperation.Regex && !postgres && !mysql)
            throw Unsupported(w, "pattern.regex");
        bool quantified = p.Quantifier != PatternQuantifier.One;
        if (quantified && (!postgres || p.Escape.HasValue || op is PredicateOperation.Similar or PredicateOperation.NotSimilar))
        {
            if (p.Arguments[1] is QueryNode) w.Visit(QuantifiedPatterns.Lower(p, w.Profile), 0);
            else if (p.Arguments[1] is FunctionNode { Function: FunctionId.Array } array)
            {
                if (array.Arguments is [QueryNode query])
                    w.Visit(QuantifiedPatterns.Lower(p with { Arguments = [p.Arguments[0], query] }, w.Profile), 0);
                else
                    WriteFixedQuantifier(p.Arguments[0], array, p.Quantifier == PatternQuantifier.Any,
                        element => p with { Arguments = [p.Arguments[0], element], Quantifier = PatternQuantifier.One }, w);
            }
            else if (postgres) w.Visit(QuantifiedPatterns.LowerArray(p, w.Profile), 0);
            else throw Unsupported(w, "comparison.quantified-array.storage");
            return;
        }

        string token = op switch
        {
            PredicateOperation.Regex => postgres ? " ~ " : " REGEXP ",
            PredicateOperation.EqualIgnoreCase => " = ",
            PredicateOperation.NotLike or PredicateOperation.BinaryNotLike => " NOT LIKE ",
            PredicateOperation.Similar => " SIMILAR TO ",
            PredicateOperation.NotSimilar => " NOT SIMILAR TO ",
            _ when folded && postgres => " ILIKE ",
            _ => " LIKE "
        };
        bool lower = folded && (!postgres || op == PredicateOperation.EqualIgnoreCase);
        w.Write("(");
        VisitFolded(p.Arguments[0], lower, w);
        w.Write(token);
        if (quantified)
        {
            w.Write(p.Quantifier == PatternQuantifier.Any ? "ANY (" : "ALL (");
            w.Visit(p.Arguments[1], 0);
            w.Write(")");
        }
        else if (contains || starts || ends)
        {
            w.Write(mysql ? "CONCAT(" : "(");
            string join = mysql ? ", " : " || ";
            if (contains || ends) w.Write("'%'"+join);
            w.Write("REPLACE(REPLACE(REPLACE("); VisitFolded(p.Arguments[1], lower, w);
            w.Write(", '!', '!!'), '%', '!%'), '_', '!_')");
            if (contains || starts) w.Write(join+"'%'");
            w.Write(") ESCAPE '!'");
        }
        else
        {
            VisitFolded(p.Arguments[1], lower, w);
            if (p.Escape is char escape)
            {
                w.Write(" ESCAPE ");
                w.Visit(new LiteralNode(new TypedLiteral.TextValue(escape.ToString()), SqlTypes.Text.Descriptor), 0);
            }
        }
        w.Write(")");
    }

    private static void VisitFolded(SqlNode operand, bool lower, ISqlWriter w)
    {
        if (lower) w.Write("LOWER(");
        w.Visit(operand, 0);
        if (lower) w.Write(")");
    }

    private static KordaOrmException Unsupported(ISqlWriter w, string rule) =>
        new("KORM-DIALECT-001", rule, "The active profile has no exact grammar for this operation.") { Profile = w.Profile };
}
