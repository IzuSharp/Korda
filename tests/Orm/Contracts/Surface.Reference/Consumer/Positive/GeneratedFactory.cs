using Korda.Orm;
using Korda.Orm.Execution;
using System.Data;
using System.Data.Common;

namespace PublicConsumer;

internal readonly record struct Arguments(CapturedParameter<long> Id);

internal sealed class Factory(ProviderServices services, PreparedParameterWriter<long> writer,
    ParameterOccurrence occurrence) : CompiledArgumentFactory<Arguments>(services)
{
    public override void Validate(in Arguments args) => writer.Validate(args.Id, occurrence);

    protected override void Add(in ParameterTarget target, in Arguments args)
        => writer.Add(in target, args.Id, occurrence);
}

internal static class FactoryConsumer
{
    internal static void Build(RenderedTemplate<Item> template, RenderedMutationTemplate mutation,
        ProviderServices services, ParameterOccurrence occurrence, OrmSession session, in Arguments args,
        CommandOptions options, CancellationToken cancellationToken)
    {
        void Validate(in Arguments value) => ParameterCapture.Validate(value.Id, occurrence);
        Factory Create(ProviderServices provider) => new(provider, provider.PrepareWriter(SqlTypes.Int64), occurrence);
        Dapper.CommandFactory<Arguments> direct = Create(services);
        var query = new CompiledQuery<Arguments, Item>(template, Validate, Create, Mapping<Item>.Get());
        var command = new CompiledCommand<Arguments>(mutation, Validate, Create);
        List<Item> rows = query.ToList(session, in args);
        Task<List<Item>> buffered = query.ToListAsync(session, args, cancellationToken);
        IAsyncEnumerable<Item> stream = query.StreamAsync(session, args, cancellationToken);
        ExecutionCommand queryEntry = query.AsCommand(in args, options);
        ExecutionCommand mutationEntry = command.AsCommand(in args);
        int changed = command.Execute(session, in args);
        Task<int> changing = command.ExecuteAsync(session, args, cancellationToken);
    }

    internal static void Codec<T>(ProviderServices services, ParameterEncoder encoder,
        IProviderOutputCodec<T> codec, IProviderWriteCodec<T> write, DbConnection connection,
        DbCommand command, DbBatchCommand batch, DbDataReader reader, RowMember member,
        SqlType<T> type, T value, CapturedParameter<T> captured, ParameterOccurrence occurrence)
    {
        var target = ParameterTarget.For(command);
        ParameterTarget batchTarget = ParameterTarget.For(batch, services);
        DbParameterCollection collection = batchTarget.Parameters;
        DbParameter parameter = target.CreateParameter();
        ParameterEncoder selected = services.Parameters;
        ParameterNameRules rules = services.GetParameterNameRules(CommandType.Text);
        ProviderExecutionCapabilities capabilities = services.GetExecutionCapabilities(connection);
        int timeout = services.GetDefaultCommandTimeout(connection);
        DbParameter output = services.CreateBatchParameter(batch);
        services.ValidateOutput(type, ParameterDirection.InputOutput);
        T decoded = services.ReadOutput(output, type);
        Func<DbDataReader, int, T> read = services.BindRawReader<T>(reader, 0, member);
        Func<DbDataReader, int, DynamicCell> dynamicRead = services.BindRawDynamicReader(reader, 0);
        _ = encoder.Create(command, type, value, occurrence);
        _ = encoder.Create(in batchTarget, type, value, occurrence);
        _ = encoder.CreateOutput(in target, type, ParameterDirection.Output, value, occurrence);
        _ = write.Create(in target, type, value, occurrence);
        codec.ValidateDirection(type, ParameterDirection.InputOutput);
        _ = codec.CreateOutput(in target, type, ParameterDirection.InputOutput, value, occurrence);
        T result = codec.ReadOutput(output, type);
        var writer = services.PrepareWriter(type);
        writer.Add(command, in captured, occurrence);
        writer.Add(in target, in captured, occurrence);
        _ = new LayoutCommandFactory(encoder, services);
    }
}
