using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class ExplicitQueryProof
{
    internal static ExplicitScalarBinding? Read(IInvocationOperation terminal, IInvocationOperation render, IInvocationOperation bind,
        IInvocationOperation query, IInvocationOperation profile, MethodBinding renderMethod, MethodBinding bindMethod, ScalarValueType? result,
        SemanticModel model, KnownMethodMatcher matcher, CancellationToken token, ScopedNestedQuery? nested = null)
    {
        var mixedCalls = query.Descendants().OfType<IInvocationOperation>()
            .Select(call => (Call: call, Binding: matcher.Match(call.TargetMethod).Binding))
            .Where(pair => pair.Binding?.ResultRuleId is "window.mixed" or "comparison.mixed" or "conditional.mixed").ToArray();
        bool combined = ReferenceEquals(render, bind);
        bool returning = StructuralSqlOperand.IsReturningCommand(query);
        var valueCalls = ImmutableArray.CreateBuilder<WindowRawInput>();
        if (nested is not null && combined)
        {
            foreach (var call in query.Descendants().OfType<IInvocationOperation>().OrderBy(c => c.Syntax.SpanStart))
            {
                if (matcher.Match(call.TargetMethod).Binding is not { OperationId: "atom.a02.value",
                    EvaluationRecipeId: "capture.after-inputs", ReplayRecipeId: "Korda.Orm.Compilation.CompiledSqlValues.FromCaptured" } method) continue;
                if (call.Arguments.Length != 2 || method.ParameterRoles.Length != 2 ||
                    method.ParameterRoles[0].Role != ArgumentRole.RuntimeValue || method.ParameterRoles[1].Role != ArgumentRole.SqlTypeReference) return null;
                var rawValue = call.Arguments.Single(a => a.Parameter!.Ordinal == 0);
                if (ScalarValueType.Find(rawValue.Parameter!.Type) is not { } carrier) return null;
                var type = call.Arguments.Single(a => a.Parameter!.Ordinal == 1).Value;
                if (type is ILocalReferenceOperation local)
                    type = NameInspectionLiteral.UnchangedLocalInitializer(local) ?? type;
                if (!ScalarExpressionPlanner.UsesFixedDescriptor(model, type, carrier.Member) ||
                    valueCalls.Any(value => value.Call.Syntax.Span.Contains(call.Syntax.Span))) return null;
                valueCalls.Add(new(call, method, rawValue, carrier, carrier.Descriptor));
            }
        }
        if (mixedCalls.Length > 1 || valueCalls.Count != 0 && mixedCalls.Length != 0) return null;
        bool mixed = mixedCalls.Length == 1;
        var rawArgument = mixed ? mixedCalls[0].Call.Arguments.Single(a =>
            mixedCalls[0].Binding!.ParameterRoles[a.Parameter!.Ordinal].Role == ArgumentRole.RuntimeValue) : null;
        bool Outer(IOperation value) => (rawArgument is null || !rawArgument.Value.Syntax.Span.Contains(value.Syntax.Span)) &&
            !valueCalls.Any(input => input.Call.Syntax.Span.Contains(value.Syntax.Span));
        var locals = query.Descendants().Where(Outer).OfType<ILocalReferenceOperation>().OrderBy(r => r.Syntax.SpanStart).ToImmutableArray();
        var table = model.Compilation.GetTypeByMetadataName("Korda.Orm.Table");
        var field = model.Compilation.GetTypeByMetadataName("Korda.Orm.Field`1");
        bool IsDeclaration(ILocalReferenceOperation read) => SymbolEqualityComparer.Default.Equals(read.Type, table) ||
            (nested is not null || returning) && SymbolEqualityComparer.Default.Equals(read.Type?.OriginalDefinition, field);
        var tables = locals.Where(IsDeclaration).ToImmutableArray();
        if (mixed && (!tables.IsEmpty || nested is not null)) return null;
        var handles = locals.Where(read => !IsDeclaration(read)).ToImmutableArray();
        if (handles.IsEmpty || query.DescendantsAndSelf().Where(Outer).Any(op => op is IInstanceReferenceOperation or IParameterReferenceOperation or IAnonymousFunctionOperation))
            return null;
        if (mixed && handles.Any(handle => !mixedCalls[0].Call.Syntax.Span.Contains(handle.Syntax.Span))) return null;
        if (ReadParameters(handles, mixed ? 2 : valueCalls.Count + 1, terminal, model, matcher, token) is not { } slots) return null;
        var (parameters, inputs, known) = slots;

        // The replacement keeps every immutable handle read. Only closed, allocation-free
        // Fluent operations may move into the ordinary profile-replay expression.
        var recipes = ImmutableArray.CreateBuilder<string>();
        using var ids = new RelationId.AllocationScope();
        WindowRawInput? raw = null;
        (IOperation, IField)? symbolic = null;
        if (rawArgument is not null)
        {
            var call = mixedCalls[0].Call;
            var fieldReader = new StructuralSqlOperand(matcher, ImmutableArray.CreateBuilder<string>(), known);
            if (ScalarValueType.Find(rawArgument.Parameter!.Type) is not { } carrier ||
                !fieldReader.TryRead(call.Arguments.Single(a => a.Parameter!.Ordinal == 0), out var value, out _))
                return null;
            var type = value switch
            {
                StructuralCase.IStage stage when mixedCalls[0].Binding!.ResultRuleId == "conditional.mixed" =>
                    rawArgument.Parameter.Name == "match" ? stage.OperandType : stage.ResultType,
                IField source when mixedCalls[0].Binding!.ResultRuleId == "comparison.mixed" || rawArgument.Parameter.Ordinal == 2 => source.TypeDescriptor,
                IField => SqlTypes.Int32.Descriptor,
                _ => null
            };
            if (type is null) return null;
            if (type != carrier.Descriptor && !(type == SqlTypes.NullableText.Descriptor && carrier.Descriptor == SqlTypes.Text.Descriptor)) return null;
            var placeholder = SqlSemanticBuilder.Parameter(new SlotId(1), type);
            var frozen = StructuralArrayModel.RecoverField(new SqlFieldOperand(placeholder, ParameterValues.Empty, type), type, rawArgument);
            symbolic = (rawArgument.Value, frozen);
            raw = new(call, mixedCalls[0].Binding!, rawArgument, carrier, type);
        }
        var reader = new StructuralSqlOperand(matcher, recipes, known, symbolic) { ReadProjectedColumns = nested is not null || returning };
        try
        {
            for (int i = 0; i < valueCalls.Count; i++)
            {
                var input = valueCalls[i];
                var placeholder = SqlSemanticBuilder.Parameter(new SlotId(i + 1), input.Descriptor);
                var frozen = StructuralArrayModel.RecoverField(new SqlFieldOperand(placeholder, ParameterValues.Empty, input.Descriptor),
                    input.Descriptor, input.Call);
                reader.AddRoutineValue(input.Call, frozen, comparison: false, assignment: false);
            }
            IStatementPart? body = nested is null ? reader.Read(query, query.Type!) as IStatementPart : nested.Read(reader, matcher, recipes);
            if (body is null || nested is null && (body is not (Query<object> or ReturningMutation<object>) || !reader.IncludesStructuralQuery || body.DeclaredResult?.Columns.Length != 1) ||
                ids.Used != 0 || valueCalls.Count != 0 && !reader.ReadAllRoutineValues ||
                !tables.Select(r => r.Syntax.Span).ToHashSet().SetEquals(reader.TableReads.Select(r => r.Syntax.Span))) return null;
            if (returning && !QueryExpressions.CapturedSlots(body.StatementNode).ToHashSet().SetEquals(
                Enumerable.Range(1, parameters.Length).Select(slot => new SlotId(slot)))) return null;
            recipes.Add(renderMethod.ReplayRecipeId!);
            if (!combined) recipes.Add(bindMethod.ReplayRecipeId!);
            return new(render, bind, query, handles, profile, bind.Arguments[combined ? 2 : 1].Value, bindMethod, result, recipes.ToImmutable())
                {
                    Window = new(body, parameters, inputs, raw) { Declarations = tables, ValueCalls = valueCalls.ToImmutable() },
                    NestedMapping = nested?.Mapping,
                    ReceiverOperations = reader.ReceiverOperations.ToImmutable()
                };
        }
        catch (Exception e) when (e is StructuralSqlOperand.Unproved or ArgumentException or KordaOrmException) { return null; }
    }

    internal static (ImmutableArray<WindowHandle> Parameters, ImmutableArray<int> Inputs, Dictionary<ILocalSymbol, WindowHandle> Known)?
        ReadParameters(ImmutableArray<ILocalReferenceOperation> handles, int firstSlot, IInvocationOperation terminal,
            SemanticModel model, KnownMethodMatcher matcher, CancellationToken token)
    {
        var inputs = ImmutableArray.CreateBuilder<int>();
        var parameters = ImmutableArray.CreateBuilder<WindowHandle>();
        var known = new Dictionary<ILocalSymbol, WindowHandle>(SymbolEqualityComparer.Default);
        foreach (var read in handles)
        {
            if (!known.TryGetValue(read.Local, out var handle))
            {
                if (read.Local.DeclaringSyntaxReferences.SingleOrDefault()?.GetSyntax(token) is not VariableDeclaratorSyntax variable ||
                    variable.Initializer?.Value is not { } initializer || model.GetOperation(initializer, token) is not IInvocationOperation factory ||
                    matcher.Match(factory.TargetMethod).Binding?.OperationId != "atom.a02.param" ||
                    factory.Arguments is not [{ Value.ConstantValue.Value: string name }, { Value: var descriptor }] ||
                    read.Type is not INamedTypeSymbol { TypeArguments: [var carrier] } type ||
                    !SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, model.Compilation.GetTypeByMetadataName("Korda.Orm.Param`1")) ||
                    read.Local.RefKind != RefKind.None ||
                    variable.Ancestors().OfType<BlockSyntax>().FirstOrDefault() is not { } block || !block.Span.Contains(terminal.Syntax.Span) ||
                    ExplicitBindingProof.HasWrite(block, read.Local, model, token)) return null;
                var id = new SlotId(parameters.Count + firstSlot);
                string sourceType;
                IField? field;
                if ((carrier.SpecialType == SpecialType.System_UInt64 ? ScalarValueType.UInt64 : ScalarValueType.Find(carrier)) is { } scalar)
                {
                    bool optionalText = scalar.Member == nameof(SqlTypes.Text) && ScalarExpressionPlanner.KnownDescriptor(model, descriptor, nameof(SqlTypes.NullableText));
                    if (!optionalText && !ParameterFactoryProof.UsesType(factory, scalar, null, model, matcher)) return null;
                    sourceType = scalar.SourceKeyword(carrier);
                    field = scalar.Member switch
                    {
                        nameof(SqlTypes.UInt64) => Field(SqlTypes.UInt64),
                        nameof(SqlTypes.Int16) => Field(SqlTypes.Int16), nameof(SqlTypes.NullableInt16) => Field(SqlTypes.NullableInt16),
                        nameof(SqlTypes.Float32) => Field(SqlTypes.Float32), nameof(SqlTypes.NullableFloat32) => Field(SqlTypes.NullableFloat32),
                        nameof(SqlTypes.Float64) => Field(SqlTypes.Float64), nameof(SqlTypes.NullableFloat64) => Field(SqlTypes.NullableFloat64),
                        nameof(SqlTypes.Decimal) => Field(SqlTypes.Decimal), nameof(SqlTypes.NullableDecimal) => Field(SqlTypes.NullableDecimal),
                        nameof(SqlTypes.Boolean) => Field(SqlTypes.Boolean), nameof(SqlTypes.NullableBoolean) => Field(SqlTypes.NullableBoolean),
                        nameof(SqlTypes.Int32) => Field(SqlTypes.Int32), nameof(SqlTypes.NullableInt32) => Field(SqlTypes.NullableInt32),
                        nameof(SqlTypes.Int64) => Field(SqlTypes.Int64), nameof(SqlTypes.NullableInt64) => Field(SqlTypes.NullableInt64),
                        nameof(SqlTypes.Text) when optionalText => Field(SqlTypes.NullableText),
                        nameof(SqlTypes.Text) => Field(SqlTypes.Text), nameof(SqlTypes.Binary) => Field(SqlTypes.Binary), _ => null
                    };
                }
                else
                {
                    if (descriptor is not IPropertyReferenceOperation { Property.Name: "Type", Instance: { } owner } property ||
                        !SymbolEqualityComparer.Default.Equals(property.Property.ContainingType.OriginalDefinition,
                            model.Compilation.GetTypeByMetadataName("Korda.Orm.SqlArrayType`2"))) return null;
                    try
                    {
                        var declarationReader = new StructuralSqlOperand(matcher, ImmutableArray.CreateBuilder<string>());
                        if (declarationReader.Read(owner, owner.Type!) is not StructuralArrayType array || ArrayCaptureCarrier.Keyword(array.Descriptor) is not { } keyword ||
                            ClrIdentityBuilder.FromSymbol(carrier, model.Compilation) != array.Descriptor.ClrIdentity) return null;
                        field = array.NamedParameter(id, name);
                        sourceType = keyword;
                    }
                    catch (StructuralSqlOperand.Unproved) { return null; }
                }
                if (field is null) return null;
                handle = new(read.Local, carrier, sourceType, field.TypeDescriptor, field);
                parameters.Add(handle);
                known.Add(read.Local, handle);
                IField Field<T>(SqlType<T> sql) => new Field<T>(sql, SqlSemanticBuilder.Parameter(id, sql.Descriptor) with { DeclaredName = name }, ParameterValues.Empty);
            }
            inputs.Add(parameters.IndexOf(handle));
        }

        return (parameters.ToImmutable(), inputs.ToImmutable(), known);
    }
}
