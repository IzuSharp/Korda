using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal sealed partial class ScalarExpressionEmitter
{
    private const string Orm = "global::Korda.Orm.";
    private const string Frozen = "Korda.Orm.Compilation.CompiledSqlValues.FromCaptured";
    private readonly List<TextChange> edits = [];
    private readonly List<string> recipes = [];
    private readonly StringBuilder helpers = new();
    private readonly CompiledSitePlan site;
    private readonly string owner;
    private int nextGroup;

    internal ScalarExpressionEmitter(CompiledSitePlan site, string owner) => (this.site, this.owner) = (site, owner);

    internal IReadOnlyList<TextChange> Edits => edits;
    internal string Helpers => helpers.ToString();
    internal string Replay { get; private set; } = "";

    internal static bool Supports(ScalarExpressionPlan node) => (ScalarFunctionRecipes.TryGet(node.Binding, out _) ||
        ScalarComparisonRecipe.Matches(node.Binding.OperationId) || ArithmeticRecipe.Kind(node.Binding).HasValue || TextFieldRecipes.Has(node.Binding) || TextFieldRecipes.IsMeasure(node.Binding) || node.Binding.OperationId is
        ("nested.multiset" or "nested.collect" or "query.order" or "query.seek" or "order.key" or "model.n01.multisetsource.read-query" or "model.n01.multiset.read-table" or "model.n01.rowisnull.read-field" or "model.n01.multisetagg.read-row" or "row.static-mapping" or "nested.row" or "nested.multiset-agg" or "nested.multiset-agg-distinct" or "atom.a02.one" or "atom.a02.zero" or "atom.a02.two" or "atom.a02.value" or "atom.a02.literal" or
        "metadata.a01.field.as" or "select.where" or "select.projection" or "select.projection-shape" or "select.distinct-projection" or "atom.a04.true" or "atom.a04.false" or "atom.a04.unknown" or
        "atom.a04.and" or "atom.a04.or" or "atom.a04.not") ||
        QueryOrderProof.Set(node.Binding.OperationId) || QueryOrderProof.Page(node.Binding.OperationId) || node.Collector is not null || FixedRowComparison.IsOperation(node.Binding.OperationId) || IntegerFieldRecipe.TryGet(node.Binding, out _)) && node.Operands.All(Supports);

    internal static ScalarExpressionEmitter Build(ScalarExpressionPlan root, CompiledSitePlan site,
        VariantPlan variant, CaptureReplayPlan replay, string owner)
    {
        var emitter = new ScalarExpressionEmitter(site, owner);
        var result = emitter.Emit(root, root: true);
        emitter.Replay = result.Replay;
        if (site.DtoProjection is { WholeProject: null } dto)
        {
            var field = dto.Field.Syntax.Span;
            var select = dto.Select.Syntax.Span;
            emitter.edits.Add(new(TextSpan.FromBounds(select.Start, field.Start), ""));
            emitter.edits.Add(new(TextSpan.FromBounds(field.End, select.End), ""));
            emitter.recipes.Add(dto.AliasBinding.ReplayRecipeId!);
            emitter.recipes.Add(dto.ProjectBinding.ReplayRecipeId!);
            emitter.recipes.Add("Korda.Orm.Sql.Select");
            string alias = Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(dto.Alias, true);
            emitter.Replay = $"{Orm}Sql.Select({Orm}Sql.Project<{dto.ResultTypeName}>({Orm}FieldOperations.As({result.Replay}, {alias})))";
        }
        else if (!root.IsQuery)
        {
            emitter.recipes.Add("Korda.Orm.Sql.Select");
            emitter.Replay = Orm + "Sql.Select(" + result.Replay + ")";
        }
        var used = site.BindingBoundaries.Single().Layouts.Values.SelectMany(l => l.OccurrenceTokenMap)
            .Select(o => o.SourceId).Distinct().Order();
        var ordinals = Enumerable.Range(0, site.Captures.Length);
        if (!result.Ordinals.SequenceEqual(ordinals) || !variant.UsedCaptureOrdinals.Order().SequenceEqual(used) ||
            !replay.ReplayRecipeIds.SequenceEqual(emitter.recipes) || !replay.FrozenCaptures.SequenceEqual(
                ordinals.Select(i => new ReplayBinding(i, i, null, null))))
            throw RewriteVerifier.Invalid("The scalar evaluation, replay and capture inventories differ.");
        return emitter;
    }

    internal static ScalarExpressionEmitter BuildConditional(ConditionalProjection choice, CompiledSitePlan site,
        CaptureReplayPlan replay, string owner)
    {
        if (site.Variants.Length != 2 || !site.Captures.IsEmpty || !replay.FrozenCaptures.IsEmpty ||
            (uint)choice.SelectorStep >= (uint)site.EvaluationSteps.Length ||
            site.EvaluationSteps[choice.SelectorStep] is not { Kind: EvaluationStepKind.Selector } selector ||
            selector.SourceSpan != choice.Source.Condition.Syntax.Span ||
            !replay.ReplayRecipeIds.SequenceEqual([choice.WhenTrue.Binding.ReplayRecipeId!, choice.WhenFalse.Binding.ReplayRecipeId!, "Korda.Orm.Sql.Select"]))
            throw RewriteVerifier.Invalid("The conditional selector or frozen recipes differ from the plan.");
        var emitter = new ScalarExpressionEmitter(site, owner);
        string Arm(ScalarExpressionPlan arm, int index)
        {
            var variant = site.Variants[index];
            var symbol = arm.Invocation.TargetMethod;
            if (variant.VariantIndex != index || variant.SelectorPath is not [var decision] ||
                decision != new SelectorDecision(choice.SelectorStep, index) || !variant.UsedCaptureOrdinals.IsEmpty ||
                arm.Invocation.Syntax != (index == 0 ? choice.Source.WhenTrue : choice.Source.WhenFalse)!.Syntax ||
                symbol.OriginalDefinition.GetDocumentationCommentId() != arm.Binding.DocumentationId ||
                symbol.ContainingAssembly.Name != "Korda.Orm.Language" || !symbol.Parameters.IsEmpty ||
                symbol.Name is not ("Zero" or "One" or "Two") || arm.Binding.ReplayRecipeId != "Korda.Orm.Sql." + symbol.Name)
                throw RewriteVerifier.Invalid("Invalid structural arm or variant dispatch.");
            emitter.edits.Add(new(arm.Invocation.Syntax.Span, "new " + owner + ".Args(" + (index == 0 ? "true" : "false") + ")"));
            return Orm + "Sql." + symbol.Name + "()";
        }
        string first = Arm(choice.WhenTrue, 0), second = Arm(choice.WhenFalse, 1);
        emitter.helpers.AppendLine("    internal readonly struct Args(bool first) { internal readonly bool First = first; }");
        emitter.Replay = Orm + "Sql.Select(field.First ? " + first + " : " + second + ")";
        return emitter;
    }

    private static string ReplayLiteral(object? value, ScalarValueType type)
    {
        string operand = value is null ? "null" : LiteralOperand(value);
        if (type.Descriptor.Nullability == SqlNullability.Nullable) operand = "(" + type.Keyword + ")" + operand;
        return Orm + "Sql.Literal(" + operand + ")";
    }

    private static string LiteralOperand(object value) => value switch
    {
        sbyte integer => "(sbyte)" + integer.ToString(CultureInfo.InvariantCulture),
        byte integer => "(byte)" + integer.ToString(CultureInfo.InvariantCulture),
        short integer => "(short)" + integer.ToString(CultureInfo.InvariantCulture),
        ushort integer => "(ushort)" + integer.ToString(CultureInfo.InvariantCulture),
        uint integer => "(uint)" + integer.ToString(CultureInfo.InvariantCulture),
        int integer => integer.ToString(CultureInfo.InvariantCulture),
        long wide => wide.ToString(CultureInfo.InvariantCulture) + "L",
        bool flag => flag ? "true" : "false",
        string text => Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(text, quote: true),
        double number => FormattableString.Invariant($"global::System.BitConverter.Int64BitsToDouble(unchecked((long)0x{BitConverter.DoubleToInt64Bits(number):X16}UL))"),
        decimal exact => DecimalOperand(exact),
        System.Numerics.BigInteger integer => "new global::System.Numerics.BigInteger(global::System.Convert.FromBase64String(\"" +
            Convert.ToBase64String(integer.ToByteArray()) + "\"))",
        _ => throw RewriteVerifier.Invalid("Unknown structural literal carrier.")
    };

    private static string DecimalOperand(decimal value)
    {
        // Preserve the sign and scale that contribute to structural template identity.
        var bits = decimal.GetBits(value);
        return FormattableString.Invariant($"new decimal({bits[0]}, {bits[1]}, {bits[2]}, {(bits[3] < 0 ? "true" : "false")}, {(bits[3] >> 16) & 0xff})");
    }

    internal sealed record Group(string Type, ImmutableArray<int> Ordinals, string Replay);

    internal Group Emit(ScalarExpressionPlan node, bool root)
    {
        var call = node.Invocation;
        var method = call.TargetMethod;
        if (call.Syntax is not InvocationExpressionSyntax syntax ||
            method.OriginalDefinition.GetDocumentationCommentId() != node.Binding.DocumentationId ||
            method.ContainingAssembly.Name != "Korda.Orm.Language" || node.Binding.ReplayRecipeId is not { } recipe)
            throw RewriteVerifier.Invalid("Unbound scalar expression.");

        // Rewrite only the original callee (and extension separator). All C# arguments, names,
        // conversions and nested calls stay at their respective evaluation boundaries.
        int number = nextGroup++;
        string function = "Evaluate" + number;
        string type = root ? "Args" : "Group" + number;
        if (node.Collector is { } collector) return EmitCollector(node, collector, syntax, function, type);
        bool instanceRangeEnd = FixedRowComparison.IsInstanceRangeEnd(method);
        bool instanceOperand = ScalarFieldCompiler.OperandRead(method);
        bool sourceRecovery = NestedQueryProof.Recovery(method);
        if (syntax.Expression is MemberAccessExpressionSyntax access && (instanceRangeEnd || instanceOperand || sourceRecovery ||
            method.IsExtensionMethod && call.Arguments.Any(a => a.Parameter?.Ordinal == 0 &&
                access.Expression.Span.Contains(a.Value.Syntax.Span))))
        {
            edits.Add(new(new TextSpan(access.Expression.SpanStart, 0), owner + "." + function + "("));
            edits.Add(new(TextSpan.FromBounds(access.Expression.Span.End, syntax.ArgumentList.OpenParenToken.Span.End),
                syntax.ArgumentList.Arguments.Count == 0 ? "" : ","));
        }
        else edits.Add(new(syntax.Expression.Span, owner + "." + function));

        var children = node.Operands.Select(child => Emit(child, root: false)).ToArray();
        if (node.ReceiverProperty is { } property)
        {
            if (call.Instance is not IPropertyReferenceOperation { Property.GetMethod: { } getter, Syntax: MemberAccessExpressionSyntax select } ||
                !instanceOperand || getter.OriginalDefinition.GetDocumentationCommentId() != property.DocumentationId ||
                property.OperationId != "model.n01.multisetsource.read-fields" || property.ReplayRecipeId is null)
                throw RewriteVerifier.Invalid("A multiset field receiver requires its bound property getter.");
            edits.Add(new(TextSpan.FromBounds(select.Expression.Span.End, select.Span.End), ""));
            recipes.Add(property.ReplayRecipeId);
        }
        var sources = new SortedDictionary<int, string>();
        var parameters = new List<string>();
        var replayOperands = new List<string>();
        int child = 0;
        void AddChild(string name)
        {
            var nested = children[child++];
            parameters.Add(nested.Type + " " + name);
            foreach (int slot in nested.Ordinals) sources.Add(slot, name + ".C" + slot);
            replayOperands.Add(nested.Replay);
        }
        if (instanceRangeEnd || instanceOperand || sourceRecovery) AddChild("@step");
        for (int i = 0; i < method.Parameters.Length; i++)
        {
            var parameter = method.Parameters[i];
            string name = "@" + parameter.Name;
            if (QueryOrderProof.Page(node.Binding.OperationId) && QueryOrderProof.FixedPageArgument(method, parameter))
            {
                parameters.Add(parameter.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + " " + name);
                replayOperands.Add(node.ConstantValue switch {
                    true => "true", false => "false", int count => count.ToString(CultureInfo.InvariantCulture),
                    _ => throw RewriteVerifier.Invalid("A structural page argument needs its proved constant.")
                });
            }
            else if (QueryOrderProof.Page(node.Binding.OperationId) && call.Arguments.Any(a => a.Parameter?.Ordinal == i && QueryOrderProof.ClearPage(a)))
            {
                parameters.Add(Orm + "IField? " + name);
                replayOperands.Add("null");
            }
            else if (node.Binding.OperationId == "query.order" && QueryOrderProof.Positions(parameter.Type) && node.ConstantValue is ImmutableArray<int> positions)
            {
                parameters.Add("params int[] " + name);
                replayOperands.Add("new int[] { " + string.Join(", ", positions.Select(p => p.ToString(CultureInfo.InvariantCulture))) + " }");
            }
            else if (node.Binding.OperationId == "order.key" && QueryOrderProof.Enum(parameter.Type))
            {
                var argument = call.Arguments.Single(a => a.Parameter?.Ordinal == i);
                string declaration = Orm + parameter.Type.Name;
                parameters.Add(declaration + " " + name + (parameter.IsOptional ? " = default" : ""));
                replayOperands.Add("(" + declaration + ")" + QueryOrderProof.EnumValue(argument).ToString(CultureInfo.InvariantCulture));
            }
            else if (instanceOperand && node.ConstantValue is int fieldIndex)
            {
                var declared = ScalarValueType.Find(method.TypeArguments.Single())!;
                parameters.Add((i == 0 ? "int" : Orm + "SqlType<" + declared.Keyword + ">") + " " + name);
                replayOperands.Add(i == 0 ? fieldIndex.ToString(CultureInfo.InvariantCulture) : Orm + "SqlTypes." + declared.Member);
            }
            else if (node.Binding.OperationId == "row.static-mapping" && i == 1 && node.ConstantValue is string mapping)
            {
                string declaration = parameter.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                parameters.Add(declaration + " " + name);
                replayOperands.Add("new " + declaration + "(" + Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(mapping, true) + ")");
            }
            else if ((DtoProjectionProof.DeclaredNested(method) || QueryOrderProof.Collection(method) && NestedQueryProof.Collection(method)) && i is 1 or 2)
            {
                parameters.Add((i == 1 ? "string?" : Orm + "NestedBudget?") + " " + name + " = null");
                replayOperands.Add("null");
            }
            else if ((node.Binding.OperationId == "metadata.a01.field.as" || node.Binding.OperationId == "nested.multiset" && method.Name == nameof(Sql.AsMultiset)) && parameter.Ordinal == 1 && node.ConstantValue is string alias)
            {
                parameters.Add("string " + name);
                replayOperands.Add(Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(alias, true));
            }
            else if (ScalarValueType.Find(parameter.Type) is { } scalar)
            {
                string value = name;
                string? rowDegreeReplay = null;
                if (i == 0 && node.Binding.OperationId == "atom.a02.value" && node.Operands is [var size] &&
                    FixedRowComparison.DegreeAccessor(size.Invocation.TargetMethod) && size.ConstantValue is int degree)
                {
                    var nested = children[child++];
                    parameters.Add(nested.Type + " " + name);
                    foreach (int slot in nested.Ordinals) sources.Add(slot, name + ".C" + slot);
                    value = degree.ToString(CultureInfo.InvariantCulture);
                    rowDegreeReplay = nested.Replay;
                }
                else parameters.Add(scalar.Keyword + " " + name);
                int? capture = node.CaptureOrdinal ?? node.RawOperands.SingleOrDefault(r => r.ParameterOrdinal == i)?.CaptureOrdinal;
                if (capture is int ordinal)
                {
                    if ((uint)ordinal >= (uint)site.Captures.Length)
                        throw RewriteVerifier.Invalid("The expression references an unavailable capture.");
                    var slot = site.Captures[ordinal];
                    bool inferredText = ScalarValueType.UsesInferredText(node.Binding, method) ||
                        (node.Binding.OperationId is "row.compare" or "row.range" or "row.overlaps" or "query.seek" || ScalarComparisonRecipe.Matches(node.Binding.OperationId)) &&
                        scalar.Carrier == SpecialType.System_String &&
                        slot.Descriptor == SqlTypes.NullableText.Descriptor;
                    var expectedDescriptor = inferredText ? SqlTypes.NullableText.Descriptor : scalar.Descriptor;
                    if (slot.CaptureGuard is not null ||
                        slot.ParameterOrdinal != i || ScalarValueType.Find(slot.ValueType) != scalar ||
                        slot.Descriptor != expectedDescriptor || slot.Operation.SourceSpan != syntax.Span || slot.Ordinal != ordinal ||
                        !site.EvaluationGroups.Any(g => g.SourceSpan == syntax.Span && g.Result.Slots.Any(s =>
                            s.CaptureOrdinal == ordinal && s.ResultOrdinal == slot.ResultOrdinal)))
                        throw RewriteVerifier.Invalid("The expression does not own this scalar capture.");
                    string descriptor = method.Parameters.Any(p => p.Name == "type") ? "@type" :
                        inferredText ? Orm + "Sql.GetDataType<string>()" : Orm + "SqlTypes." + scalar.Member;
                    sources.Add(ordinal, Orm + "ParameterCapture.Capture(" + descriptor + ", " + value + ")");
                    string frozen = "global::" + Frozen + "(in field.C" + ordinal + ")";
                    replayOperands.Add(rowDegreeReplay is null ? frozen : "(" + rowDegreeReplay + ", " + frozen + ").Item2");
                }
            }
            else if (FixedRowComparison.SqlRowSequence(parameter.Type) is not null && child < children.Length &&
                node.Operands[child].Collector is not null) AddChild(name);
            else if (FixedRowComparison.FieldSequence(parameter.Type) is not null && child < children.Length &&
                FixedRowComparison.FieldAccessor(node.Operands[child].Invocation.TargetMethod)) AddChild(name);
            else if ((FixedRowComparison.SqlRowSequence(parameter.Type) ?? FixedRowComparison.FieldSequence(parameter.Type) ?? QueryOrderProof.Sequence(parameter.Type)) is { } rowElement)
            {
                var argument = call.Arguments.Single(a => a.Parameter?.Ordinal == i);
                var elements = FixedRowComparison.SequenceElements(argument.Value) ??
                    throw RewriteVerifier.Invalid("The SQL row list has no finite source.");
                var items = children.AsSpan(child, elements.Length).ToArray();
                child += items.Length;
                string listFunction = function + "List", listType = type + "List";
                var listSources = new SortedDictionary<int, string>();
                var listParameters = new List<string>();
                for (int index = 0; index < items.Length; index++)
                {
                    listParameters.Add(items[index].Type + " item" + index);
                    foreach (int slot in items[index].Ordinals)
                    {
                        listSources.Add(slot, $"item{index}.C{slot}");
                        sources.Add(slot, $"{name}.C{slot}");
                    }
                }
                EmitHelper(listType, listFunction, listParameters, listSources);
                RewriteRowList(argument, elements, owner + "." + listFunction);
                parameters.Add(listType + " " + name);
                replayOperands.Add("new " + rowElement.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) +
                    "[] { " + string.Join(", ", items.Select(item => item.Replay)) + " }");
            }
            else if (FixedRowComparison.IsDynamicRecord(parameter.Type) || FixedRowComparison.DynamicRecordSequence(parameter.Type))
            {
                parameters.Add((parameter.IsParams ? "params " : "") + parameter.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + " " + name);
                replayOperands.Add(EmitDynamicRows(node, parameter, name, function, sources));
            }
            else if (FixedRowComparison.ObjectSequence(parameter.Type))
            {
                var argument = call.Arguments.Single(a => a.Parameter?.Ordinal == i);
                var carriers = FixedRowComparison.ObjectCarriers(argument.Value) ??
                    throw RewriteVerifier.Invalid("The boxed row has no known scalar carriers.");
                var captures = node.RawOperands.Where(r => r.ParameterOrdinal == i).ToArray();
                if (captures.Length != carriers.Length)
                    throw RewriteVerifier.Invalid("The boxed row does not match its capture inventory.");
                string declaration = parameter.Type is IArrayTypeSymbol ? "object?[]" : "global::System.Collections.Generic.IEnumerable<object?>";
                parameters.Add((parameter.IsParams ? "params " : "") + declaration + " " + name);
                string array = parameter.Type is IArrayTypeSymbol ? name : "((object?[])" + name + ")";
                var replayFields = new List<string>();
                for (int index = 0; index < carriers.Length; index++)
                {
                    int ordinal = captures[index].CaptureOrdinal;
                    var slot = site.Captures[ordinal];
                    var boxedType = ScalarValueType.Find(carriers[index])!;
                    if (slot.ParameterOrdinal != i || ScalarValueType.Find(slot.ValueType) != boxedType || slot.Operation.SourceSpan != syntax.Span)
                        throw RewriteVerifier.Invalid("The boxed component has no capture at its source boundary.");
                    string descriptor = boxedType.Carrier == SpecialType.System_String && slot.Descriptor == SqlTypes.NullableText.Descriptor
                        ? Orm + "Sql.GetDataType<string>()" : Orm + "SqlTypes." + boxedType.Member;
                    sources.Add(ordinal, $"{Orm}ParameterCapture.Capture({descriptor}, ({boxedType.Keyword}){array}[{index}]!)");
                    replayFields.Add($"global::{Frozen}(in field.C{ordinal})");
                }
                replayOperands.Add("new " + Orm + "IField[] { " + string.Join(", ", replayFields) + " }");
            }
            else if ((FixedRowComparison.RecordSequence(parameter.Type) ??
                (FixedRowComparison.IsRecord(parameter.Type) ? (INamedTypeSymbol)parameter.Type : null)) is { } record)
            {
                bool list = !FixedRowComparison.IsRecord(parameter.Type);
                int count = list ? FixedRowComparison.RecordSequenceLength(call.Arguments.Single(a => a.Parameter?.Ordinal == i).Value)
                    ?? throw RewriteVerifier.Invalid("The row list has no proved finite source.") : 1;
                var captures = node.RawOperands.Where(r => r.ParameterOrdinal == i).ToArray();
                if (captures.Length != count * record.Arity)
                    throw RewriteVerifier.Invalid("The fixed row records have incomplete capture slots.");
                parameters.Add((parameter.IsParams ? "params " : "") + parameter.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + " " + name);
                string array = parameter.Type is IArrayTypeSymbol ? name : "((" + record.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + "[])" + name + ")";
                var replayFields = new List<string>();
                for (int index = 0; index < captures.Length; index++)
                {
                    int component = index % record.Arity;
                    string source = list ? array + "[" + (index / record.Arity) + "]" : name;
                    int ordinal = captures[index].CaptureOrdinal;
                    var scalarType = ScalarValueType.Find(record.TypeArguments[component]);
                    if ((uint)ordinal >= (uint)site.Captures.Length || scalarType is null)
                        throw RewriteVerifier.Invalid("The fixed row record has an unknown component.");
                    var slot = site.Captures[ordinal];
                    bool inferredText = scalarType.Carrier == SpecialType.System_String && slot.Descriptor == SqlTypes.NullableText.Descriptor;
                    if (slot.Ordinal != ordinal || slot.ParameterOrdinal != i || slot.CaptureGuard is not null ||
                        slot.Operation.SourceSpan != syntax.Span || ScalarValueType.Find(slot.ValueType) != scalarType ||
                        (!inferredText && slot.Descriptor != scalarType.Descriptor) ||
                        !site.EvaluationGroups.Any(g => g.SourceSpan == syntax.Span &&
                            g.Result.Slots.Any(s => s.CaptureOrdinal == ordinal && s.ResultOrdinal == slot.ResultOrdinal)))
                        throw RewriteVerifier.Invalid("The fixed row record does not own its typed capture.");
                    string descriptor = inferredText ? Orm + "Sql.GetDataType<string>()" : Orm + "SqlTypes." + scalarType.Member;
                    sources.Add(ordinal, $"{Orm}ParameterCapture.Capture({descriptor}, {source}.Value{component + 1})");
                    replayFields.Add($"global::{Frozen}(in field.C{ordinal})");
                }
                string[] rows = [.. replayFields.Chunk(record.Arity).Select(fields => Orm + "Sql.Row(" + string.Join(", ", fields) + ")")];
                string rowType = Orm + "RowExpression<" + string.Join(", ", record.TypeArguments.Select(t => t.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat))) + ">";
                replayOperands.Add(list ? "new " + rowType + "[] { " + string.Join(", ", rows) + " }" : rows.Single());
            }
            else if (node.ConstantValue is ComparisonKind comparator && node.Binding.OperationId is "row.compare" or "row.subquery-compare" or "row.quantified" &&
                node.Binding.ParameterRoles[i].Role == ArgumentRole.StructuralConstant)
            {
                if (call.Arguments.Single(a => a.Parameter?.Ordinal == i).Value.ConstantValue.Value is not int value ||
                    value != (int)comparator || !Enum.IsDefined(comparator))
                    throw RewriteVerifier.Invalid("The row comparison token differs from its bound constant.");
                parameters.Add(Orm + "ComparisonKind " + name);
                replayOperands.Add(Orm + "ComparisonKind." + comparator);
            }
            else if (child < children.Length) AddChild(name);
            else if (parameter.Type is INamedTypeSymbol { OriginalDefinition.MetadataName: "SqlType`1",
                TypeArguments: [var carrier] } && ScalarValueType.Find(carrier) is { } declared)
                parameters.Add(Orm + "SqlType<" + declared.Keyword + "> " + name);
            else throw RewriteVerifier.Invalid("Unsupported scalar helper parameter.");
        }

        string replay = node.Binding.OperationId switch
        {
            "atom.a02.value" when recipe == Frozen && node.CaptureOrdinal.HasValue => replayOperands.Single(),
            "atom.a02.literal" when recipe == "Korda.Orm.Sql.Literal" && ScalarValueType.UsesInferredText(node.Binding, method) &&
                call.Arguments.Single().Value.ConstantValue is { HasValue: true } constant && Equals(constant.Value, node.ConstantValue) =>
                Orm + "Sql.Literal<string>(" + (node.ConstantValue is null ? "null!" : LiteralOperand(node.ConstantValue)) + ")",
            "atom.a02.literal" when recipe == "Korda.Orm.Sql.Literal" &&
                ScalarLiteralConstant.Read(call.Arguments.Single(a => a.Parameter?.Ordinal == 0).Value, site.Site.MaxSqlBytes, out _) is { HasValue: true } constant &&
                Equals(constant.Value, node.ConstantValue) =>
                ReplayLiteral(constant.Value, ScalarValueType.Find(method.Parameters[0].Type)!),
            "atom.a02.one" or "atom.a02.zero" or "atom.a02.two" or "atom.a04.true" or "atom.a04.false" or "atom.a04.unknown"
                when recipe == "Korda.Orm.Sql." + method.Name => Orm + "Sql." + method.Name + "()",
            "select.projection-shape" when recipe == "Korda.Orm.Sql.Project" && method.TypeArguments is [var projected] =>
                Orm + "Sql.Project<" + projected.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + ">(" + replayOperands.Single() + ")",
            // A record field reads the schema row. Construct the frozen values row too, with ordinary slot allocation and validation.
            "row.record" when recipe == "Korda.Orm.ExtendedRowOperations.Record" && replayOperands.Count == 2 =>
                "(" + replayOperands[0] + ", " + replayOperands[1] + ")." +
                    (node.RecordRowProperty?.OperationId == "model.n01.record.read-valuesrow" ? "Item2" : "Item1"),
            "model.n01.multisetsource.read-query" when sourceRecovery && replayOperands.Count == 2 =>
                replayOperands[0] + ".AsQuery(" + replayOperands[1] + ")",
            "row.components" when instanceOperand && replayOperands.Count == 3 =>
                replayOperands[0] + (node.ReceiverProperty is null ? ".Field(" : ".Fields.Field(") + replayOperands[1] + ", " + replayOperands[2] + ")",
            "row.range" when replayOperands.Count == 2 && (instanceRangeEnd && recipe == "Korda.Orm.RowBetweenAnd.And" ||
                recipe == "Korda.Orm.ExtendedRowOperations.And" && (FixedRowComparison.IsRecord(method.Parameters[1].Type) || FixedRowComparison.IsDynamicRecord(method.Parameters[1].Type))) =>
                replayOperands[0] + ".And(" + replayOperands[1] + ")",
            "row.constructor" when method.Name == nameof(Sql.RowValues) && recipe == "Korda.Orm.Sql.Row" &&
                (node.RawOperands.Length == method.Arity || FixedRowComparison.ObjectSequence(method.Parameters[0].Type)) =>
                Orm + "Sql.Row(" + string.Join(", ", replayOperands) + ")",
            _ when replayOperands.Count > 0 && recipe == method.ContainingType.ToDisplayString() + "." + method.Name =>
                "global::" + recipe + "(" + string.Join(", ", replayOperands) + ")",
            _ => throw RewriteVerifier.Invalid("The scalar expression has no matching frozen replay operation.")
        };
        recipes.Add(recipe);
        if (node.RecordRowProperty is { } recordProperty)
        {
            if (call.Parent is not IPropertyReferenceOperation { Property.GetMethod: { } getter, Syntax: MemberAccessExpressionSyntax selection } ||
                getter.OriginalDefinition.GetDocumentationCommentId() != recordProperty.DocumentationId ||
                recordProperty.ReplayRecipeId is null)
                throw RewriteVerifier.Invalid("The compiled record row must be selected by its original bound getter.");
            edits.Add(new(TextSpan.FromBounds(selection.Expression.Span.End, selection.Span.End), ""));
            recipes.Add(recordProperty.ReplayRecipeId);
        }
        EmitHelper(type, function, parameters, sources);
        return new(type, [.. sources.Keys], replay);
    }

    private void RewriteRowList(IArgumentOperation argument, ImmutableArray<IOperation> elements, string function)
    {
        bool expanded = argument.ArgumentKind == ArgumentKind.ParamArray;
        var source = RuntimeValuePlanner.SourceExpression(argument);
        // Erase only the converted container type. Surrounding checked/unchecked expressions
        // still govern the arithmetic in the original element expressions.
        if (!expanded)
        {
            while (true)
            {
                if (source is ParenthesizedExpressionSyntax grouped) source = grouped.Expression;
                else if (source is CheckedExpressionSyntax checkedContext) source = checkedContext.Expression;
                else if (source is PostfixUnaryExpressionSyntax suppressed &&
                    suppressed.RawKind == (int)Microsoft.CodeAnalysis.CSharp.SyntaxKind.SuppressNullableWarningExpression)
                    source = suppressed.Operand;
                else if (source is CastExpressionSyntax cast)
                {
                    edits.Add(new(TextSpan.FromBounds(cast.OpenParenToken.SpanStart, cast.CloseParenToken.Span.End), ""));
                    source = cast.Expression;
                }
                else break;
            }
            if (source is not (ArrayCreationExpressionSyntax or ImplicitArrayCreationExpressionSyntax or CollectionExpressionSyntax))
                throw RewriteVerifier.Invalid("The SQL row list has no array construction to rewrite.");
        }
        if (elements.IsEmpty)
        {
            edits.Add(new(source.Span, function + "()"));
            return;
        }
        static TextSpan ElementSpan(IOperation element)
        {
            var syntax = element.Syntax;
            while (syntax.Parent is ParenthesizedExpressionSyntax or CheckedExpressionSyntax) syntax = syntax.Parent;
            return syntax.Span;
        }
        var first = ElementSpan(elements[0]);
        var last = ElementSpan(elements[^1]);
        var open = new TextChange(TextSpan.FromBounds(expanded ? first.Start : source.SpanStart, first.Start), function + "(");
        // An expanded list and its first reduced extension call can both start at the receiver.
        // The list encloses the child expression, including its generated extension helper.
        int nestedOpen = open.Span.IsEmpty ? edits.FindIndex(edit => edit.Span == open.Span) : -1;
        if (nestedOpen < 0) edits.Add(open);
        else edits.Insert(nestedOpen, open);
        edits.Add(new(TextSpan.FromBounds(last.End, expanded ? last.End : source.Span.End), ")"));
    }

    private void EmitHelper(string type, string function, List<string> parameters, SortedDictionary<int, string> sources)
    {
        string Token(int i) => Orm + "CapturedParameter<" + ScalarValueType.Of(site.Captures[i].Descriptor).Keyword + ">";
        var ordinals = sources.Keys.ToImmutableArray();
        string fields = string.Join(" ", ordinals.Select(i => $"internal readonly {Token(i)} C{i} = c{i};"));
        string constructor = ordinals.IsEmpty ? "" : "(" + string.Join(", ", ordinals.Select(i => $"{Token(i)} c{i}")) + ")";
        helpers.AppendLine($"    internal readonly struct {type}{constructor} {{ {fields} }}");
        // The node's capture runs in the helper body, after C# evaluated every source operand.
        // This also applies when a static extension call puts a named raw right operand first.
        helpers.AppendLine($"    internal static {type} {function}({string.Join(", ", parameters)}) => new({string.Join(", ", sources.Values)});");
    }
}
