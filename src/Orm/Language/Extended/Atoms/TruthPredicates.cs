using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>The connective used to join an ordered collection of SQL conditions.</summary>
public enum ConditionOperator
{
    /// <summary>Logical conjunction.</summary>
    And,
    /// <summary>Logical disjunction.</summary>
    Or,
    /// <summary>Exclusive disjunction.</summary>
    Xor
}

public static partial class Sql
{
    /// <summary>Combines a fixed ordered collection of conditions with the declared operator.</summary>
    public static Condition Condition(ConditionOperator operation, params Condition[] conditions) => operation switch
    {
        ConditionOperator.And => And(conditions), ConditionOperator.Or => Or(conditions), ConditionOperator.Xor => Xor(conditions),
        _ => throw SqlSemanticBuilder.UnsupportedType("Condition.Operator")
    };

    /// <summary>Snapshots a finite collection and combines its conditions in enumeration order.</summary>
    public static Condition Condition(ConditionOperator operation, IEnumerable<Condition> conditions) =>
        Condition(operation, conditions.ToArray());

    /// <summary>Compares each field with its bound map value using ordinary SQL equality.</summary>
    public static Condition Condition<T>(IEnumerable<KeyValuePair<Field<T>, T>> entries)
    {
        var condition = NoCondition();
        foreach (var (field, value) in entries) condition = condition.And(field.Eq(value));
        return condition;
    }

    /// <summary>Negates a nullable Boolean field, retaining SQL UNKNOWN.</summary>
    public static Field<bool?> Not(Field<bool?> value) => new(value.Type, SqlSemanticBuilder.Not(value.Node), value.Captured);

    /// <summary>Negates a Boolean field.</summary>
    public static Field<bool> Not(Field<bool> value) => new(value.Type, SqlSemanticBuilder.Not(value.Node), value.Captured);
}

public static partial class FieldOperations
{
    /// <summary>Tests a Boolean, numeric one, or the source's affirmative text values for SQL equality.</summary>
    public static Condition IsTrue<T>(this Field<T> field) => TruthPredicate(field, true);

    /// <summary>Tests a Boolean, numeric zero, or the source's negative text values for SQL equality.</summary>
    public static Condition IsFalse<T>(this Field<T> field) => TruthPredicate(field, false);

    private static Condition TruthPredicate<T>(Field<T> field, bool positive)
    {
        if (field.TypeDescriptor.Facets.Domain is not null) throw SqlSemanticBuilder.UnsupportedType("IsTrue.Type");
        SqlNode node;
        switch (field.TypeDescriptor.Id.Value)
        {
            case "boolean":
                node = SqlSemanticBuilder.Compare(ComparisonKind.Eq, field.Node, Sql.Literal(positive).Node);
                break;
            case "int16": case "int32": case "int64": case "uint64": case "float32": case "float64": case "decimal":
                node = SqlSemanticBuilder.Compare(ComparisonKind.Eq, field.Node, Sql.Literal(positive ? 1 : 0).Node);
                break;
            case "text":
                // jOOQ Convert.TRUE_VALUES and FALSE_VALUES compare using the field's own collation.
                string[] words = positive
                    ? ["1", "1.0", "1E0", "1e0", "y", "Y", "yes", "YES", "true", "TRUE", "t", "T", "on", "ON", "enabled", "ENABLED"]
                    : ["0", "0.0", "0E0", "0e0", "n", "N", "no", "NO", "false", "FALSE", "f", "F", "off", "OFF", "disabled", "DISABLED"];
                var items = ImmutableArray.CreateBuilder<SqlNode>(1 + words.Length);
                items.Add(field.Node);
                foreach (var word in words) items.Add(Sql.Literal(word).Node);
                node = new PredicateNode(PredicateOperation.InFields, items.MoveToImmutable(), PatternQuantifier.One, null);
                break;
            default: throw SqlSemanticBuilder.UnsupportedType("IsTrue.Type");
        }
        return new(node, field.Captured);
    }
}
