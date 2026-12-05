using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Frozen, typed invocation values indexed by logical parameter identity.</summary>
public sealed class ParameterValues
{
    private readonly ImmutableArray<ParameterCell> cells;
    private readonly ImmutableDictionary<SlotId, int> indices;

    internal ParameterValues(ImmutableArray<ParameterCell> cells, ImmutableDictionary<SlotId, int> indices)
    {
        this.cells = cells;
        this.indices = indices;
    }

    /// <summary>A reusable set containing no invocation values.</summary>
    public static ParameterValues Empty { get; } = new([], ImmutableDictionary<SlotId, int>.Empty);

    /// <summary>Returns a new set with the specified scalar added or replaced.</summary>
    public ParameterValues With<T>(Param<T> slot, T value)
    {
        ArgumentNullException.ThrowIfNull(slot);
        return Store(new BoundValue<T>(slot, ParameterCapture.Capture(slot.Type, value)));
    }

    /// <summary>Returns a new set with an expanded list captured in enumeration order.</summary>
    public ParameterValues WithList<T>(ListParam<T> slot, IEnumerable<T> values)
    {
        ArgumentNullException.ThrowIfNull(slot);
        return Store(BoundList<T>.Capture(slot, values));
    }

    /// <summary>Captures an argument set once, invalidating the builder when the callback exits.</summary>
    public static ParameterValues Build(Action<ParameterValuesBuilder> add)
    {
        ArgumentNullException.ThrowIfNull(add);
        var builder = new ParameterValuesBuilder();
        try
        {
            add(builder);
            return builder.Freeze();
        }
        finally
        {
            builder.Close();
        }
    }

    /// <summary>Reads an existing frozen scalar through its original handle.</summary>
    public CapturedParameter<T> GetCaptured<T>(Param<T> slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        return GetCaptured<T>(slot.Id, slot.Type.Descriptor);
    }

    internal int CapturedCount => cells.Length;

    internal bool TryGetCapturedOrdinal(SlotId id, out int ordinal) => indices.TryGetValue(id, out ordinal);

    internal CapturedParameter<T> GetCapturedAt<T>(int ordinal) =>
        (uint)ordinal < (uint)cells.Length && cells[ordinal] is BoundValue<T> value ? value.Token : throw Diagnostics.Conflict();

    internal CapturedParameter<T> GetCaptured<T>(SlotId slot, SqlTypeDescriptor type)
    {
        if (Lookup(slot) is not BoundValue<T> cell || cell.Type != type)
            throw Diagnostics.Conflict();
        return cell.Token;
    }

    /// <summary>Reads one already frozen element after verifying the original list and its count.</summary>
    public CapturedParameter<T> GetCapturedElement<T>(ListParam<T> slot, int expectedCount, int elementIndex)
    {
        ArgumentNullException.ThrowIfNull(slot);
        CheckCount(expectedCount);
        if (elementIndex < 0 || elementIndex >= expectedCount)
            throw Diagnostics.Range("KORM-BIND-003", nameof(elementIndex), "The element index is outside the declared list.");
        return CheckList(slot, slot.ElementType.Descriptor, expectedCount).Tokens[elementIndex];
    }

    /// <summary>Checks kind, element type and length, including the presence of an empty list.</summary>
    public void ValidateCapturedList<T>(ListParam<T> slot, int expectedCount)
    {
        ArgumentNullException.ThrowIfNull(slot);
        CheckList(slot, slot.ElementType.Descriptor, expectedCount);
    }

    /// <summary>Validates a compiled shape against the frozen list using the original handle as lookup key.</summary>
    public void ValidateCapturedList<T>(ListParam<T> slot, ListParameterShape shape)
    {
        ArgumentNullException.ThrowIfNull(slot);
        ArgumentNullException.ThrowIfNull(shape);
        CheckList(slot, shape.ElementType, shape.Count);
    }

    private BoundList<T> CheckList<T>(ListParam<T> slot, SqlTypeDescriptor descriptor, int expectedCount)
    {
        CheckCount(expectedCount);
        var cell = Lookup(slot.Id);
        if (cell is not BoundList<T> list || descriptor != cell.Type || descriptor != slot.ElementType.Descriptor)
            throw Diagnostics.Conflict();
        if (list.ListCount != expectedCount)
            throw Diagnostics.Count();
        return list;
    }

