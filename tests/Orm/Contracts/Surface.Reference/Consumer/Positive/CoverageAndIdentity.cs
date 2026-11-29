using Korda.Orm;
using Korda.Orm.Execution;

namespace PublicConsumer;

internal static class CoverageAndIdentity
{
    internal static void DdlAndWindow(DdlBuilder<Korda.Orm.Ddl.Create, Korda.Orm.Ddl.Table> builder,
        NamedWindow window, Param<long> position, Field<long> offset, SqlProfile profile, OrmSession session)
    {
        WindowSpec inherited = Sql.Window(window);
        WindowBound literal = WindowBound.Following(2L);
        WindowBound parameter = WindowBound.Preceding(position);
        WindowBound expression = WindowBound.Following(offset);
        _ = WindowBound.Preceding(offset);
        _ = WindowBound.Following(position);
        bool isLiteral = literal.IsLiteralOffset;
        long amount = literal.Offset;
        DdlCommand ddl = builder.ToCommand();
        RenderedMutationTemplate rendered = SqlRenderer.Render(ddl, profile);
        BoundMutation bound = SqlRenderer.RenderAndBind(ddl, profile);
        int affected = ddl.Execute(session);
        Task<int> writing = ddl.ExecuteAsync(session);
    }

    internal static void Identities(CompiledRowAttribute row, CompiledRawBindingsAttribute raw,
        CompiledSchemaAttribute schema, SqlPrecompileAttribute policy, CompiledMapping<Item> mapping,
        BoundCommand<Item> bound, OrmSession session, IProviderWriteCodec<long> write, IProviderReadCodec<long> read)
    {
        Type rowType = row.RowType;
        Type producer = row.RegistrarType;
        string identity = row.MappingIdentity;
        Type rawProducer = raw.RegistrarType;
        string rawInventory = raw.InventoryIdentity;
        (string, string, int, int, string) chunk = (schema.SchemaId, schema.CanonicalHash,
            schema.ChunkIndex, schema.ChunkCount, schema.CanonicalJsonChunk);
        (SqlPrecompilePolicy, string?, string[]?) annotation = (policy.Policy, policy.Reason, policy.ProfileNames);
        var nameRules = new ParameterNameRules(true, true, StringComparer.OrdinalIgnoreCase);
        (bool, bool, StringComparer) names = (nameRules.Named, nameRules.Positional, nameRules.Comparer);
        var capabilities = new ProviderExecutionCapabilities(true, true, true, true, true, false);
        (bool, bool, bool, bool, bool, bool) flags = (capabilities.NativeBatch, capabilities.MultipleResults,
            capabilities.StoredProcedures, capabilities.OutputParameters, capabilities.InputOutputParameters,
            capabilities.PerCommandRecordsAffected);
        ProviderCodecCatalog catalog = new ProviderCodecCatalogBuilder()
            .AddWrite(new("int64"), write).AddRead(new("int64"), null, read).Build();
        Task<List<Item>> loading = bound.ToListAsync(session, mapping);
        IAsyncEnumerable<Item> stream = bound.StreamAsync(session, mapping);
        _ = (chunk, annotation, names, flags);
    }
}
