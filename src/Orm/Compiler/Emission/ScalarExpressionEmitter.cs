using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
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
    private const string FrozenDeclaration = "Korda.Orm.Execution.CompiledParameterReplay.FromCaptured";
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

    internal static bool Supports(ScalarExpressionPlan node) => (node.ConstantValue is ScopedTableRowQuery or ConstantPreference or WindowValueCall || node.NamedParameter.HasValue || node.Declaration is not null || node.RangePredicate is not null || node.ConstantValue is RecordPredicate or ScalarFieldModel or ScalarConversion or ScalarCastModel or ScalarPattern or ScalarConditional or ScalarCaseStage || ConditionalFieldRecipe.Matches(node.Binding) || BooleanRecipe.IsFold(node.Binding) || BooleanRecipe.IsDeclaredText(node.Binding.OperationId) || BooleanRecipe.Arity(node.Binding.OperationId) is not null || ScalarFunctionRecipes.TryGet(node.Binding, out _) ||
        DocumentScalar.Function(node.Binding.OperationId).HasValue || DocumentOption.Matches(node.Binding.OperationId) ||
        DocumentScalar.ModelRead(node.Binding.OperationId) || DocumentScalar.ModelReplace(node.Binding.OperationId) || TemporalFieldRecipes.Function(node.Binding).HasValue || AggregateFieldRecipes.Function(node.Binding).HasValue ||
        ScalarModelSlot.Replacement(node.Binding) is not null || ScalarModelSlot.Operand(node.Binding) is not null ||
        node.Binding.OperationId is "comparison.quantified" or "advanced.range.contains" || ScalarComparisonRecipe.Matches(node.Binding.OperationId) || ArithmeticRecipe.IsUnaryPlus(node.Binding) || ArithmeticRecipe.Kind(node.Binding).HasValue || TextFieldRecipes.Has(node.Binding) || TextFieldRecipes.IsMeasure(node.Binding) || node.Binding.OperationId is
        ("nested.multiset" or "nested.collect" or "query.order" or "query.seek" or "order.key" or "model.n01.multisetsource.read-query" or "model.n01.multiset.read-table" or "model.n01.rowisnull.read-field" or "model.n01.multisetagg.read-row" or "row.static-mapping" or "metadata.a01.row.field" or "model.e07.withAggregateFields" or "nested.row" or "nested.optional-row" or "nested.multiset-agg" or "nested.multiset-agg-distinct" or "metadata.a01.field.as" or "select.projection-shape" or "atom.a02.one" or "atom.a02.zero" or "atom.a02.two" or "atom.a02.value" or "atom.a02.literal" or
        "select.where" or "select.projection" or "select.distinct-projection" or "atom.a04.noCondition" or "atom.a04.true" or "atom.a04.false" or "atom.a04.unknown") ||
        QueryOrderProof.Set(node.Binding.OperationId) || QueryOrderProof.Page(node.Binding.OperationId) || node.Collector is not null || FixedRowComparison.IsOperation(node.Binding.OperationId) || IntegerFieldRecipe.TryGet(node.Binding, out _)) && node.Operands.All(Supports);

    internal static ScalarExpressionEmitter Build(ScalarExpressionPlan root, CompiledSitePlan site,
        VariantPlan variant, CaptureReplayPlan replay, string owner)
    {
        var emitter = new ScalarExpressionEmitter(site, owner);
        Group result;
        if (root.ConstantValue is ScopedTableRowQuery scoped)
            result = emitter.EmitScopedQuery(root, scoped);
        else if (site.DtoProjection is { OutputFields.Length: 1 } retained && root.Operands is [{ Operands: [var item] }] &&
            (item.ConstantValue as RetainedTableBag ??
                (item.Operands is [{ ConstantValue: RetainedTableBag wrapped }] ? wrapped : null)) is { } bag)
            result = emitter.EmitRetainedTableBag(retained, root, bag);
        else if (site.DtoProjection is { IsFlat: true } dto)
            result = emitter.EmitProjection(dto, root);
        else
        {
            result = emitter.Emit(root, root: true);
            if (!root.IsQuery)
            {
                emitter.recipes.Add("Korda.Orm.Sql.Select");
                result = result with { Replay = Orm + "Sql.Select(" + result.Replay + ")" };
            }
        }
        emitter.Replay = result.Replay;
        var used = site.BindingBoundaries.Single().Layouts.Values.SelectMany(l => l.OccurrenceTokenMap)
            .Select(o => o.SourceId).Distinct().Order();
        var ordinals = Enumerable.Range(0, site.Captures.Length).Skip(site.Site.QueryLocal?.DiscardedDefinitions.Length ?? 0);
        if (!result.Ordinals.SequenceEqual(ordinals) || !variant.UsedCaptureOrdinals.Order().SequenceEqual(used) ||
            !replay.ReplayRecipeIds.SequenceEqual(emitter.recipes) || !replay.FrozenCaptures.SequenceEqual(
                ordinals.Select(i => new ReplayBinding(i, i, null, null))))
            throw RewriteVerifier.Invalid("The scalar evaluation, replay and capture inventories differ.");
        return emitter;
    }

    private Group EmitProjection(DtoProjection dto, ScalarExpressionPlan root)
    {
        var captures = new SortedDictionary<int, string>();
        var args = new List<string>();
        var replay = new List<string>();
        var select = dto.Select.Syntax.Span;
        int position = select.Start;
        for (int i = 0; i < dto.Columns.Length; i++)
        {
            var column = dto.Columns[i];
            var field = column.Field.Syntax.Span;
            edits.Add(new(TextSpan.FromBounds(position, field.Start), i == 0 ? owner + ".Project(" : ", "));
            position = field.End;
            var result = Emit(root.Operands[i], root: false);
            string name = "column" + i;
            args.Add(result.Type + " " + name);
            foreach (int slot in result.Ordinals) captures.Add(slot, name + ".C" + slot);
            recipes.Add(column.AliasBinding.ReplayRecipeId!);
            string alias = Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(column.Alias, true);
            replay.Add($"{Orm}FieldOperations.As({result.Replay}, {alias})");
        }
        edits.Add(new(TextSpan.FromBounds(position, select.End), ")"));
        recipes.Add(dto.ProjectBinding.ReplayRecipeId!);
        recipes.Add("Korda.Orm.Sql.Select");
        var ordinals = captures.Keys.ToImmutableArray();
        AppendGroup("Args", "Project", ordinals, args, captures.Values);
        return new("Args", ordinals, $"{Orm}Sql.Select({Orm}Sql.Project<{dto.ResultTypeName}>({string.Join(", ", replay)}))");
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

    private static string ReplayNullableReferenceLiteral(object? value, ScalarValueType type)
    {
        string operand = value is null ? "null" : LiteralOperand(value);
        return Orm + "Sql.Literal<" + type.Keyword + "?>(" + operand + ", " + Orm + "SqlTypes." +
            type.DescriptorMember(type.InferredDescriptor) + ")";
    }

    private static bool SameLiteral(object? current, object? planned) => current is byte[] bytes && planned is byte[] previous
        ? bytes.AsSpan().SequenceEqual(previous) : Equals(current, planned);

    private static string LiteralOperand(object value) => value switch
    {
        byte[] bytes => "global::System.Convert.FromBase64String(\"" + Convert.ToBase64String(bytes) + "\")",
        sbyte integer => "(sbyte)" + integer.ToString(CultureInfo.InvariantCulture),
        byte integer => "(byte)" + integer.ToString(CultureInfo.InvariantCulture),
        short integer => "(short)" + integer.ToString(CultureInfo.InvariantCulture),
        ushort integer => "(ushort)" + integer.ToString(CultureInfo.InvariantCulture),
        ulong integer => integer.ToString(CultureInfo.InvariantCulture) + "UL",
        JsonText json => Orm + "JsonText.Parse(" + LiteralOperand(json.ToString()) + ")",
        JsonbText json => Orm + "JsonbText.Parse(" + LiteralOperand(json.ToString()) + ")",
        SqlXml xml => Orm + "SqlXml.ValueOf(" + LiteralOperand(xml.Data) + ")",
        Guid guid => "new global::System.Guid(\"" + guid.ToString("D") + "\")",
        DateOnly date => FormattableString.Invariant($"global::System.DateOnly.FromDayNumber({date.DayNumber})"),
        TimeOnly time => FormattableString.Invariant($"new global::System.TimeOnly({time.Ticks}L)"),
        DateTime date => FormattableString.Invariant($"new global::System.DateTime({date.Ticks}L, (global::System.DateTimeKind){(int)date.Kind})"),
        DateTimeOffset stamp => FormattableString.Invariant($"new global::System.DateTimeOffset({stamp.Ticks}L, new global::System.TimeSpan({stamp.Offset.Ticks}L))"),
        TimeSpan span => FormattableString.Invariant($"new global::System.TimeSpan({span.Ticks}L)"),
        SqlOffsetTime clock => FormattableString.Invariant($"new global::Korda.Orm.SqlOffsetTime({clock.NanosecondsOfDay}L, {clock.OffsetSeconds})"),
        uint integer => "(uint)" + integer.ToString(CultureInfo.InvariantCulture),
        int integer => integer.ToString(CultureInfo.InvariantCulture),
        long wide => wide.ToString(CultureInfo.InvariantCulture) + "L",
        bool flag => flag ? "true" : "false",
        string text => Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(text, quote: true),
        float number => FormattableString.Invariant($"global::System.BitConverter.Int32BitsToSingle(unchecked((int)0x{BitConverter.SingleToInt32Bits(number):X8}))"),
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
            !method.ContainingAssembly.Identity.Equals(node.Binding.DeclaringAssembly) || node.Binding.ReplayRecipeId is not { } recipe)
            throw RewriteVerifier.Invalid("Unbound scalar expression.");

        // Rewrite only the original callee (and extension separator). All C# arguments, names,
        // conversions and nested calls stay at their respective evaluation boundaries.
        int number = nextGroup++;
        string function = "Evaluate" + number;
        string type = root ? "Args" : "Group" + number;
        if (node.ConstantValue is RetainedOrderedQuery ordered)
            return EmitRetainedOperand(node, ordered.Reads, method.ReturnType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), type, root ? "field.Replay()" : "field.OrderedSource.Replay()");
        if (node.ConstantValue is RetainedRecordSource tableRecord) return EmitTableRecord(node, tableRecord, syntax, function, type);
        if (node.Collector is { } collector) return EmitCollector(node, collector, syntax, function, type);
        var declaration = node.Declaration;
        bool instanceRangeEnd = FixedRowComparison.IsInstanceRangeEnd(method);
        bool instanceOperand = ScalarFieldCompiler.OperandRead(method);
        bool sourceRecovery = NestedQueryProof.Recovery(method);
        bool witness = node.Binding.OperationId == "model.a00.field-operand.typed";
        bool documentCapture = node.Binding.OperationId == "atom.a02.value" &&
            node.ConstantBindings is [{ OperationId: "metadata.a01.type.closed" }];
        bool defaultStep = DocumentOption.DefaultStep(method);
        bool instanceMethod = defaultStep || witness || node.Binding.OperationId == "declared.condition" || node.ConstantValue is ScalarCaseStage && call.Instance != null;
        var receiver = instanceMethod || instanceRangeEnd || instanceOperand || sourceRecovery || declaration is not null ? call.Instance : method.IsExtensionMethod
            ? call.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 0)?.Value : null;
        if (receiver is not null && syntax.Expression is MemberAccessExpressionSyntax access &&
            access.Expression.Span.Contains(receiver.Syntax.Span))
        {
            edits.Add(new(new TextSpan(access.Expression.SpanStart, 0), owner + "." + function + "("));
            edits.Add(new(TextSpan.FromBounds(access.Expression.Span.End, syntax.ArgumentList.OpenParenToken.Span.End),
                syntax.ArgumentList.Arguments.Count == 0 ? "" : ","));
        }
        else edits.Add(new(syntax.Expression.Span, owner + "." + function));

        if (node.ConstantValue is WindowValueCall window) return EmitValueWindow(node, window, type, function);
        if (node.ConstantValue is ConstantPreference preference) return EmitPreference(node, preference, type, function);
        if (node.ConstantValue is FrozenPageToken) return EmitFrozenPage(node, type, function);
        if (node.ConstantValue is PageCountPair pair) return EmitPagePair(node, pair, type, function);
        if (ConditionalFieldRecipe.Raw(node.Binding)) return EmitConditionalValues(node, syntax, function, type);
        if (node.ConstantValue is RecordPredicate predicate) return EmitRecord(node, predicate, type, function);
        if (node.ConstantValue is ConditionMap map) return EmitMap(node, map, type, function);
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
        if (declaration is not null)
        {
            bool known = call.Instance is IPropertyReferenceOperation member &&
                member.Property.Name == declaration.Member && member.Property.ContainingType.ToDisplayString() == "Korda.Orm.AdvancedTypeCatalog" &&
                member.Property.ContainingAssembly.Name == "Korda.Orm.AdvancedTypes";
            bool constructed = call.Instance is IInvocationOperation factory && node.ConstantBindings.Any(binding =>
                binding.ResultRuleId is ("postgres.closed-declaration" or "postgres.named-domain") && binding.DocumentationId == factory.TargetMethod.OriginalDefinition.GetDocumentationCommentId());
            if ((!known && !constructed) || call.Instance is not { } supplied ||
                !site.EvaluationGroups.Any(g => g.SourceSpan == syntax.Span && g.Inputs is
                    [{ ParameterOrdinal: -1, Kind: EvaluationInputKind.Barrier } barrier, { Kind: EvaluationInputKind.RawValue }] &&
                    barrier.SourceSpan == supplied.Syntax.Span))
                throw RewriteVerifier.Invalid("The PostgreSQL value requires its original receiver at the capture boundary.");
            var format = SymbolDisplayFormat.FullyQualifiedFormat;
            string receiverType = supplied.Type!.ToDisplayString(format.WithMiscellaneousOptions(
                format.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier));
            parameters.Add(receiverType + " declaration");
        }
        var replayOperands = new List<string>();
        var fragment = node.ConstantValue as DeclaredPredicate;
        bool fold = BooleanRecipe.IsFold(node.Binding) || fragment is not null;
        int child = 0;
        (string Type, string Argument)? orderedSource = null;
        void AddChild(string name)
        {
            var nested = children[child++];
            if (node.Operands[child - 1].ConstantValue is RetainedOrderedQuery)
            {
                if (!root || !QueryOrderProof.Cursor(method) || orderedSource.HasValue || method.Parameters[0].Name != name.TrimStart('@'))
                    throw RewriteVerifier.Invalid("The retained ordered query must be the cursor source.");
                orderedSource = (nested.Type, name);
            }
            parameters.Add(nested.Type + " " + name);
            foreach (int slot in nested.Ordinals) sources.Add(slot, name + ".C" + slot);
            replayOperands.Add(nested.Replay);
        }
        if (instanceRangeEnd || instanceOperand || sourceRecovery) AddChild("@step");
        else if (instanceMethod)
        {
            var instance = children[child++];
            parameters.Add(instance.Type + " instance");
            foreach (int slot in instance.Ordinals) sources.Add(slot, "instance.C" + slot);
        }
        for (int i = 0; i < method.Parameters.Length; i++)
        {
            var parameter = method.Parameters[i];
            string name = "@" + parameter.Name;
            if (node.Binding.ParameterRoles[i].Role == ArgumentRole.StructuralConstant && node.DatePart is { } part &&
                TemporalFieldRecipes.Function(node.Binding).HasValue)
            {
                if (call.Arguments.Single(a => a.Parameter!.Ordinal == i).ArgumentKind != ArgumentKind.DefaultValue)
                    parameters.Add(Orm + "SqlDatePart " + name);
                replayOperands.Add("(" + Orm + "SqlDatePart)" + ((int)part).ToString(CultureInfo.InvariantCulture));
            }
            else if (node.Binding.ResultRuleId is "scalar.choose-fields" or "temporal.typed-extract" && node.Binding.ParameterRoles[i].Role == ArgumentRole.SqlTypeReference &&
                node.ConstantValue is SqlTypeDescriptor resultType)
            {
                string member = resultType == SqlTypes.NullableText.Descriptor ? nameof(SqlTypes.NullableText) : ScalarValueType.Of(resultType).Member;
                parameters.Add(parameter.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + " " + name);
                replayOperands.Add(Orm + "SqlTypes." + member);
            }
            else if (fold && node.Binding.ParameterRoles[i].Role == ArgumentRole.SqlChildList)
            {
                var list = call.Arguments.Single(a => a.Parameter!.Ordinal == i);
                var items = children[child..];
                if (list.ArgumentKind == ArgumentKind.ParamArray)
                {
                    foreach (var nested in items)
                    {
                        string element = name + child++;
                        parameters.Add(nested.Type + " " + element);
                        foreach (int slot in nested.Ordinals) sources.Add(slot, element + ".C" + slot);
                    }
                }
                else
                {
                    string tuple = items.Length switch
                    {
                        0 => "global::System.ValueTuple",
                        1 => items[0].Type,
                        _ => "(" + string.Join(", ", items.Select(c => c.Type)) + ")"
                    };
                    parameters.Add(tuple + " " + name);
                    for (int index = 0; index < items.Length; index++)
                    {
                        string element = items.Length == 1 ? name : name + ".Item" + (index + 1);
                        foreach (int slot in items[index].Ordinals) sources.Add(slot, element + ".C" + slot);
                    }
                    var span = RuntimeValuePlanner.SourceExpression(list).Span;
                    if (items.Length == 0) edits.Add(new(span, "default(global::System.ValueTuple)"));
                    else
                    {
                        int start = span.Start;
                        foreach (var operand in node.Operands.Skip(child))
                        {
                            var item = operand.Invocation.Syntax.Span;
                            edits.Add(new(TextSpan.FromBounds(start, item.Start), start == span.Start ? "(" : ", "));
                            start = item.End;
                        }
                        edits.Add(new(TextSpan.FromBounds(start, span.End), ")"));
                    }
                }
                string sequence = "new " + Orm + (fragment is null ? "Condition" : "SqlTemplatePart") + "[] { " + string.Join(", ", items.Select(c => c.Replay)) + " }";
                if (!parameter.IsParams) sequence = "(global::System.Collections.Generic.IEnumerable<" + Orm + "Condition>)" + sequence;
                replayOperands.Add(sequence);
            }
            else if (fragment is not null && node.Binding.ParameterRoles[i].Role == ArgumentRole.StructuralConstant)
            {
                bool profile = parameter.Name == "profile";
                parameters.Add((profile ? Orm + "SqlProfile" : "string") + " " + name);
                replayOperands.Add(profile ? fragment.Factory : LiteralOperand(fragment.Text));
            }
            else if (node.Binding.OperationId == "model.a06.patternmodel.withpatternescape" && node.Binding.ParameterRoles[i].Role == ArgumentRole.StructuralConstant)
            {
                char? escapeValue = ((ScalarPattern)node.ConstantValue!).Escape;
                parameters.Add("char? " + name);
                replayOperands.Add(escapeValue is char value ? Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(value, true) : "null");
            }
            else if (node.Binding.ParameterRoles[i].Role == ArgumentRole.StructuralConstant && node.ConstantValue is ScalarPattern { Escape: char escape })
            {
                if (call.Arguments.Single(a => a.Parameter!.Ordinal == i).Value.ConstantValue.Value is not char value || value != escape)
                    throw RewriteVerifier.Invalid("The structural pattern escape changed.");
                parameters.Add("char " + name);
                replayOperands.Add(Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(escape, true));
            }
            else if (node.Binding.ParameterRoles[i].Role == ArgumentRole.StructuralConstant && node.ConstantValue is ConditionOperator connective)
            {
                if (call.Arguments.Single(a => a.Parameter!.Ordinal == i).Value.ConstantValue.Value is not int value ||
                    value != (int)connective || !Enum.IsDefined(connective))
                    throw RewriteVerifier.Invalid("The condition fold connective changed.");
                parameters.Add(Orm + "ConditionOperator " + name);
                replayOperands.Add(Orm + "ConditionOperator." + connective);
            }
            else if (node.RangePredicate is { } range && i == 0)
            {
                var descriptor = call.Arguments.Single(a => a.Parameter!.Ordinal == i);
                if (!site.EvaluationGroups.Any(g => g.SourceSpan == syntax.Span && g.Inputs.Any(input =>
                    input.ParameterOrdinal == i && input.Kind == EvaluationInputKind.Barrier && input.SourceSpan == RuntimeValuePlanner.SourceExpression(descriptor).Span)))
                    throw RewriteVerifier.Invalid("The range predicate lost its original declaration evaluation.");
                parameters.Add(Orm + "PostgresTypeDeclaration<" + range.ValueType.Keyword + "> " + name);
                replayOperands.Add(StaticTemplateEmitter.DeclarationReference(range));
            }
            else if (QueryOrderProof.ErasedCursor(method) && parameter.Ordinal == 1)
            {
                if (node.ConstantValue is not bool before) throw RewriteVerifier.Invalid("The erased cursor direction was not proved.");
                parameters.Add("bool " + name);
                replayOperands.Add(before ? "true" : "false");
            }
            else if (QueryOrderProof.Page(node.Binding.OperationId) && QueryOrderProof.FixedPageArgument(method, parameter))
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
                string declaredTypeName = Orm + parameter.Type.Name;
                parameters.Add(declaredTypeName + " " + name + (parameter.IsOptional ? " = default" : ""));
                replayOperands.Add("(" + declaredTypeName + ")" + QueryOrderProof.EnumValue(argument).ToString(CultureInfo.InvariantCulture));
            }
            else if (instanceOperand && node.ConstantValue is int fieldIndex)
            {
                var declared = ScalarValueType.Find(method.TypeArguments.Single())!;
                parameters.Add((i == 0 ? "int" : Orm + "SqlType<" + declared.Keyword + ">") + " " + name);
                replayOperands.Add(i == 0 ? fieldIndex.ToString(CultureInfo.InvariantCulture) : Orm + "SqlTypes." + declared.Member);
            }
            else if (node.Binding.OperationId == "row.static-mapping" && i == 1 && node.ConstantValue is string mapping)
            {
                string declaredTypeName = parameter.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                parameters.Add(declaredTypeName + " " + name);
                replayOperands.Add("new " + declaredTypeName + "(" + Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(mapping, true) + ")");
            }
            else if ((DtoProjectionProof.DeclaredNested(method) || QueryOrderProof.Collection(method) && NestedQueryProof.Collection(method)) && i is 1 or 2)
            {
                parameters.Add(parameter.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + "? " + name + " = null");
                replayOperands.Add(node.ConstantValue is NestedBudget budget
                    ? FormattableString.Invariant($"new {Orm}NestedOptions({budget.MaxBytes}, {budget.MaxItems}, {budget.MaxDepth})")
                    : "null");
            }
            else if (node.ConstantValue is MultisetAlias aliasName && i == 1)
            {
                var argument = call.Arguments.Single(a => a.Parameter?.Ordinal == i);
                var matcher = new KnownMethodMatcher(aliasName.Bindings.Distinct(), MethodBindingCatalog.Core.Matches);
                var declaredName = NameInspectionLiteral.TryReadName(argument.Value, matcher, out var matched, out _);
                if (declaredName is null || !matched.SequenceEqual(aliasName.Bindings) ||
                    Sql.ColumnSegment(declaredName) != aliasName.Segment)
                    throw RewriteVerifier.Invalid("The multiset alias lost its original unqualified identifier.");
                parameters.Add(Orm + "SqlName " + name);
                replayOperands.Add(Orm + "Sql.Name(" + LiteralOperand(aliasName.Segment) + ")");
                recipes.AddRange(matched.Select(binding => binding.ReplayRecipeId!));
            }
            else if ((node.Binding.OperationId == "metadata.a01.field.as" || node.Binding.OperationId == "nested.multiset" && method.Name == nameof(Sql.AsMultiset)) && parameter.Ordinal == 1 && node.ConstantValue is string alias)
            {
                parameters.Add("string " + name);
                replayOperands.Add(Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(alias, true));
            }
            else if (node.NamedParameter is { } named && i == 0)
            {
                if (call.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value.ConstantValue.Value as string != named.Name)
                    throw RewriteVerifier.Invalid("The captured parameter name changed.");
                parameters.Add("string " + name);
            }
            else if (node.Binding.ResultRuleId == "literal.char-text" && parameter.Type.SpecialType == SpecialType.System_Char)
                parameters.Add("char " + name);
            else if ((declaration?.ValueType ?? ScalarValueType.Find(parameter.Type) ??
                (node.Binding.OperationId is "atom.a02.literal" or "atom.a02.value" ? ScalarValueType.DocumentAtom(parameter.Type) :
                    DocumentScalar.Function(node.Binding.OperationId).HasValue ? DocumentScalar.Find(parameter.Type) : null)) is { } scalar)
            {
                string keyword = scalar.SourceKeyword(parameter.Type);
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
                else parameters.Add(keyword + " " + name);
                int? capture = node.CaptureOrdinal ?? node.RawOperands.SingleOrDefault(r => r.ParameterOrdinal == i)?.CaptureOrdinal;
                if (capture is int ordinal)
                {
                    if ((uint)ordinal >= (uint)site.Captures.Length)
                        throw RewriteVerifier.Invalid("The expression references an unavailable capture.");
                    var slot = site.Captures[ordinal];
                    bool inferredText = ScalarValueType.UsesInferredText(node.Binding, method) ||
                        (node.Binding.OperationId is "row.compare" or "row.range" or "row.overlaps" or "query.seek" || ScalarComparisonRecipe.Matches(node.Binding.OperationId)) && scalar.Carrier == SpecialType.System_String &&
                        slot.Descriptor == SqlTypes.NullableText.Descriptor ||
                        node.ConstantValue is ScalarConversion { RawMember: nameof(SqlTypes.NullableText) } or ScalarPattern { RawTypeMember: nameof(SqlTypes.NullableText) } or ScalarConditional { RawMember: nameof(SqlTypes.NullableText) } ||
                        node.ConstantValue is ScalarCaseStage && slot.Descriptor == SqlTypes.NullableText.Descriptor;
                    var referenceType = ScalarFunctionRecipes.ReferenceCapture(node.Binding, method, parameter) ??
                        (inferredText ? SqlTypes.NullableText.Descriptor : null);
                    var expectedDescriptor = node.AtomWitness?.Descriptor ?? node.NamedParameter?.Type ?? referenceType ??
                        (node.ExplicitNullableReference ? scalar.InferredDescriptor : scalar.Descriptor);
                    if (slot.CaptureGuard is not null ||
                        slot.ParameterOrdinal != i || (declaration is null ? (ScalarValueType.Find(slot.ValueType) ?? ScalarValueType.DocumentAtom(slot.ValueType)) != scalar :
                            !SymbolEqualityComparer.Default.Equals(slot.ValueType, parameter.Type)) ||
                        slot.Descriptor != expectedDescriptor || slot.Operation.SourceSpan != syntax.Span || slot.Ordinal != ordinal ||
                        !site.EvaluationGroups.Any(g => g.SourceSpan == syntax.Span && g.Result.Slots.Any(s =>
                            s.CaptureOrdinal == ordinal && s.ResultOrdinal == slot.ResultOrdinal)))
                        throw RewriteVerifier.Invalid("The expression does not own this scalar capture.");
                    string descriptor = declaration is not null ? "declaration.Type" :
                        node.ConstantValue is ScalarConversion { RawMember: { } sourceMember } ? Orm + "SqlTypes." + sourceMember :
                        node.AtomWitness is not null ? "@type.Type" :
                        method.Parameters.Any(p => p.Name == "type") ? "@type" :
                        node.NamedParameter is not null ? Orm + "Sql.GetDataType<" + keyword + ">()" :
                        scalar == ScalarValueType.NullableXml ? Orm + "SqlTypes.NullableReference(" + Orm + "SqlXml.Type)" :
                        referenceType is not null || DocumentScalar.IsDocument(scalar) ? Orm + "Sql.GetDataType<" + keyword + ">()" : Orm + "SqlTypes." + scalar.Member;
                    if (node.ConstantValue is ScalarCaseStage)
                        descriptor = referenceType is not null || DocumentScalar.IsDocument(scalar) ? Orm + "Sql.GetDataType<" + keyword + ">()" : Orm + "SqlTypes." + scalar.Member;
                    bool checkedCount = QueryOrderProof.RawCount(method, parameter) && parameter.Type.SpecialType == SpecialType.System_Int32;
                    sources.Add(ordinal, checkedCount
                        ? Orm + "ParameterCapture.NonNegativeInt32(" + descriptor + ", " + value + ", \"count\")"
                        : Orm + "ParameterCapture.Capture(" + descriptor + ", " + value + ")");
                    string replayReceiver = declaration is null ? "" : StaticTemplateEmitter.DeclarationReference(declaration) + ", ";
                    string replayCapture = declaration is null ? Frozen : FrozenDeclaration;
                    string frozen = "global::" + replayCapture + "(" + replayReceiver + "in field.C" + ordinal + ")";
                    replayOperands.Add(rowDegreeReplay is null ? frozen : "(" + rowDegreeReplay + ", " + frozen + ").Item2");
                }
            }
            else if (i == 1 && (ScalarModelSlot.Replacement(node.Binding) is { Optional: true } || DocumentScalar.OptionalDefault(node.Binding.OperationId)) && node.Operands.Length == 1 &&
                call.Arguments.Single(a => a.Parameter!.Ordinal == i).Value.ConstantValue is { HasValue: true, Value: null } &&
                parameter.Type is INamedTypeSymbol { TypeArguments: [var element] } && (ScalarValueType.Find(element) ?? DocumentScalar.Find(element)) is { } optional)
            {
                string field = Orm + "Field<" + optional.SourceKeyword(element) + ">?";
                parameters.Add(field + " " + name);
                replayOperands.Add("(" + field + ")null");
            }
            else if (FixedRowComparison.SqlRowSequence(parameter.Type) is not null && child < children.Length &&
                node.Operands[child].Collector is not null) AddChild(name);
            else if (FixedRowComparison.FieldSequence(parameter.Type) is not null && child < children.Length &&
                FixedRowComparison.FieldAccessor(node.Operands[child].Invocation.TargetMethod)) AddChild(name);
            else if ((FixedRowComparison.SqlRowSequence(parameter.Type) ?? FixedRowComparison.FieldSequence(parameter.Type) ?? QueryOrderProof.Sequence(parameter.Type) ?? ConditionalFieldRecipe.ArrayElement(node.Binding, parameter.Type)) is { } rowElement)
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
                AppendGroup(listType, listFunction, [.. listSources.Keys], listParameters, listSources.Values);
                RewriteRowList(argument, elements, owner + "." + listFunction);
                parameters.Add(listType + " " + name);
                replayOperands.Add("new " + rowElement.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat
                    .WithMiscellaneousOptions(SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier)) +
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
                string sequenceType = parameter.Type is IArrayTypeSymbol ? "object?[]" : "global::System.Collections.Generic.IEnumerable<object?>";
                parameters.Add((parameter.IsParams ? "params " : "") + sequenceType + " " + name);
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
            else if (node.Binding.OperationId == "model.a07.casemodel.withcaseelse" && i == 1 &&
                call.Arguments.Single(a => a.Parameter?.Ordinal == i).Value.ConstantValue is { HasValue: true, Value: null })
            {
                parameters.Add(Orm + "IField? " + name);
                replayOperands.Add("null");
            }
            else if (node.AtomWitness is { } atom && i == 1 && parameter.Type is INamedTypeSymbol { Name: "Field", TypeArguments: [var witnessCarrier] })
            {
                var input = call.Arguments.Single(a => a.Parameter!.Ordinal == i);
                var matcher = new KnownMethodMatcher(atom.Bindings.Distinct(), MethodBindingCatalog.Core.Matches);
                var witnessType = ScalarValueType.Find(witnessCarrier) ?? ScalarValueType.DocumentAtom(witnessCarrier);
                var proof = witnessType is null ? null : NameInspectionLiteral.ReadAtomWitness(input.Value, witnessType, matcher);
                if (proof is null || proof.Descriptor != atom.Descriptor || !proof.Bindings.SequenceEqual(atom.Bindings))
                    throw RewriteVerifier.Invalid("The field type witness changed.");
                parameters.Add(parameter.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
                    SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier)) + " " + name);
                recipes.AddRange(atom.Bindings.Select(b => b.ReplayRecipeId!));
            }
            else if (child < children.Length)
            {
                // An explicit upcast selects the public IField overload. Once the child is
                // replaced, the same source expression now transports its evaluation group.
                var argument = call.Arguments.Single(a => a.Parameter!.Ordinal == i);
                if (argument.Value is IConversionOperation { IsImplicit: false, OperatorMethod: null,
                    Conversion.IsReference: true, Syntax: CastExpressionSyntax cast, Type: { } target,
                    Operand.Type: INamedTypeSymbol { OriginalDefinition.MetadataName: "Field`1" } source } &&
                    target.ToDisplayString() == "Korda.Orm.IField" &&
                    target.ContainingAssembly.Identity.GetDisplayName() == typeof(IField).Assembly.FullName &&
                    source.ContainingAssembly.Identity.GetDisplayName() == typeof(Field<int>).Assembly.FullName)
                    edits.Add(new(cast.Type.Span, owner + "." + children[child].Type));
                AddChild(name);
            }
            else if (parameter.Type is INamedTypeSymbol { OriginalDefinition.MetadataName: "SqlType`1",
                TypeArguments: [var carrier] } && (ScalarValueType.Find(carrier) ?? (witness || documentCapture ? DocumentScalar.Find(carrier) : null)) is { } declared)
            {
                parameters.Add(Orm + "SqlType<" + declared.SourceKeyword(carrier) + "> " + name);
                if (node.ExplicitNullableReference)
                {
                    var input = call.Arguments.Single(a => a.Parameter?.Ordinal == i);
                    if (call.SemanticModel is not { } model ||
                        !ScalarExpressionPlanner.KnownDescriptor(model, input.Value, declared.DescriptorMember(declared.InferredDescriptor)))
                        throw RewriteVerifier.Invalid("The nullable reference descriptor changed.");
                }
                else if (node.ConstantValue is ScalarConversion conversion)
                {
                    if (parameter.Name != "source") replayOperands.Add(Orm + "SqlTypes." + conversion.TargetMember);
                }
                else if (node.ConstantValue is ScalarCaseStage stage)
                {
                    if (parameter.Name == "resultType")
                        replayOperands.Add(Orm + "SqlTypes." + stage.DeclaredMember);
                }
                else if (node.ConstantValue is DocumentOption option) replayOperands.Add(Orm + "SqlTypes." + option.TargetMember);
                else if (node.ConstantValue is ScalarCastModel cast) replayOperands.Add(Orm + "SqlTypes." + cast.TargetMember);
                else if (witness) replayOperands.Add(DocumentScalar.IsDocument(declared)
                    ? Orm + "Sql.GetDataType<" + declared.Keyword + ">()" : Orm + "SqlTypes." + declared.Member);
            }
            else throw RewriteVerifier.Invalid("Unsupported scalar helper parameter.");
        }

        string? keywordLiteral = null;
        if (node.Binding.OperationId == "atom.a02.literal" && method.Parameters is [var valueParameter, ..] &&
            (method.Parameters.Length == 1 || node.AtomWitness is not null) &&
            ScalarValueType.DocumentAtom(valueParameter.Type) is { } documentCarrier)
        {
            var matcher = new KnownMethodMatcher(node.ConstantBindings, MethodBindingCatalog.Core.Matches);
            var verified = DocumentLiteralConstant.Read(call.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value, matcher, site.Site.MaxSqlBytes, out var used, out var diagnostic);
            if (!verified.HasValue || diagnostic is not null || !DocumentLiteralConstant.Same(verified.Value, node.ConstantValue) ||
                (used is null ? !node.ConstantBindings.IsEmpty : node.ConstantBindings is not [var input] || input != used))
                throw RewriteVerifier.Invalid("The structural document literal changed.");
            if (used is not null) recipes.Add(used.ReplayRecipeId!);
            keywordLiteral = ReplayLiteral(verified.Value, documentCarrier);
        }
        else if (node.ParameterInspection is { } inspection)
        {
            var argument = call.Arguments.Single(a => a.Parameter!.Ordinal == 0);
            var matcher = new KnownMethodMatcher(inspection.Bindings.Distinct(), MethodBindingCatalog.Core.Matches);
            var proved = ParameterInspectionLiteral.Read(argument.Value, matcher, out var failure);
            if (failure is not null || proved is null || !Equals(proved.Value, node.ConstantValue) || !proved.Bindings.SequenceEqual(inspection.Bindings) ||
                !proved.Snapshots.SequenceEqual(inspection.Snapshots))
                throw RewriteVerifier.Invalid("The original parameter inspection changed.");
            var carrier = ScalarValueType.Find(method.Parameters[0].Type)!;
            string keyword = carrier.SourceKeyword(method.Parameters[0].Type);
            string sqlType = ScalarValueType.UsesInferredReference(node.Binding, method) ? Orm + "Sql.GetDataType<" + keyword + ">()" :
                Orm + "SqlTypes." + (node.ExplicitNullableReference ? carrier.DescriptorMember(carrier.InferredDescriptor) : carrier.Member);
            string literal = proved.Value is null ? "(" + keyword + ")null!" : LiteralOperand(proved.Value);
            string input = literal;
            for (int i = proved.Snapshots.Length - 1; i >= 0; i--) input = "(" + proved.Snapshots[i] + ", " + input + ").Item2";
            edits.Add(new(RuntimeValuePlanner.SourceExpression(argument).Span, input));
            keywordLiteral = Orm + "Sql.Literal(" + literal + ", " + sqlType + ")";
            recipes.AddRange(inspection.Bindings.Select(b => b.ReplayRecipeId!));
        }
        else if ((witness || documentCapture) && node.ConstantBindings is [var documentType])
        {
            var descriptor = call.Arguments.Single(a => a.Parameter?.Ordinal == (witness ? 0 : 1)).Value as IInvocationOperation;
            if (descriptor?.TargetMethod.OriginalDefinition.GetDocumentationCommentId() != documentType.DocumentationId ||
                documentType.OperationId != "metadata.a01.type.closed" || documentType.ReplayRecipeId is null)
                throw RewriteVerifier.Invalid("The document operand lost its closed descriptor.");
            recipes.Add(documentType.ReplayRecipeId);
        }
        else if ((node.Declaration ?? node.RangePredicate) is { } closed && !node.ConstantBindings.IsEmpty)
        {
            var supplied = node.Declaration is null ? call.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value : call.Instance;
            var declarations = node.ConstantBindings.Select(MethodBindingCatalog.Core.DeclarationForReplay).Distinct();
            var matcher = new KnownMethodMatcher(declarations, MethodBindingCatalog.Core.Matches);
            if (call.SemanticModel is not { } model ||
                PostgresDeclarationFactory.Resolve(supplied, matcher, model.Compilation, out var proof) != closed ||
                !proof.SequenceEqual(node.ConstantBindings)) throw RewriteVerifier.Invalid("The PostgreSQL declaration factory changed.");
            recipes.AddRange(proof.Select(binding => binding.ReplayRecipeId!));
        }
        else if (!node.ConstantBindings.IsEmpty)
        {
            var argument = call.Arguments.Single(a => a.Parameter!.Ordinal == 0);
            // Repeated calls share one declaration while every occurrence remains in the replay proof below.
            var declarations = node.ConstantBindings.Select(MethodBindingCatalog.Core.DeclarationForReplay).Distinct();
            var matcher = new KnownMethodMatcher(declarations, MethodBindingCatalog.Core.Matches);
            var metadata = StructuralMetadataLiteral.Read(argument.Value, matcher, out _);
            if (metadata is null || !metadata.Bindings.SequenceEqual(node.ConstantBindings) || !Equals(metadata.Value, node.ConstantValue) ||
                recipe != "Korda.Orm.Sql.Literal")
                throw RewriteVerifier.Invalid("The structural SQL metadata literal changed.");
            object value = metadata.Value;
            string literal = LiteralOperand(value);
            edits.Add(new(RuntimeValuePlanner.SourceExpression(argument).Span, literal));
            recipes.AddRange(metadata.Bindings.Select(b => b.ReplayRecipeId!));
            if (value is not string)
                keywordLiteral = ReplayLiteral(value, ScalarValueType.Find(method.Parameters[0].Type)!);
            else keywordLiteral = Orm + (ScalarValueType.UsesInferredText(node.Binding, method) ? "Sql.Literal<string>(" : "Sql.Literal(") +
                literal + (method.Parameters.Length == 2 ? ", " + Orm + "SqlTypes.Text)" : ")");
        }
        if (node.AtomWitness is { } typed && node.Binding.OperationId == "atom.a02.literal")
        {
            var argument = call.Arguments.Single(a => a.Parameter!.Ordinal == 0);
            if (keywordLiteral is null && (ScalarLiteralConstant.Read(argument.Value, site.Site.MaxSqlBytes, out _) is not { HasValue: true } literal ||
                !SameLiteral(literal.Value, node.ConstantValue))) throw RewriteVerifier.Invalid("The witnessed literal changed.");
            string carrier = method.TypeArguments[0].ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            string value = node.ConstantValue is null ? "null!" : LiteralOperand(node.ConstantValue);
            keywordLiteral = Orm + "Sql.Literal(" + value + ", " + Orm + "SqlTypes.Define(" +
                StaticTemplateEmitter.Descriptor(typed.Descriptor, null) + ", " + Orm + "Sql.GetDataType<" + carrier + ">()))";
        }
        string replay = node.Binding.OperationId switch
        {
            "atom.a02.literal" when keywordLiteral is not null => keywordLiteral,
            "query.limit" or "query.offset" when method.Parameters is [_, var count] && QueryOrderProof.RawCount(method, count) &&
                count.Type.SpecialType == SpecialType.System_Int32 && node.RawOperands is [var page] =>
                "global::" + recipe + "(" + replayOperands[0] + ", in field.C" + page.CaptureOrdinal + ")",
            _ when declaration is not null && recipe == FrozenDeclaration && node.CaptureOrdinal.HasValue => replayOperands.Single(),
            "atom.a02.param" when recipe == Frozen && node.NamedParameter.HasValue && node.CaptureOrdinal.HasValue => replayOperands.Single(),
            "atom.a02.value" when recipe == Frozen && node.CaptureOrdinal.HasValue => replayOperands.Single(),
            "atom.a02.literal" when recipe == "Korda.Orm.Sql.Literal" && ScalarValueType.UsesInferredReference(node.Binding, method) &&
                call.Arguments.Single().Value.ConstantValue is { HasValue: true } constant && Equals(constant.Value, node.ConstantValue) =>
                Orm + "Sql.Literal<" + ScalarValueType.Find(method.TypeArguments[0])!.SourceKeyword(method.TypeArguments[0]) + ">(" +
                (node.ConstantValue is null ? "null!" : LiteralOperand(node.ConstantValue)) + ")",
            "atom.a02.literal" when node.Binding.ResultRuleId == "literal.char-text" &&
                call.Arguments is [var argument] && argument.Value.ConstantValue is { HasValue: true, Value: char character } &&
                Equals(character.ToString(), node.ConstantValue) =>
                Orm + "Sql.Literal(" + Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(character, quote: true) + ")",
            "atom.a02.literal" when recipe == "Korda.Orm.Sql.Literal" &&
                ScalarLiteralConstant.Read(call.Arguments.Single(a => a.Parameter?.Ordinal == 0).Value, site.Site.MaxSqlBytes, out _) is { HasValue: true } constant &&
                SameLiteral(constant.Value, node.ConstantValue) =>
                node.ExplicitNullableReference || ScalarValueType.UsesInferredReference(node.Binding, method)
                    ? ReplayNullableReferenceLiteral(constant.Value, ScalarValueType.Find(method.Parameters[0].Type)!)
                    : ReplayLiteral(constant.Value, ScalarValueType.Find(method.Parameters[0].Type)!),
            "atom.a04.noCondition" or "atom.a02.one" or "atom.a02.zero" or "atom.a02.two" or "atom.a04.true" or "atom.a04.false" or "atom.a04.unknown"
                when recipe == "Korda.Orm.Sql." + method.Name => Orm + "Sql." + method.Name + "()",
            "declared.condition" when recipe == "Korda.Orm.SqlFragment.AsCondition" => children[0].Replay + ".AsCondition()",
            "model.a00.field-operand.typed" when recipe == "Korda.Orm.SqlFieldOperand.AsField" =>
                children[0].Replay + "!.AsField(" + replayOperands.Single() + ")",
            _ when defaultStep && recipe == "Korda.Orm.JsonValueDefaultStep." + method.Name =>
                children[0].Replay + "." + method.Name + "()",
            _ when node.ConstantValue is ScalarCaseStage && instanceMethod =>
                children[0].Replay + "." + method.Name + "(" + string.Join(", ", replayOperands) + ")",
            _ when node.ConstantValue is ScalarCaseStage && recipe == method.ContainingType.ToDisplayString() + "." + method.Name =>
                "global::" + recipe + "(" + string.Join(", ", replayOperands) + ")",
            _ when node.ConstantValue is ScalarConditional && node.Binding.OperationId == "atom.a07.nullIf" =>
                Orm + "FieldOperations." + method.Name + "(" + string.Join(", ", replayOperands) + ")",
            _ when node.ConstantValue is ScalarConversion { RawMember: not null } && method.Parameters.Length == 1 =>
                "global::" + recipe + "<" + ScalarValueType.Find(method.TypeArguments[^1])!.SourceKeyword(method.TypeArguments[^1]) + ">(" + replayOperands.Single() + ")",
            _ when node.ConstantValue is ScalarConversion or ScalarCastModel && recipe == method.ContainingType.ToDisplayString() + "." + method.Name =>
                "global::" + recipe + "<" + string.Join(", ", method.TypeArguments.Select(t => ScalarValueType.Find(t)!.SourceKeyword(t))) +
                ">(" + string.Join(", ", replayOperands) + ")",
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
            _ when (replayOperands.Count > 0 || method.Parameters.IsEmpty &&
                (ScalarFunctionRecipes.TryGet(node.Binding, out _) || AggregateFieldRecipes.Function(node.Binding).HasValue)) &&
                recipe == method.ContainingType.ToDisplayString() + "." + method.Name =>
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
        var ordinals = sources.Keys.ToImmutableArray();
        AppendGroup(type, function, ordinals, parameters, sources.Values, orderedSource);
        return new(type, ordinals, replay);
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
            if (expanded && argument.Parent?.Syntax is InvocationExpressionSyntax call)
            {
                // Roslyn gives an omitted params array the span of the enclosing invocation.
                string prefix = call.ArgumentList.Arguments.Count == 0 ? "" : ", ";
                edits.Add(new(new TextSpan(call.ArgumentList.CloseParenToken.SpanStart, 0),
                    prefix + "@" + argument.Parameter!.Name + ": " + function + "()"));
            }
            else edits.Add(new(source.Span, function + "()"));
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

    private Group EmitRecord(ScalarExpressionPlan node, RecordPredicate record, string type, string function)
    {
        var list = node.Invocation.Arguments.Single(a => a.Parameter!.Ordinal == 1);
        var entries = node.Operands.Select(child => Emit(child, root: false)).ToArray();
        var sources = new SortedDictionary<int, string>();
        var parameters = new List<string> { Orm + "DynamicRecord record" };
        bool expanded = list.ArgumentKind == ArgumentKind.ParamArray;
        string replay = Orm + "Sql.NoCondition()";
        if (!expanded)
        {
            string tuple = entries.Length == 1 ? entries[0].Type : "(" + string.Join(", ", entries.Select(e => e.Type)) + ")";
            parameters.Add(tuple + " fields");
            var span = RuntimeValuePlanner.SourceExpression(list).Span;
            int start = span.Start;
            foreach (var child in node.Operands)
            {
                var field = child.Invocation.Syntax.Span;
                edits.Add(new(TextSpan.FromBounds(start, field.Start), start == span.Start ? "(" : ", "));
                start = field.End;
            }
            edits.Add(new(TextSpan.FromBounds(start, span.End), ")"));
        }
        for (int i = 0; i < entries.Length; i++)
        {
            var key = entries[i];
            string name = expanded ? "field" + i : entries.Length == 1 ? "fields" : "fields.Item" + (i + 1);
            if (expanded) parameters.Add(key.Type + " " + name);
            foreach (int slot in key.Ordinals) sources.Add(slot, name + ".C" + slot);
            int ordinal = node.RawOperands[i].CaptureOrdinal;
            sources.Add(ordinal, Orm + "Compilation.CompiledSqlReplay.CaptureRequiredRecordCell(record, " + entries.Length +
                ", " + i + ", " + Orm + "SqlTypes." + record.Fields[i].Type.Member + ", " +
                (record.Fields[i].ConversionId is { } conversion ? LiteralOperand(conversion) : "null") + ")");
            replay = Orm + "ConditionOperations.And(" + replay + ", " + Orm + "FieldOperations.Eq(" + key.Replay +
                ", global::" + Frozen + "(in field.C" + ordinal + ")))";
        }
        var ordinals = sources.Keys.ToImmutableArray();
        recipes.Add(node.Binding.ReplayRecipeId!);
        AppendGroup(type, function, ordinals, parameters, sources.Values);
        return new(type, ordinals, replay);
    }

    private Group EmitMap(ScalarExpressionPlan node, ConditionMap map, string type, string function)
    {
        var sources = new SortedDictionary<int, string>();
        var groupTypes = new List<string>();
        string replay = Orm + "Sql.NoCondition()";
        var array = RuntimeValuePlanner.SourceExpression(node.Invocation.Arguments.Single()).Span;
        int position = array.Start;
        for (int i = 0; i < map.Entries.Length; i++)
        {
            var entry = map.Entries[i].Syntax;
            var arguments = entry switch
            {
                BaseObjectCreationExpressionSyntax { ArgumentList: { } args } => args,
                InvocationExpressionSyntax invoke => invoke.ArgumentList,
                _ => throw RewriteVerifier.Invalid("Unknown condition map entry syntax.")
            };
            string helper = function + "Pair" + i;
            edits.Add(new(TextSpan.FromBounds(position, entry.SpanStart), i == 0 ? "(" : ", "));
            edits.Add(new(TextSpan.FromBounds(entry.SpanStart, arguments.OpenParenToken.SpanStart), owner + "." + helper));
            position = entry.Span.End;
            var key = Emit(node.Operands[i], root: false);
            string pair = "(" + key.Type + " Key, " + map.ValueType.Keyword + " Value)";
            groupTypes.Add(pair);
            helpers.AppendLine($"    internal static {pair} {helper}({key.Type} key, {map.ValueType.Keyword} value) => (key, value);");
            string item = map.Entries.Length == 1 ? "entries" : "entries.Item" + (i + 1);
            foreach (int slot in key.Ordinals) sources.Add(slot, item + ".Key.C" + slot);
            int ordinal = node.RawOperands[i].CaptureOrdinal;
            var descriptor = site.Captures[ordinal].Descriptor;
            string member = map.ValueType.Carrier == SpecialType.System_String && descriptor.Nullability == SqlNullability.Nullable
                ? Orm + "Sql.GetDataType<string>()" : Orm + "SqlTypes." + map.ValueType.Member;
            sources.Add(ordinal, Orm + "ParameterCapture.Capture(" + member + ", " + item + ".Value)");
            replay = Orm + "ConditionOperations.And(" + replay + ", " + Orm + "FieldOperations.Eq(" + key.Replay +
                ", global::" + Frozen + "(in field.C" + ordinal + ")))";
        }
        if (groupTypes.Count == 0) edits.Add(new(array, "default(global::System.ValueTuple)"));
        else edits.Add(new(TextSpan.FromBounds(position, array.End), ")"));
        string input = groupTypes.Count switch
        {
            0 => "global::System.ValueTuple", 1 => groupTypes[0], _ => "(" + string.Join(", ", groupTypes) + ")"
        };
        var ordinals = sources.Keys.ToImmutableArray();
        recipes.Add(node.Binding.ReplayRecipeId!);
        AppendGroup(type, function, ordinals, [input + " entries"], sources.Values);
        return new(type, ordinals, replay);
    }

    private void AppendGroup(string type, string function, ImmutableArray<int> ordinals,
        IEnumerable<string> parameters, IEnumerable<string> values, (string Type, string Argument)? orderedSource = null)
    {
        string Token(int i) => Orm + "CapturedParameter<" + ScalarValueType.CaptureKeyword(site.Captures[i]) + ">";
        string fields = string.Join(" ", ordinals.Select(i => $"internal readonly {Token(i)} C{i} = c{i};"));
        var constructorParameters = ordinals.Select(i => $"{Token(i)} c{i}").ToList();
        if (orderedSource is { } source)
        {
            constructorParameters.Add(source.Type + " orderedSource");
            fields += $" internal readonly {source.Type} OrderedSource = orderedSource;";
            values = values.Append(source.Argument);
        }
        string constructor = constructorParameters.Count == 0 ? "" : "(" + string.Join(", ", constructorParameters) + ")";
        helpers.AppendLine($"    internal readonly struct {type}{constructor} {{ {fields} }}");
        // The node's capture runs in the helper body, after C# evaluated every source operand.
        // This also applies when a static extension call puts a named raw right operand first.
        helpers.AppendLine($"    internal static {type} {function}({string.Join(", ", parameters)}) => new({string.Join(", ", values)});");
    }
}
