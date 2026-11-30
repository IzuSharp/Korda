namespace Korda.Orm.Execution;

public sealed partial class ResultReader
{
    /// <summary>Buffers every row from the current rowset.</summary>
    public List<T> Read<T>() => Buffer<T>(false, default).GetAwaiter().GetResult();
    /// <summary>Asynchronously buffers every row from the current rowset.</summary>
    public Task<List<T>> ReadAsync<T>(CancellationToken cancellationToken = default) => Buffer<T>(true, cancellationToken).AsTask();

    private async ValueTask<List<T>> Buffer<T>(bool async, CancellationToken token)
    {
        Enter();
        try
        {
            token.ThrowIfCancellationRequested();
            var reader = Current;
            using var decoder = new RowDecoder<T>(contract.Bind<T>(ResultIndex));
            var results = new List<T>();
            while (async ? await reader.ReadAsync(token).ConfigureAwait(false) : reader.Read())
                results.Add(decoder.Read(reader));
            await Position(true, async, token).ConfigureAwait(false);
            return results;
        }
        catch (Exception primary) { await Abort(primary, async).ConfigureAwait(false); throw; }
        finally { Exit(); }
    }

    /// <summary>Reads the first row of a nonempty rowset.</summary>
    public T ReadFirst<T>() => One<T>(true, false, false, default).GetAwaiter().GetResult()!;
    /// <summary>Reads the first row or the default value.</summary>
    public T? ReadFirstOrDefault<T>() => One<T>(false, false, false, default).GetAwaiter().GetResult();
    /// <summary>Reads the only row in the current rowset.</summary>
    public T ReadSingle<T>() => One<T>(true, true, false, default).GetAwaiter().GetResult()!;
    /// <summary>Reads at most one row, returning the default value for an empty rowset.</summary>
    public T? ReadSingleOrDefault<T>() => One<T>(false, true, false, default).GetAwaiter().GetResult();

    /// <summary>Asynchronously reads the first row of a nonempty rowset.</summary>
    public Task<T> ReadFirstAsync<T>(CancellationToken cancellationToken = default)
        => One<T>(true, false, true, cancellationToken).AsTask()!;
    /// <summary>Asynchronously reads the first row or the default value.</summary>
    public Task<T?> ReadFirstOrDefaultAsync<T>(CancellationToken cancellationToken = default)
        => One<T>(false, false, true, cancellationToken).AsTask();
    /// <summary>Asynchronously reads the only row in the current rowset.</summary>
    public Task<T> ReadSingleAsync<T>(CancellationToken cancellationToken = default)
        => One<T>(true, true, true, cancellationToken).AsTask()!;
    /// <summary>Asynchronously reads at most one row.</summary>
    public Task<T?> ReadSingleOrDefaultAsync<T>(CancellationToken cancellationToken = default)
        => One<T>(false, true, true, cancellationToken).AsTask();

    private async ValueTask<T?> One<T>(bool required, bool single, bool async, CancellationToken token)
    {
        Enter();
        try
        {
            token.ThrowIfCancellationRequested();
            var reader = Current;
            using var decoder = new RowDecoder<T>(contract.Bind<T>(ResultIndex));
            T? value = default;
            if (async ? await reader.ReadAsync(token).ConfigureAwait(false) : reader.Read())
            {
                value = decoder.Read(reader);
                if (single && (async ? await reader.ReadAsync(token).ConfigureAwait(false) : reader.Read()))
                    throw new InvalidOperationException("Sequence contains more than one element.");
            }
            else if (required) throw new InvalidOperationException("Sequence contains no elements.");
            await Position(true, async, token).ConfigureAwait(false);
            return value;
        }
        catch (Exception primary) { await Abort(primary, async).ConfigureAwait(false); throw; }
        finally { Exit(); }
    }
}
