using System.Data;
using Dapper;

namespace Korda.Orm.Execution;

internal sealed record CompiledPreparedEntry<TArgs, TResult>(CompiledArgumentFactory<TArgs> Factory, RowFactory<TResult> Rows)
    where TArgs : struct;

internal readonly record struct CompiledInvocation<TArgs, TResult>(Command<TArgs> Command, TArgs Arguments, RowFactory<TResult> Rows)
    where TArgs : struct;