    private static void CheckCount(int expectedCount)
    {
        if (expectedCount < 0)
            throw Diagnostics.Range("KORM-BIND-003", nameof(expectedCount), "Expected count must be nonnegative.");
    }

    private ParameterCell Lookup(SlotId slot) =>
        indices.TryGetValue(slot, out int index) ? cells[index] : throw Diagnostics.Missing();

    internal void ValidateListShapes(ImmutableArray<ListParameterShape> shapes)
    {
        foreach (var shape in shapes)
        {
            var cell = Lookup(shape.Slot);
            if (cell.ListCount is not int count || cell.Type != shape.ElementType)
                throw Diagnostics.Conflict();
            if (count != shape.Count)
                throw Diagnostics.Count();
        }
    }

    internal void Accept(ParameterOccurrence occurrence, IParameterValueVisitor visitor)
    {
        var cell = Lookup(occurrence.Slot);
        if (occurrence.JsonTemporalMember?.PathSlot is { } path)
        {
            if (Lookup(path) is not BoundValue<string> selector) throw Diagnostics.Conflict();
            occurrence = ParameterCapture.ResolveTemporalPath(selector.Token, occurrence);
        }
        cell.Accept(occurrence, visitor);
    }

    internal void ValidateBinding(ImmutableArray<ListParameterShape> shapes, ImmutableArray<ParameterOccurrence> occurrences)
    {
        ValidateListShapes(shapes);
        foreach (var occurrence in occurrences)
            Accept(occurrence, ConstraintVisitor.Instance);
    }

    internal static ParameterValues MergeCaptured(ParameterValues left, ParameterValues right)
    {
        if (ReferenceEquals(left, right) || right.cells.IsEmpty)
            return left;
        if (left.cells.IsEmpty)
            return right;

        var result = left;
        foreach (var cell in right.cells)
        {
            if (left.indices.TryGetValue(cell.Slot, out int index))
            {
                if (!ReferenceEquals(left.cells[index], cell))
                    throw Diagnostics.Conflict();
            }
            else
                result = result.Store(cell);
        }
        return result;
    }

    internal ParameterValues SelectCaptured(IEnumerable<SlotId> slots)
    {
        if (cells.IsEmpty) return Empty;
        var result = Empty;
        foreach (var slot in slots)
            if (indices.TryGetValue(slot, out int index) && !result.indices.ContainsKey(slot))
                result = result.Store(cells[index]);
        // Preserve the frozen container when pruning leaves its exact ordered cells intact.
        return result.cells.AsSpan().SequenceEqual(cells.AsSpan()) ? this : result;
    }

    // Frozen replay paths reuse tokens directly. They never call a user copy policy.
    internal static ParameterValues FromCaptured<T>(Param<T> slot, in CapturedParameter<T> token) =>
        Empty.Store(new BoundValue<T>(slot, token));

    internal static ParameterValues FromCaptured<T>(ListParam<T> slot, ImmutableArray<CapturedParameter<T>> tokens) =>
        Empty.Store(new BoundList<T>(slot, tokens));

    internal RenderShape GetRenderShape()
    {
        var result = RenderShape.Empty;
        foreach (var cell in cells)
            if (cell.ListCount is int count)
                result = result.WithList(cell.Slot, cell.Type, count);
        return result;
    }

    private ParameterValues Store(ParameterCell cell)
    {
        if (!indices.TryGetValue(cell.Slot, out int index))
            return new(cells.Add(cell), indices.Add(cell.Slot, cells.Length));
        var previous = cells[index];
        if (previous.Type != cell.Type || previous.ListCount.HasValue != cell.ListCount.HasValue)
            throw Diagnostics.Conflict();
        return new(cells.SetItem(index, cell), indices);
    }

    private sealed class ConstraintVisitor : IParameterValueVisitor
    {
        internal static readonly ConstraintVisitor Instance = new();
        public void Visit<T>(SqlType<T> type, T value, ParameterOccurrence occurrence) =>
            ParameterConstraintValidator.Validate(type, value, occurrence);
    }
}

