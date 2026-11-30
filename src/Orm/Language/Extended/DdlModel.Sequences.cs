using D = Korda.Orm.Ddl;

namespace Korda.Orm;

public static partial class DdlModel
{
    private sealed record SequenceSource(IDdlSourceDeclaration? Target, DefineSequence Options, ParameterValues Captured, DdlAction? Active)
        : IDdlSourceDeclaration;

    private static SequenceSource? SequenceModel<V>(DdlBuilder<V, D.Sequence> b) =>
        b.SourceDeclaration is SequenceSource model && ReferenceEquals(model.Active, b.Node.Actions.SingleOrDefault()) ? model : null;

    private static DefineSequence SequenceState<V>(DdlBuilder<V, D.Sequence> b) => SequenceModel(b)?.Options ?? b.Node.Actions switch
    {
        [DefineSequence s] => s,
        [RenameObject rename] => DdlOperations.EmptySequence() with { RenameTo = rename.NewName },
        [RestartSequence restart] => DdlOperations.EmptySequence() with { Restart = restart.WithValue is null, RestartWith = restart.WithValue },
        [] when b.Node.Verb == DdlVerb.Alter => DdlOperations.EmptySequence(),
        _ => throw DdlOperations.Invalid("A CREATE or ALTER sequence declaration is required.")
    };

    private static IEnumerable<SqlNode> SequenceInputs(DefineSequence s) =>
        new[] { s.Start.Value, s.Increment.Value, s.Min.Value, s.Max.Value, s.Cache.Value, s.RestartWith }.OfType<SqlNode>();

    private static DdlBuilder<V, D.Sequence> SequenceCopy<V>(DdlBuilder<V, D.Sequence> b, DefineSequence s, ParameterValues? captured = null)
    {
        var prior = SequenceModel(b)?.Captured ?? b.Captured;
        var inputs = captured is null ? prior : ParameterValues.MergeCaptured(prior, captured);
        var all = ModelCaptures.From(inputs, SequenceInputs(s));
        if (b.Node.Verb != DdlVerb.Alter)
            return new(b.Node with { Actions = [s] }, all, sourceDeclaration: b.SourceDeclaration);
        DdlAction? active = s switch
        {
            { RenameTo: { } target } => new RenameObject(b.Node.Name!, target),
            { Restart: true, RestartWith: not null } => s with { RestartWith = null },
            _ when s == DdlOperations.EmptySequence() => null,
            _ => s
        };
        var applied = active is DefineSequence options ? ModelCaptures.From(all, SequenceInputs(options)) : ParameterValues.Empty;
        var targetDeclaration = b.SourceDeclaration is SequenceSource old ? old.Target : b.SourceDeclaration;
        return new(b.Node with { Actions = active is null ? [] : [active] }, applied,
            sourceDeclaration: new SequenceSource(targetDeclaration, s, all, active));
    }

    /// <summary>Recovers the sequence declaration and its schema options after checking the requested SQL type.</summary>
    public static SqlSequence<T> GetSequence<V,T>(this DdlBuilder<V, D.Sequence> b, SqlType<T> type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (type.Descriptor != (b.Node.DeclaredSequenceType ?? SqlTypes.Int64.Descriptor))
            throw DdlOperations.Invalid("The requested type differs from the sequence declaration.");
        var target = b.SourceDeclaration is SequenceSource model ? model.Target : b.SourceDeclaration;
        return target is SqlSequence<T> declared ? declared : Sql.Sequence(b.Node.Name!, type);
    }

