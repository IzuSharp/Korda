using System.Collections.Immutable;
using System.Data;
using System.Data.Common;

namespace Korda.Orm.Execution;

public static class RawExecutionExtensions
{
    public static List<T> Query<T>(this OrmSession session, string sql,
        object? parameters = null, CommandOptions? options = null) => throw null!;
    public static Task<List<T>> QueryAsync<T>(this OrmSession session, string sql,
        object? parameters = null, CommandOptions? options = null,
        CancellationToken cancellationToken = default) => throw null!;
    public static IEnumerable<T> Stream<T>(this OrmSession session, string sql,
        object? parameters = null, CommandOptions? options = null) => throw null!;
    public static IAsyncEnumerable<T> StreamAsync<T>(this OrmSession session,
        string sql, object? parameters = null, CommandOptions? options = null,
        CancellationToken cancellationToken = default) => throw null!;
    public static T QueryFirst<T>(this OrmSession session, string sql,
        object? parameters = null, CommandOptions? options = null) => throw null!;
    public static T? QueryFirstOrDefault<T>(this OrmSession session, string sql,
        object? parameters = null, CommandOptions? options = null) => throw null!;
    public static T QuerySingle<T>(this OrmSession session, string sql,
        object? parameters = null, CommandOptions? options = null) => throw null!;
    public static T? QuerySingleOrDefault<T>(this OrmSession session, string sql,
        object? parameters = null, CommandOptions? options = null) => throw null!;
    public static Task<T> QueryFirstAsync<T>(this OrmSession session, string sql,
        object? parameters = null, CommandOptions? options = null,
        CancellationToken cancellationToken = default) => throw null!;
    public static Task<T?> QueryFirstOrDefaultAsync<T>(this OrmSession session,
        string sql, object? parameters = null, CommandOptions? options = null,
        CancellationToken cancellationToken = default) => throw null!;
    public static Task<T> QuerySingleAsync<T>(this OrmSession session, string sql,
        object? parameters = null, CommandOptions? options = null,
        CancellationToken cancellationToken = default) => throw null!;
    public static Task<T?> QuerySingleOrDefaultAsync<T>(this OrmSession session,
        string sql, object? parameters = null, CommandOptions? options = null,
        CancellationToken cancellationToken = default) => throw null!;
    public static T? ExecuteScalar<T>(this OrmSession session, string sql,
        object? parameters = null, CommandOptions? options = null) => throw null!;
    public static Task<T?> ExecuteScalarAsync<T>(this OrmSession session, string sql,
        object? parameters = null, CommandOptions? options = null,
        CancellationToken cancellationToken = default) => throw null!;
    public static int Execute(this OrmSession session, string sql,
        object? parameters = null, CommandOptions? options = null) => throw null!;
    public static Task<int> ExecuteAsync(this OrmSession session, string sql,
        object? parameters = null, CommandOptions? options = null,
        CancellationToken cancellationToken = default) => throw null!;
    public static ExecutionCommand Command(this OrmSession session, string sql,
        object? parameters = null, CommandOptions? options = null) => throw null!;
    public static ExecutionCommand Procedure(this OrmSession session, string name,
        RawParameters? parameters = null, CommandOptions? options = null) => throw null!;
    public static ResultReader QueryMultiple(this OrmSession session, string sql,
        object? parameters = null, CommandOptions? options = null) => throw null!;
    public static Task<ResultReader> QueryMultipleAsync(this OrmSession session,
        string sql, object? parameters = null, CommandOptions? options = null,
        CancellationToken cancellationToken = default) => throw null!;
    public static (List<T1>, List<T2>) QueryMultiple<T1, T2>(this OrmSession session,
        string sql, object? parameters = null, CommandOptions? options = null) => throw null!;
    public static (List<T1>, List<T2>, List<T3>) QueryMultiple<T1, T2, T3>(
        this OrmSession session, string sql, object? parameters = null,
        CommandOptions? options = null) => throw null!;
    public static Task<(List<T1>, List<T2>)> QueryMultipleAsync<T1, T2>(
        this OrmSession session, string sql, object? parameters = null,
        CommandOptions? options = null, CancellationToken cancellationToken = default) => throw null!;
    public static Task<(List<T1>, List<T2>, List<T3>)> QueryMultipleAsync<T1, T2, T3>(
        this OrmSession session, string sql, object? parameters = null,
        CommandOptions? options = null, CancellationToken cancellationToken = default) => throw null!;
}

public sealed class RawParameters
{
    internal RawParameters() => throw null!;
    public static RawParameters Empty => throw null!;
    public RawParameters With<T>(string name, SqlType<T> type, T value) => throw null!;
    public RawParameters WithPosition<T>(int oneBasedOrdinal,
        SqlType<T> type, T value) => throw null!;
    public RawParameters WithOutput<T>(string name, SqlType<T> type,
        OutputValue<T> destination) => throw null!;
    public RawParameters WithInputOutput<T>(string name, SqlType<T> type,
        T input, OutputValue<T> destination) => throw null!;
    public static RawParameters Build(Action<RawParameterBuilder> add) => throw null!;
}

public sealed class RawParameterBuilder
{
    internal RawParameterBuilder() => throw null!;
    public void Add<T>(string name, SqlType<T> type, T value) => throw null!;
    public void AddPosition<T>(int oneBasedOrdinal, SqlType<T> type, T value) => throw null!;
    public void AddOutput<T>(string name, SqlType<T> type,
        OutputValue<T> destination) => throw null!;
    public void AddInputOutput<T>(string name, SqlType<T> type, T input,
        OutputValue<T> destination) => throw null!;
}

public static class RawParameterBindings
{
    public static void RegisterGenerated<TArgs>(string bindingIdentity,
        Func<TArgs> typeWitness, Func<TArgs, RawParameters> capture) => throw null!;
}

[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class CompiledRawBindingsAttribute : Attribute
{
    public CompiledRawBindingsAttribute(Type registrarType,
        string inventoryIdentity) => throw null!;
    public Type RegistrarType => throw null!;
    public string InventoryIdentity => throw null!;
}