/// <summary>A single-use builder owned by a ParameterValues.Build callback.</summary>
public sealed class ParameterValuesBuilder
{
    private readonly ImmutableArray<ParameterCell>.Builder cells = ImmutableArray.CreateBuilder<ParameterCell>();
    private readonly ImmutableDictionary<SlotId, int>.Builder indices = ImmutableDictionary.CreateBuilder<SlotId, int>();
    private bool open = true;
    internal ParameterValuesBuilder() { }

    /// <summary>Adds one scalar and rejects duplicate logical identities.</summary>
    public void Add<T>(Param<T> slot, T value)
    {
        ArgumentNullException.ThrowIfNull(slot);
        CheckSlot(slot.Id);
        var cell = new BoundValue<T>(slot, ParameterCapture.Capture(slot.Type, value));
        Append(cell);
    }

    /// <summary>Adds an expanded list and captures each yielded element exactly once.</summary>
    public void AddList<T>(ListParam<T> slot, IEnumerable<T> values)
    {
        ArgumentNullException.ThrowIfNull(slot);
        CheckSlot(slot.Id);
        Append(BoundList<T>.Capture(slot, values));
    }

    private void CheckSlot(SlotId slot)
    {
        if (!open)
            throw new InvalidOperationException("The parameter builder is closed.");
        if (indices.ContainsKey(slot))
            throw Diagnostics.Conflict();
    }

    private void Append(ParameterCell cell)
    {
        // A user enumeration or snapshot callback may have re-entered this builder.
        CheckSlot(cell.Slot);
        indices.Add(cell.Slot, cells.Count);
        cells.Add(cell);
    }

    internal ParameterValues Freeze() => new(cells.ToImmutable(), indices.ToImmutable());
    internal void Close()
    {
        open = false;
        cells.Clear();
        indices.Clear();
    }
}

internal interface IParameterValueVisitor
{
    void Visit<T>(SqlType<T> type, T value, ParameterOccurrence occurrence);
}

internal abstract class ParameterCell(SlotId slot, SqlTypeDescriptor type)
{
    internal SlotId Slot { get; } = slot;
    internal SqlTypeDescriptor Type { get; } = type;
    internal abstract int? ListCount { get; }
    internal abstract void Accept(ParameterOccurrence occurrence, IParameterValueVisitor visitor);
}

internal sealed class BoundValue<T> : ParameterCell
{
    internal CapturedParameter<T> Token { get; }
    internal override int? ListCount => null;

    internal BoundValue(Param<T> slot, in CapturedParameter<T> token) : base(slot.Id, slot.Type.Descriptor)
    {
        if (!token.IsInitialized)
            throw Diagnostics.Missing();
        if (slot.Type.Descriptor != token.Type.Descriptor)
            throw Diagnostics.Conflict();
        Token = token;
    }

    internal override void Accept(ParameterOccurrence occurrence, IParameterValueVisitor visitor)
    {
        if (occurrence.ElementIndex != -1 || occurrence.Type != Type)
            throw Diagnostics.Conflict();
        visitor.Visit(Token.Type, Token.Value, occurrence);
    }
}

internal sealed class BoundList<T> : ParameterCell
{
    internal ImmutableArray<CapturedParameter<T>> Tokens { get; }
    internal override int? ListCount => Tokens.Length;

    internal BoundList(ListParam<T> slot, ImmutableArray<CapturedParameter<T>> tokens)
        : base(slot.Id, slot.ElementType.Descriptor)
    {
        Tokens = ParameterCapture.FreezeList(slot.ElementType, tokens);
    }

    internal static BoundList<T> Capture(ListParam<T> slot, IEnumerable<T> values) =>
        new(slot, ParameterCapture.CaptureList(slot.ElementType, values));

    internal override void Accept(ParameterOccurrence occurrence, IParameterValueVisitor visitor)
    {
        if (occurrence.ElementIndex < 0 || occurrence.Type != Type)
            throw Diagnostics.Conflict();
        if (occurrence.ElementIndex >= Tokens.Length)
            throw Diagnostics.Count();
        var token = Tokens[occurrence.ElementIndex];
        visitor.Visit(token.Type, token.Value, occurrence);
    }
}
