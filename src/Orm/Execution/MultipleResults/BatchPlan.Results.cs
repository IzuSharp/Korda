namespace Korda.Orm.Execution;

public sealed partial class BatchPlan
{
    /// <summary>Opens the first rowset, retaining command and transaction ownership until completion.</summary>
    public ResultReader QueryMultiple(OrmSession session, BatchOptions? options = null)
    {
        var contract = new ResultSequenceContract(entries, session, default);
        return Open(session, options, contract);
    }
    /// <summary>Asynchronously opens the first rowset after synchronous preflight.</summary>
    public Task<ResultReader> QueryMultipleAsync(OrmSession session, BatchOptions? options = null, CancellationToken cancellationToken = default)
    {
        var contract = new ResultSequenceContract(entries, session, cancellationToken);
        return OpenAsync(session, options, contract, cancellationToken);
    }

    private ResultReader Open(OrmSession session, BatchOptions? options, ResultSequenceContract contract)
        => ResultReader.Start(OpenReader(session, options ?? new()), contract, false, default).GetAwaiter().GetResult();
    private Task<ResultReader> OpenAsync(OrmSession session, BatchOptions? options, ResultSequenceContract contract, CancellationToken token)
    {
        var acquiring = OpenReaderAsync(session, options ?? new(), token);
        return Initialize(acquiring, contract, token);

        static async Task<ResultReader> Initialize(Task<IExecutionReaderLease> acquiring, ResultSequenceContract contract, CancellationToken token)
            => await ResultReader.Start(await acquiring.ConfigureAwait(false), contract, true, token).ConfigureAwait(false);
    }

    /// <summary>Reads exactly 2 ordered rowsets and completes the operation.</summary>
    public (List<T1>, List<T2>) QueryMultiple<T1, T2>(OrmSession session, BatchOptions? options = null)
    {
        var contract = new ResultSequenceContract(entries, session, default);
        contract.Expect(2);
        contract.Prebind<T1>(0);
        contract.Prebind<T2>(1);
        using var grid = Open(session, options, contract);
        var results = (grid.Read<T1>(), grid.Read<T2>());
        grid.Complete();
        return results;
    }

    /// <summary>Reads exactly 2 ordered rowsets and completes the operation.</summary>
    public Task<(List<T1>, List<T2>)> QueryMultipleAsync<T1, T2>(OrmSession session, BatchOptions? options = null, CancellationToken cancellationToken = default)
    {
        var contract = new ResultSequenceContract(entries, session, cancellationToken);
        contract.Expect(2);
        contract.Prebind<T1>(0);
        contract.Prebind<T2>(1);
        return ReadAll(OpenAsync(session, options, contract, cancellationToken), cancellationToken);

        static async Task<(List<T1>, List<T2>)> ReadAll(Task<ResultReader> acquiring, CancellationToken token)
        {
            await using var grid = await acquiring.ConfigureAwait(false);
            var rows1 = await grid.ReadAsync<T1>(token).ConfigureAwait(false);
            var rows2 = await grid.ReadAsync<T2>(token).ConfigureAwait(false);
            await grid.CompleteAsync(token).ConfigureAwait(false);
            return (rows1, rows2);
        }
    }

    /// <summary>Reads exactly 3 ordered rowsets and completes the operation.</summary>
    public (List<T1>, List<T2>, List<T3>) QueryMultiple<T1, T2, T3>(OrmSession session, BatchOptions? options = null)
    {
        var contract = new ResultSequenceContract(entries, session, default);
        contract.Expect(3);
        contract.Prebind<T1>(0);
        contract.Prebind<T2>(1);
        contract.Prebind<T3>(2);
        using var grid = Open(session, options, contract);
        var results = (grid.Read<T1>(), grid.Read<T2>(), grid.Read<T3>());
        grid.Complete();
        return results;
    }

    /// <summary>Reads exactly 3 ordered rowsets and completes the operation.</summary>
    public Task<(List<T1>, List<T2>, List<T3>)> QueryMultipleAsync<T1, T2, T3>(OrmSession session, BatchOptions? options = null, CancellationToken cancellationToken = default)
    {
        var contract = new ResultSequenceContract(entries, session, cancellationToken);
        contract.Expect(3);
        contract.Prebind<T1>(0);
        contract.Prebind<T2>(1);
        contract.Prebind<T3>(2);
        return ReadAll(OpenAsync(session, options, contract, cancellationToken), cancellationToken);

        static async Task<(List<T1>, List<T2>, List<T3>)> ReadAll(Task<ResultReader> acquiring, CancellationToken token)
        {
            await using var grid = await acquiring.ConfigureAwait(false);
            var rows1 = await grid.ReadAsync<T1>(token).ConfigureAwait(false);
            var rows2 = await grid.ReadAsync<T2>(token).ConfigureAwait(false);
            var rows3 = await grid.ReadAsync<T3>(token).ConfigureAwait(false);
            await grid.CompleteAsync(token).ConfigureAwait(false);
            return (rows1, rows2, rows3);
        }
    }
}