    /// <summary>Replaces the sequence declaration while retaining the statement's independently selected options.</summary>
    public static DdlBuilder<V, D.Sequence> WithSequence<V,T>(this DdlBuilder<V, D.Sequence> b, SqlSequence<T> sequence)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        var command = Target(b, sequence.Name).Node with { DeclaredSequenceType = sequence.Type.Descriptor };
        if (command.Verb == DdlVerb.Alter)
            foreach (var field in SequenceInputs(SequenceState(b)))
                DdlOperations.SequenceOperand(command, SqlSemanticBuilder.RelationalFieldType(field)!, field);
        var source = SequenceModel(b);
        return new(command, b.Captured, sourceDeclaration: source is null ? sequence :
            source with { Target = sequence, Active = command.Actions.SingleOrDefault() });
    }

    private static SqlFieldOperand? ReadOption<V>(DdlBuilder<V, D.Sequence> b, SqlNode? node) =>
        node is null ? null : new(node, SequenceModel(b)?.Captured ?? b.Captured);

    private static SqlNode? ReadSequenceField<V>(DdlBuilder<V, D.Sequence> b, IField? value) => value switch
    {
        null => null,
        IFieldPayload field => DdlOperations.SequenceOperand(b.Node, value.TypeDescriptor, field.Node),
        _ => throw DdlOperations.Invalid("An integral SQL field is required.")
    };

    private static SequenceOption Option(SqlNode? value, bool no) =>
        new(value is not null ? DdlSequenceChoice.Explicit : no ? DdlSequenceChoice.None : DdlSequenceChoice.Unspecified, value)
        { AlsoNo = value is not null && no };

    /// <summary>Gets the explicit AS type of the sequence.</summary>
    public static SqlTypeDescriptor? GetDataType(this DdlBuilder<D.Create, D.Sequence> b) => SequenceState(b).Type;

    /// <summary>Replaces or clears the explicit AS type of the sequence.</summary>
    public static DdlBuilder<D.Create, D.Sequence> WithDataType(this DdlBuilder<D.Create, D.Sequence> b, SqlTypeDescriptor? type)
    {
        if (type is not null && type != SqlTypes.Int16.Descriptor && type != SqlTypes.Int32.Descriptor && type != SqlTypes.Int64.Descriptor)
            throw DdlOperations.Invalid("A sequence AS clause requires an integral SQL representation.");
        return SequenceCopy(b, SequenceState(b) with { Type = type });
    }

    /// <summary>Gets the independent restart flag.</summary>
    public static bool GetRestart(this DdlBuilder<D.Alter, D.Sequence> b) => SequenceState(b).Restart;

    /// <summary>Replaces the restart flag while preserving any separate restart value.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> WithRestart(this DdlBuilder<D.Alter, D.Sequence> b, bool restart) =>
        SequenceCopy(b, SequenceState(b) with { Restart = restart });

    /// <summary>Gets the independent restart value.</summary>
    public static SqlFieldOperand? GetRestartWith(this DdlBuilder<D.Alter, D.Sequence> b) => ReadOption(b, SequenceState(b).RestartWith);

    /// <summary>Replaces the restart value.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> WithRestartWith(this DdlBuilder<D.Alter, D.Sequence> b, IField? value) =>
        SequenceCopy(b, SequenceState(b) with { RestartWith = ReadSequenceField(b, value) }, (value as IFieldPayload)?.Captured);

    /// <summary>Gets the declared StartWith expression.</summary>
    public static SqlFieldOperand? GetStartWith(this DdlBuilder<D.Create, D.Sequence> b) =>
        ReadOption(b, SequenceState(b).Start.Value);

    /// <summary>Replaces or clears the StartWith expression.</summary>
    public static DdlBuilder<D.Create, D.Sequence> WithStartWith(this DdlBuilder<D.Create, D.Sequence> b, IField? value)
    {
        var state = SequenceState(b);
        return SequenceCopy(b, state with { Start = Option(ReadSequenceField(b, value), state.Start.IsNo) }, (value as IFieldPayload)?.Captured);
    }

    /// <summary>Gets the declared IncrementBy expression.</summary>
    public static SqlFieldOperand? GetIncrementBy(this DdlBuilder<D.Create, D.Sequence> b) =>
        ReadOption(b, SequenceState(b).Increment.Value);

    /// <summary>Replaces or clears the IncrementBy expression.</summary>
    public static DdlBuilder<D.Create, D.Sequence> WithIncrementBy(this DdlBuilder<D.Create, D.Sequence> b, IField? value)
    {
        var state = SequenceState(b);
        return SequenceCopy(b, state with { Increment = Option(ReadSequenceField(b, value), state.Increment.IsNo) }, (value as IFieldPayload)?.Captured);
    }

    /// <summary>Gets the declared MinValue expression.</summary>
    public static SqlFieldOperand? GetMinValue(this DdlBuilder<D.Create, D.Sequence> b) =>
        ReadOption(b, SequenceState(b).Min.Value);

    /// <summary>Replaces or clears the MinValue expression.</summary>
    public static DdlBuilder<D.Create, D.Sequence> WithMinValue(this DdlBuilder<D.Create, D.Sequence> b, IField? value)
    {
        var state = SequenceState(b);
        return SequenceCopy(b, state with { Min = Option(ReadSequenceField(b, value), state.Min.IsNo) }, (value as IFieldPayload)?.Captured);
    }

    /// <summary>Gets the independent NO MIN flag.</summary>
    public static bool GetNoMinValue(this DdlBuilder<D.Create, D.Sequence> b) => SequenceState(b).Min.IsNo;

    /// <summary>Replaces the negative flag without clearing an explicit MinValue value.</summary>
    public static DdlBuilder<D.Create, D.Sequence> WithNoMinValue(this DdlBuilder<D.Create, D.Sequence> b, bool enabled)
    {
        var state = SequenceState(b);
        return SequenceCopy(b, state with { Min = Option(state.Min.Value, enabled) });
    }

    /// <summary>Gets the declared MaxValue expression.</summary>
    public static SqlFieldOperand? GetMaxValue(this DdlBuilder<D.Create, D.Sequence> b) =>
        ReadOption(b, SequenceState(b).Max.Value);

    /// <summary>Replaces or clears the MaxValue expression.</summary>
    public static DdlBuilder<D.Create, D.Sequence> WithMaxValue(this DdlBuilder<D.Create, D.Sequence> b, IField? value)
    {
        var state = SequenceState(b);
        return SequenceCopy(b, state with { Max = Option(ReadSequenceField(b, value), state.Max.IsNo) }, (value as IFieldPayload)?.Captured);
    }

    /// <summary>Gets the independent NO MAX flag.</summary>
    public static bool GetNoMaxValue(this DdlBuilder<D.Create, D.Sequence> b) => SequenceState(b).Max.IsNo;

    /// <summary>Replaces the negative flag without clearing an explicit MaxValue value.</summary>
    public static DdlBuilder<D.Create, D.Sequence> WithNoMaxValue(this DdlBuilder<D.Create, D.Sequence> b, bool enabled)
    {
        var state = SequenceState(b);
        return SequenceCopy(b, state with { Max = Option(state.Max.Value, enabled) });
    }

    /// <summary>Gets the declared Cache expression.</summary>
    public static SqlFieldOperand? GetCache(this DdlBuilder<D.Create, D.Sequence> b) =>
        ReadOption(b, SequenceState(b).Cache.Value);

    /// <summary>Replaces or clears the Cache expression.</summary>
    public static DdlBuilder<D.Create, D.Sequence> WithCache(this DdlBuilder<D.Create, D.Sequence> b, IField? value)
    {
        var state = SequenceState(b);
        return SequenceCopy(b, state with { Cache = Option(ReadSequenceField(b, value), state.Cache.IsNo) }, (value as IFieldPayload)?.Captured);
    }

    /// <summary>Gets the independent NO CACHE flag.</summary>
    public static bool GetNoCache(this DdlBuilder<D.Create, D.Sequence> b) => SequenceState(b).Cache.IsNo;

    /// <summary>Replaces the negative flag without clearing an explicit Cache value.</summary>
    public static DdlBuilder<D.Create, D.Sequence> WithNoCache(this DdlBuilder<D.Create, D.Sequence> b, bool enabled)
    {
        var state = SequenceState(b);
        return SequenceCopy(b, state with { Cache = Option(state.Cache.Value, enabled) });
    }

    /// <summary>Gets the explicit cycle, no-cycle, or omitted choice.</summary>
    public static bool? GetCycle(this DdlBuilder<D.Create, D.Sequence> b) => SequenceState(b).Cycle;

    /// <summary>Replaces the cycle choice; null omits the clause.</summary>
    public static DdlBuilder<D.Create, D.Sequence> WithCycle(this DdlBuilder<D.Create, D.Sequence> b, bool? cycle) =>
        SequenceCopy(b, SequenceState(b) with { Cycle = cycle });

    /// <summary>Gets the declared StartWith expression.</summary>
    public static SqlFieldOperand? GetStartWith(this DdlBuilder<D.Alter, D.Sequence> b) =>
        ReadOption(b, SequenceState(b).Start.Value);

    /// <summary>Replaces or clears the StartWith expression.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> WithStartWith(this DdlBuilder<D.Alter, D.Sequence> b, IField? value)
    {
        var state = SequenceState(b);
        return SequenceCopy(b, state with { Start = Option(ReadSequenceField(b, value), state.Start.IsNo) }, (value as IFieldPayload)?.Captured);
    }

    /// <summary>Gets the declared IncrementBy expression.</summary>
    public static SqlFieldOperand? GetIncrementBy(this DdlBuilder<D.Alter, D.Sequence> b) =>
        ReadOption(b, SequenceState(b).Increment.Value);

    /// <summary>Replaces or clears the IncrementBy expression.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> WithIncrementBy(this DdlBuilder<D.Alter, D.Sequence> b, IField? value)
    {
        var state = SequenceState(b);
        return SequenceCopy(b, state with { Increment = Option(ReadSequenceField(b, value), state.Increment.IsNo) }, (value as IFieldPayload)?.Captured);
    }

    /// <summary>Gets the declared MinValue expression.</summary>
    public static SqlFieldOperand? GetMinValue(this DdlBuilder<D.Alter, D.Sequence> b) =>
        ReadOption(b, SequenceState(b).Min.Value);

    /// <summary>Replaces or clears the MinValue expression.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> WithMinValue(this DdlBuilder<D.Alter, D.Sequence> b, IField? value)
    {
        var state = SequenceState(b);
        return SequenceCopy(b, state with { Min = Option(ReadSequenceField(b, value), state.Min.IsNo) }, (value as IFieldPayload)?.Captured);
    }

    /// <summary>Gets the independent NO MIN flag.</summary>
    public static bool GetNoMinValue(this DdlBuilder<D.Alter, D.Sequence> b) => SequenceState(b).Min.IsNo;

    /// <summary>Replaces the negative flag without clearing an explicit MinValue value.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> WithNoMinValue(this DdlBuilder<D.Alter, D.Sequence> b, bool enabled)
    {
        var state = SequenceState(b);
        return SequenceCopy(b, state with { Min = Option(state.Min.Value, enabled) });
    }

    /// <summary>Gets the declared MaxValue expression.</summary>
    public static SqlFieldOperand? GetMaxValue(this DdlBuilder<D.Alter, D.Sequence> b) =>
        ReadOption(b, SequenceState(b).Max.Value);

    /// <summary>Replaces or clears the MaxValue expression.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> WithMaxValue(this DdlBuilder<D.Alter, D.Sequence> b, IField? value)
    {
        var state = SequenceState(b);
        return SequenceCopy(b, state with { Max = Option(ReadSequenceField(b, value), state.Max.IsNo) }, (value as IFieldPayload)?.Captured);
    }

    /// <summary>Gets the independent NO MAX flag.</summary>
    public static bool GetNoMaxValue(this DdlBuilder<D.Alter, D.Sequence> b) => SequenceState(b).Max.IsNo;

    /// <summary>Replaces the negative flag without clearing an explicit MaxValue value.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> WithNoMaxValue(this DdlBuilder<D.Alter, D.Sequence> b, bool enabled)
    {
        var state = SequenceState(b);
        return SequenceCopy(b, state with { Max = Option(state.Max.Value, enabled) });
    }

    /// <summary>Gets the declared Cache expression.</summary>
    public static SqlFieldOperand? GetCache(this DdlBuilder<D.Alter, D.Sequence> b) =>
        ReadOption(b, SequenceState(b).Cache.Value);

    /// <summary>Replaces or clears the Cache expression.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> WithCache(this DdlBuilder<D.Alter, D.Sequence> b, IField? value)
    {
        var state = SequenceState(b);
        return SequenceCopy(b, state with { Cache = Option(ReadSequenceField(b, value), state.Cache.IsNo) }, (value as IFieldPayload)?.Captured);
    }

    /// <summary>Gets the independent NO CACHE flag.</summary>
    public static bool GetNoCache(this DdlBuilder<D.Alter, D.Sequence> b) => SequenceState(b).Cache.IsNo;

    /// <summary>Replaces the negative flag without clearing an explicit Cache value.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> WithNoCache(this DdlBuilder<D.Alter, D.Sequence> b, bool enabled)
    {
        var state = SequenceState(b);
        return SequenceCopy(b, state with { Cache = Option(state.Cache.Value, enabled) });
    }

    /// <summary>Gets the explicit cycle, no-cycle, or omitted choice.</summary>
    public static bool? GetCycle(this DdlBuilder<D.Alter, D.Sequence> b) => SequenceState(b).Cycle;

    /// <summary>Replaces the cycle choice; null omits the clause.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> WithCycle(this DdlBuilder<D.Alter, D.Sequence> b, bool? cycle) =>
        SequenceCopy(b, SequenceState(b) with { Cycle = cycle });
}
