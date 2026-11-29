namespace Korda.Orm;

/// <summary>A nonreturning SQL mutation.</summary>
public abstract class Mutation : IStatementPart
{
    SqlNode IStatementPart.StatementNode => Node;
    ParameterValues IStatementPart.StatementCaptures => Captured;
    ResultShape? IStatementPart.DeclaredResult => null;

    internal DmlNode Node { get; }
    internal ParameterValues Captured { get; }
    internal Mutation(DmlNode node, ParameterValues captured) => (Node, Captured) = (node, captured);
}

/// <summary>An immutable INSERT construction.</summary>
public sealed class InsertBuilder : Mutation
{
    internal InsertBuilder(InsertNode node, ParameterValues captured) : base(node, captured) { }
}

/// <summary>An immutable UPDATE construction.</summary>
public sealed class UpdateBuilder : Mutation
{
    internal UpdateBuilder(UpdateNode node, ParameterValues captured) : base(node, captured) { }
}

/// <summary>An immutable DELETE construction.</summary>
public sealed class DeleteBuilder : Mutation
{
    internal DeleteBuilder(DeleteNode node, ParameterValues captured) : base(node, captured) { }
}

/// <summary>A SQL mutation with a typed result projection.</summary>
public sealed class ReturningMutation<T> : IStatementPart
{
    SqlNode IStatementPart.StatementNode => Node;
    ParameterValues IStatementPart.StatementCaptures => Captured;
    ResultShape? IStatementPart.DeclaredResult => Projection.Shape;

    internal DmlNode Node { get; }
    internal ParameterValues Captured { get; }
    /// <summary>The fields and shape produced by this operation.</summary>
    public Projection<T> Projection { get; }
    internal ReturningMutation(DmlNode node, ParameterValues captured, Projection<T> projection) =>
        (Node, Captured, Projection) = (node, captured, projection);
}

/// <summary>A column and the expression assigned to it.</summary>
public sealed class Assignment
{
    internal AssignmentNode Node { get; }
    internal ParameterValues Captured { get; }
    internal Assignment(AssignmentNode node, ParameterValues captured) => (Node, Captured) = (node, captured);
}

/// <summary>The conflict target of an INSERT awaiting its conflict action.</summary>
public sealed class ConflictBuilder
{
    internal InsertNode Node { get; }
    internal ConflictTargetNode Target { get; }
    internal ParameterValues Captured { get; }
    internal ConflictBuilder(InsertNode node, ConflictTargetNode target, ParameterValues captured) =>
        (Node, Target, Captured) = (node, target, captured);
}

/// <summary>A completed SQL data-definition command.</summary>
public sealed class DdlCommand : IStatementPart
{
    SqlNode IStatementPart.StatementNode => Node;
    ParameterValues IStatementPart.StatementCaptures => Captured;
    ResultShape? IStatementPart.DeclaredResult => null;

    internal DdlCommandNode Node { get; }
    internal ParameterValues Captured { get; }
    internal DdlCommand(DdlCommandNode node, ParameterValues captured) => (Node, Captured) = (node, captured);
}

// Transient schema declaration for inspecting a sequence builder. Its fields are never statement parameters.
internal interface IDdlSequenceDeclaration { }

/// <summary>An immutable data-definition builder for a closed verb and object pair.</summary>
public sealed class DdlBuilder<TVerb, TObject>
{
    internal DdlCommandNode Node { get; }
    internal ParameterValues Captured { get; }
    // Runtime-only callback of the source's dynamic view-naming overload. Never carried by DdlCommand.
    internal Func<IField, int, SqlName>? ViewOutputName { get; }
    internal IDdlSequenceDeclaration? SequenceSource { get; }
    internal DdlBuilder(DdlCommandNode node, ParameterValues captured, Func<IField, int, SqlName>? viewOutputName = null,
        IDdlSequenceDeclaration? sequenceSource = null) =>
        (Node, Captured, ViewOutputName, SequenceSource) = (node, captured, viewOutputName, sequenceSource);
}
