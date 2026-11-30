namespace Korda.Orm;

/// <summary>Reads and replaces the structured operands of SQL window functions.</summary>
public static class WindowModel
{
    /// <summary>Reads the ordered input of a value or ratio window function.</summary>
    public static SqlFieldOperand GetWindowField<T>(this Field<T> value)
    {
        var call = Read(value);
        return new(Function(call, ValueFunctions).Arguments[0],value.Captured);
    }

    /// <summary>Replaces the ordered input while preserving its declared result type.</summary>
    public static Field<T> WithWindowField<T>(this Field<T> value, IField replacement)
    {
        var call = Read(value);
        var fn = Function(call, ValueFunctions);
        var payload = QueryProjection.Payload(replacement);
        if (SqlSemanticBuilder.RelationalFieldType(fn.Arguments[0]) != replacement.TypeDescriptor)
            throw SqlSemanticBuilder.TypeMismatch("Window.Field");
        if (call.Default is { } alternative) SqlSemanticBuilder.SameConversion(payload.Node,alternative,"Window.Default.ConversionId");
        string? conversion = fn.Function == FunctionId.RatioToReport ? fn.ConversionId : SqlSemanticBuilder.EffectiveConversion(payload.Node);
        var next=call with { Function=fn with { Arguments=[payload.Node],ConversionId=conversion },ConversionId=conversion };
        return Changed(value,next,Extras(call),payload.Captured);
    }

    /// <summary>Reads the LAG, LEAD or NTH_VALUE offset.</summary>
    public static Field<int>? GetWindowOffset<T>(this Field<T> value)
    {
        var call=Read(value);
        Function(call,OffsetFunctions);
        return call.Offset is { } offset ? new SqlFieldOperand(offset,value.Captured).AsField(SqlTypes.Int32) : null;
    }

    /// <summary>Replaces the offset or clears an optional LAG or LEAD offset.</summary>
    public static Field<T> WithWindowOffset<T>(this Field<T> value, Field<int>? offset)
    {
        var call=Read(value);
        var fn=Function(call,OffsetFunctions);
        if (offset is null && (fn.Function == FunctionId.NthValue || call.Default is not null))
            throw SqlSemanticBuilder.InvalidWindow("This window call requires an offset.");
        if (offset is not null) SqlSemanticBuilder.RequireMatch(SqlTypes.Int32.Descriptor,offset.TypeDescriptor,"Window.Offset");
        var stripped=call with { Offset=null };
        return Changed(value,stripped with { Offset=offset?.Node },All(stripped),offset?.Captured);
    }

    /// <summary>Reads the optional fallback of LAG or LEAD.</summary>
    public static SqlFieldOperand? GetWindowDefault<T>(this Field<T> value)
    {
        var call=Read(value);
        Function(call,Navigation);
        return call.Default is { } alternative ? new(alternative,value.Captured) : null;
    }

    /// <summary>Replaces the LAG or LEAD fallback using its input type and conversion.</summary>
    public static Field<T> WithWindowDefault<T>(this Field<T> value, IField? fallback)
    {
        var call=Read(value);
        var fn=Function(call,Navigation);
        var argument=fn.Arguments[0];
        var input=fallback is null ? null : QueryProjection.Payload(fallback);
        if (fallback is null && value.TypeDescriptor.Nullability!=SqlNullability.Nullable)
            throw SqlSemanticBuilder.InvalidWindow("Clear a fallback on a nullable window result.");
        if (fallback is not null)
        {
            if (call.Offset is null) throw SqlSemanticBuilder.InvalidWindow("Specify an offset before a navigation fallback.");
            if (fallback.TypeDescriptor != SqlSemanticBuilder.RelationalFieldType(argument)) throw SqlSemanticBuilder.TypeMismatch("Window.Default");
            SqlSemanticBuilder.SameConversion(argument,input!.Node,"Window.Default.ConversionId");
        }
        var stripped=call with { Default=null };
        return Changed(value,stripped with { Default=input?.Node },All(stripped),input?.Captured);
    }

    /// <summary>Reads the NTILE bucket expression.</summary>
    public static Field<int> GetTiles<T>(this Field<T> value) =>
        new SqlFieldOperand(Function(Read(value),[FunctionId.Ntile]).Arguments[0],value.Captured).AsField(SqlTypes.Int32);

    /// <summary>Replaces the NTILE bucket expression.</summary>
    public static Field<T> WithTiles<T>(this Field<T> value, Field<int> buckets)
    {
        var call=Read(value);
        var fn=Function(call,[FunctionId.Ntile]);
        SqlSemanticBuilder.RequireMatch(SqlTypes.Int32.Descriptor,buckets.TypeDescriptor,"NTile");
        return Changed(value,call with { Function=fn with { Arguments=[buckets.Node] } },Extras(call),buckets.Captured);
    }

    /// <summary>Reads the declared NULL treatment of a value window function.</summary>
    public static NullTreatment GetNullTreatment<T>(this Field<T> value)
    {
        var call=Read(value); Function(call,NullableValueFunctions); return call.NullTreatment;
    }

    /// <summary>Replaces or clears the window function's NULL treatment.</summary>
    public static Field<T> WithNullTreatment<T>(this Field<T> value, NullTreatment treatment)
    {
        var call=Read(value); Function(call,NullableValueFunctions);
        if(!Enum.IsDefined(treatment)) throw SqlSemanticBuilder.InvalidWindow("Unknown NULL treatment.");
        return Finish(value.Type,call with { NullTreatment=treatment },value.Captured);
    }

    /// <summary>Reads the direction from which NTH_VALUE counts rows.</summary>
    public static WindowValueOrigin GetFromFirstOrLast<T>(this Field<T> value)
    {
        var call=Read(value); Function(call,[FunctionId.NthValue]); return call.Origin;
    }

    /// <summary>Replaces or clears the NTH_VALUE counting direction.</summary>
    public static Field<T> WithFromFirstOrLast<T>(this Field<T> value, WindowValueOrigin origin)
    {
        var call=Read(value); Function(call,[FunctionId.NthValue]);
        if(!Enum.IsDefined(origin)) throw SqlSemanticBuilder.InvalidWindow("Unknown window origin.");
        return Finish(value.Type,call with { Origin=origin },value.Captured);
    }

    /// <summary>Reads the named definition supplied to OVER, when present.</summary>
    public static NamedWindow? GetWindowDefinition<T>(this Field<T> value) =>
        Read(value).DeclaredWindow is { } definition ? new(definition,ModelCaptures.From(value.Captured,[definition])) : null;

    /// <summary>Reads the name supplied to OVER.</summary>
    public static SqlName? GetWindowName<T>(this Field<T> value) =>
        Read(value).WindowName is { } name ? new([name]) : null;

    /// <summary>Reads the inline window specification supplied to OVER.</summary>
    public static WindowSpec? GetWindowSpecification<T>(this Field<T> value) =>
        Read(value).InlineWindow is { } window ? new(window,ModelCaptures.From(value.Captured,[window])) : null;

    /// <summary>Replaces OVER with the supplied named definition, or clears OVER.</summary>
    public static Field<T> WithWindowDefinition<T>(this Field<T> value, NamedWindow? definition) =>
        SetWindow(value,definition?.Node,null,definition?.Node.Name,definition?.Captured);

    /// <summary>Replaces OVER with an unqualified query-local window name, or clears OVER.</summary>
    public static Field<T> WithWindowName<T>(this Field<T> value, SqlName? name)
    {
        if (name is not null && name.Segments.Length!=1) throw SqlSemanticBuilder.InvalidWindow("A window name must be unqualified.");
        return SetWindow(value,null,null,name?.Segments[0],null);
    }

    /// <summary>Replaces OVER with an inline specification, or clears OVER.</summary>
    public static Field<T> WithWindowSpecification<T>(this Field<T> value, WindowSpec? spec) =>
        SetWindow(value,null,spec?.Node,null,spec?.Captured);

    private static Field<T> SetWindow<T>(Field<T> value, NamedWindowNode? named,WindowNode? inline,string? name,ParameterValues? captured)
    {
        var call=Read(value) with { WindowName=null,InlineWindow=null,DeclaredWindow=null };
        if ((inline ?? named?.Definition) is { } spec) SqlSemanticBuilder.ValidateWindowApplication(call.Function,spec);
        return Changed(value,call with { WindowName=name,InlineWindow=inline,DeclaredWindow=named },All(call),captured);
    }

    private static readonly FunctionId[] Navigation=[FunctionId.Lag,FunctionId.Lead];
    private static readonly FunctionId[] OffsetFunctions=[FunctionId.Lag,FunctionId.Lead,FunctionId.NthValue];
    private static readonly FunctionId[] NullableValueFunctions=[FunctionId.Lag,FunctionId.Lead,FunctionId.NthValue,FunctionId.FirstValue,FunctionId.LastValue];
    private static readonly FunctionId[] ValueFunctions=[.. NullableValueFunctions,FunctionId.RatioToReport];

    private static FunctionNode Function(WindowCallNode call,IReadOnlyList<FunctionId> supported) =>
        call.Function is FunctionNode fn && supported.Contains(fn.Function) ? fn :
            throw SqlSemanticBuilder.InvalidWindow("This window function does not declare that operand.");

    private static WindowCallNode Read<T>(Field<T> value)
    {
        if(value.Node is WindowCallNode call) return call;
        if(value.Node is OverNode over) return new(over.Function,over.WindowName,over.InlineWindow,NullTreatment.Default,
            WindowValueOrigin.Default,null,null,value.TypeDescriptor,over.ConversionId) { DeclaredWindow=over.DeclaredWindow };
        if(!SqlSemanticBuilder.RequiresWindow(value.Node) && !QueryExpressions.IsAggregate(value.Node))
            throw SqlSemanticBuilder.InvalidWindow("Expected a window or aggregate function.");
        return new(value.Node,null,null,NullTreatment.Default,WindowValueOrigin.Default,null,null,value.TypeDescriptor,
            SqlSemanticBuilder.EffectiveConversion(value.Node));
    }

    private static Field<T> Changed<T>(Field<T> value,WindowCallNode call,IEnumerable<SqlNode> retained,ParameterValues? replacement) =>
        Finish(value.Type,call,ParameterValues.MergeCaptured(ModelCaptures.From(value.Captured,retained),replacement??ParameterValues.Empty));

    private static Field<T> Finish<T>(SqlType<T> type, WindowCallNode call,ParameterValues captures)
    {
        bool plain=call.Origin==WindowValueOrigin.Default && call.NullTreatment==NullTreatment.Default && call.Offset is null && call.Default is null;
        if(!plain) return new(type,call,captures);
        if(call.WindowName is null && call.InlineWindow is null) return new(type,call.Function,captures);
        return new(type,new OverNode(call.Function,call.InlineWindow,call.WindowName,call.ResultType,call.ConversionId)
            { DeclaredWindow=call.DeclaredWindow },captures);
    }

    private static IEnumerable<SqlNode> All(WindowCallNode call) => Extras(call).Prepend(call.Function);
    private static IEnumerable<SqlNode> Extras(WindowCallNode call)
    {
        if(call.Offset is not null) yield return call.Offset;
        if(call.Default is not null) yield return call.Default;
        if(call.InlineWindow is not null) yield return call.InlineWindow;
        if(call.DeclaredWindow is not null) yield return call.DeclaredWindow;
    }
}
