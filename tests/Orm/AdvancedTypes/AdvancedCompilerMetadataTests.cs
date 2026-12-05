using static Korda.Orm.AdvancedTypes.Tests.Program;

namespace Korda.Orm.AdvancedTypes.Tests;

internal static class AdvancedCompilerMetadataTests
{
    internal static void JsonPaths()
    {
        var path = JsonPath.Property("items").Then(JsonPath.Index(0)).Then(JsonPath.Property("_a9"));
        foreach (string name in new[] { "", "a.b", "*", "$", "é", "0bad", "a\0b" })
            Reject("KORM-TYPE-006", () => JsonPath.Property(name));
        Reject("KORM-TYPE-006", () => JsonPath.Index(-1));
        var slot = Sql.Param("document", Sql.GetDataType<JsonText?>());
        var document = Sql.Value(slot);
        var runtime = Korda.Orm.Json.Value(document, path);
        var portable = new AdvancedPortableMetadata(document.TypeDescriptor, "json.validated");
        var portableParam = SqlSemanticBuilder.Parameter(slot.Id, portable.Type);
        var portablePath = SqlSemanticBuilder.JsonPath([new JsonPathSegment.Property("items"), new JsonPathSegment.Index(0),
            new JsonPathSegment.Property("_a9")]);
        var result = SqlSemanticBuilder.JsonValue(portableParam, portable.Type, portablePath, portable.Type);
        var actual = (JsonValueNode)runtime.Node;
        Check(actual.ResultType == result.ResultType && actual.Path.Segments.SequenceEqual(result.Path.Segments));
        Check(((ParameterNode)result.Document).Slot == slot.Id);
        Check(result.ResultType.RuntimeClrType is null && actual.ResultType.RuntimeClrType == typeof(JsonText?));
        Check(Korda.Orm.Json.Text(document, path).Node is JsonTextNode { ResultType: var t } && t == SqlTypes.NullableText.Descriptor);
        Check(Korda.Orm.Json.Exists(document, path).Node is JsonExistsNode { Document: var node } && ReferenceEquals(node, document.Node));
        Reject("KORM-TYPE-006", () => SqlSemanticBuilder.JsonText(portableParam, portable.Type, portablePath, portable.Type));
        var binary = Sql.Value(JsonbText.Parse("null"), AdvancedTypeCatalog.Jsonb);
        Check(Korda.Orm.Json.Value(binary, path).TypeDescriptor.Id == AdvancedTypeCatalog.Jsonb.Descriptor.Id);
        Check(Korda.Orm.Json.Exists(binary, JsonPath.Root).Node is JsonExistsNode { Path.Segments.Length: 0 });

        foreach (JsonText? value in new JsonText?[] { null, JsonText.Parse("{}"), JsonText.Parse("{\"n\":null}"), JsonText.Parse("{\"n\":\"null\"}") })
        {
            var captured = ParameterValues.Empty.With(slot, value).GetCaptured(slot);
            Check(captured.Value?.ToString() == value?.ToString());
        }
    }

    internal static void Descriptors()
    {
        int callbacks = 0;
        var invoice = DomainType<long>.Create(Sql.Name("public", "invoice_id"), SqlTypes.Int64, _ => { callbacks++; return true; });
        var customer = DomainType<long>.Create(Sql.Name("public", "customer_id"), SqlTypes.Int64, _ => { callbacks++; return true; });
        var invoiceConversion = invoice.AsConversion("invoice.int64");
        var customerConversion = customer.AsConversion("customer.int64");
        var first = new AdvancedPortableMetadata(invoice.Type.Descriptor, "invoice.copy", invoiceConversion.Id);
        var second = new AdvancedPortableMetadata(customer.Type.Descriptor, "customer.copy", customerConversion.Id);
        Check(first.Type.ClrIdentity == second.Type.ClrIdentity && first.Type.Id != second.Type.Id);
        Check(first.Type.RuntimeClrType is null && second.Type.RuntimeClrType is null && callbacks == 0);
        Check(first.ConversionId == "invoice.int64" && second.ConversionId == "customer.int64" &&
            first.SnapshotPolicyId == "invoice.copy" && second.SnapshotPolicyId == "customer.copy");
        Check(first == new AdvancedPortableMetadata(first.Type, "invoice.copy", "invoice.int64"));
        Check(first != new AdvancedPortableMetadata(first.Type, "other.copy", "invoice.int64") &&
            first != new AdvancedPortableMetadata(first.Type, "invoice.copy", "other.int64"));
        Check(first.Restore<long>() == invoice.Type.Descriptor && first.Restore<long>().RuntimeClrType == typeof(long));
        Reject("KORM-TYPE-001", () => first.Restore<int>());
        var declaration = AdvancedTypeCatalog.Array(SqlTypes.NullableInt32);
        var meta = new AdvancedPortableMetadata(declaration.Type.Descriptor, "array.owned", element: declaration.Element.Descriptor, rank: 1);
        Check(meta.Element!.Nullability == SqlNullability.Nullable && meta.Element.RuntimeClrType is null && meta.Rank == 1);
        Reject("KORM-TYPE-006", () => new AdvancedPortableMetadata(declaration.Type.Descriptor, "array", element: declaration.Element.Descriptor, rank: 2));
        Reject("KORM-TYPE-001", () => new AdvancedPortableMetadata(declaration.Type.Descriptor, "array", element: SqlTypes.Int64.Descriptor, rank: 1));
        var money = SqlTypes.Define<decimal>(SqlTypes.Decimal.Descriptor with { Facets = new(Precision: 5, Scale: 2) });
        var moneyArray = AdvancedTypeCatalog.Array(money);
        var prices = new AdvancedPortableMetadata(moneyArray.Type.Descriptor, "array.price", element: money.Descriptor, rank: 1);
        var nullableMoney = SqlTypes.Nullable(money);
        prices.ValidateElement(nullableMoney.Descriptor);
        var actual = Sql.Array(moneyArray, Sql.Value(1.25m, money));
        Check(Arrays.Element(actual, 1, nullableMoney).TypeDescriptor == nullableMoney.Descriptor);
        Reject("KORM-TYPE-003", () => prices.ValidateElement(SqlTypes.NullableDecimal.Descriptor));
        Reject("KORM-TYPE-003", () => Arrays.Element(actual, 1, SqlTypes.NullableDecimal));
        Check(first.Type.Facets == invoice.Type.Descriptor.Facets && callbacks == 0);
    }

    internal static void FrozenDeclaredParameter()
    {
        int snapshots = 0;
        var name = Sql.Name("public", "citext");
        var declared = Sql.PostgresType<string>(PostgresTypeFamily.Citext, name, "fixture.citext", value =>
        {
            snapshots++;
            return value.ToUpperInvariant();
        });
        var token = ParameterCapture.Capture(declared.Type, "mixed");
        var replay = Compilation.CompiledSqlValues.FromCaptured(declared, in token);
        var parameter = (ParameterNode)replay.Node;
        var handle = new Param<string>(parameter.Slot, "value", declared.Type);
        Check(snapshots == 1 && parameter.ConversionId == declared.CodecId &&
            replay.Captured.GetCaptured(handle).Value == "MIXED" && replay.TypeDescriptor == declared.Type.Descriptor);
        var different = Sql.PostgresType<string>(PostgresTypeFamily.Ltree, Sql.Name("public", "ltree"), "fixture.ltree", value => value);
        Reject("KORM-TYPE-003", () => Compilation.CompiledSqlValues.FromCaptured(different, in token));
        Check(snapshots == 1);
    }

    internal static void ArrayCaptureOwnership()
    {
        int snapshots = 0;
        var declaration = AdvancedTypeCatalog.Array(SqlTypes.Int32);
        var witness = SqlTypes.Define<SqlArray<int>>(declaration.Type.Descriptor, value =>
        {
            snapshots++;
            return value;
        });
        int[] buffer = [1, 2];
        var original = SqlArray<int>.Create(SqlTypes.Int32, buffer);
        var first = Sql.Value(original, witness);
        var second = Sql.Value(original, witness);
        var a = (ParameterNode)first.Node;
        var b = (ParameterNode)second.Node;
        Check(a.Slot != b.Slot && snapshots == 2);

        var slot = Sql.Param("source_array", witness);
        var bound = ParameterValues.Empty.With(slot, original);
        var firstUse = Sql.Value(slot);
        var secondUse = Sql.Value(slot);
        Check(((ParameterNode)firstUse.Node).Slot == slot.Id && ((ParameterNode)secondUse.Node).Slot == slot.Id && snapshots == 3);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var read = ReadFrozen();
        buffer[0] = 7;
        buffer[1] = 9;
        resume.SetResult();
        read.GetAwaiter().GetResult();
        Check(snapshots == 3);

        async Task ReadFrozen()
        {
            await resume.Task;
            var firstValue = first.Captured.GetCaptured<SqlArray<int>>(a.Slot, witness.Descriptor).Value;
            var secondValue = second.Captured.GetCaptured<SqlArray<int>>(b.Slot, witness.Descriptor).Value;
            var sharedValue = bound.GetCaptured(slot).Value;
            Check(firstValue[0] == 1 && firstValue[1] == 2 && secondValue[0] == 1 && secondValue[1] == 2);
            Check(sharedValue[0] == 1 && sharedValue[1] == 2 && bound.GetCaptured(slot).Value[0] == 1);
        }
    }

    internal static void ArrayAndRange()
    {
        var decl = AdvancedTypeCatalog.Array(SqlTypes.NullableInt32);
        var slot = Sql.Param("array", decl.Type);
        var array = Sql.Value(slot);
        var item = Sql.Value((int?)3);
        foreach (var missing in new Func<Condition>[] {
            () => Arrays.Contains((Field<SqlArray<int?>>)null!, item),
            () => Arrays.Contains(array, (Field<int?>)null!)
        })
        {
            try { missing(); }
            catch (NullReferenceException) { continue; }
            throw new InvalidDataException("Scalar membership accepted a missing field.");
        }
        var member = Arrays.Contains(array, item);
        Check(member.Node is ArrayContainsNode { Array: var a, Value: var v } && a == array.Node && v == item.Node);
        var metadata = new AdvancedPortableMetadata(decl.Type.Descriptor, "array.owned", element: decl.Element.Descriptor, rank: 1);
        var portableArray = SqlSemanticBuilder.Parameter(slot.Id, metadata.Type);
        var membership = SqlSemanticBuilder.ArrayContains(portableArray, metadata.Type, item.Node, item.TypeDescriptor);
        Check(((ParameterNode)membership.Array).Slot == slot.Id && membership.Value == item.Node);
        var element = Arrays.Element(array, 1);
        Check(element.Node is ArrayElementNode { Index: ParameterNode p } && element.TypeDescriptor == SqlTypes.NullableInt32.Descriptor &&
            element.Captured.GetCaptured(new Param<int>(p.Slot, "index", SqlTypes.Int32)).Value == 1);
        Check(Arrays.Contains(array, Sql.Value(3)).Node is ArrayContainsNode);
        var names = AdvancedTypeCatalog.Array(SqlTypes.NullableText);
        var words = Sql.Array(names, Sql.Value((string?)null, SqlTypes.NullableText));
        Check(Arrays.Element(words, 1).TypeDescriptor == SqlTypes.NullableText.Descriptor);
        Reject("KORM-TYPE-006", () => Arrays.Element(array, 0));
        Reject("KORM-TYPE-006", () => Arrays.Element(array, 1, SqlTypes.NullableInt64));
        Reject("KORM-TYPE-006", () => SqlSemanticBuilder.ArrayContains(portableArray, metadata.Type, Sql.Value(3L).Node, SqlTypes.Int64.Descriptor));
        var range = AdvancedTypeCatalog.Int4Range.Value(SqlRange<int>.Empty);
        var contains = Ranges.Contains(range, Sql.Value((int?)null));
        Check(contains.Node is RangeContainsNode { Range: var r } && r == range.Node);
        var rangeMeta = new AdvancedPortableMetadata(range.TypeDescriptor, "pg.range.copy", element: SqlTypes.Int32.Descriptor);
        var portableRange = SqlSemanticBuilder.Parameter(new SlotId(100), rangeMeta.Type);
        var same = SqlSemanticBuilder.RangeContains(portableRange, rangeMeta.Type, item.Node, item.TypeDescriptor);
        Check(same.Value == item.Node);
        Reject("KORM-TYPE-006", () => SqlSemanticBuilder.RangeContains(portableRange, rangeMeta.Type, Sql.Value(3L).Node, SqlTypes.Int64.Descriptor));
    }

    internal static void LambdaAndDocuments()
    {
        var delta = Sql.Param("delta", SqlTypes.NullableInt32);
        int callbacks = 0;
        var mapper = Sql.Lambda("item", SqlTypes.NullableInt32, item =>
        {
            callbacks++;
            return item.Add(Sql.Value(delta));
        });
        var metadata = new AdvancedPortableMetadata(SqlTypes.NullableInt32.Descriptor, "int32.copy");
        var result = new AdvancedPortableMetadata(mapper.Result.TypeDescriptor, "sum.copy");
        var variable = (SqlVariableNode)mapper.Argument.Node;
        var portableVariable = variable with { Type = metadata.Type };
        var portableDelta = SqlSemanticBuilder.Parameter(delta.Id, metadata.Type);
        var portableBody = SqlSemanticBuilder.PromotedArithmetic(ArithmeticKind.Add, portableVariable, metadata.Type,
            portableDelta, metadata.Type, result.Type);
        var portable = SqlSemanticBuilder.LambdaBody(portableVariable, portableBody, result.Type);
        Check(callbacks == 1 && portable.Parameters is [{ Id: var id, Type.RuntimeClrType: null }] && id == variable.Id);
        Check(portable.CapturedSlots.SequenceEqual([delta.Id]) && portable.ResultType.RuntimeClrType is null);
        Check(portable.Body is ArithmeticNode { Operation: ArithmeticKind.Add,
            Left: CastNode { ResultType.RuntimeClrType: null }, Right: CastNode { ResultType.RuntimeClrType: null } });
        var ints = Sql.ArrayType(SqlTypes.NullableInt32);
        var longs = Sql.ArrayType(mapper.Result.Type);
        var input = Sql.Array(ints, Sql.Literal((int?)1), Sql.Literal((int?)2), Sql.Literal((int?)null, SqlTypes.NullableInt32));
        var call = Sql.ArrayMap(ints, input, longs, mapper);
        var map = (FunctionNode)call.Node;
        QueryValidator.Validate(Sql.Select(call).Node);
        Check(map.Function == FunctionId.ArrayMap && map.Arguments.Length == 2 && map.Arguments[1] == mapper.Node &&
            ParameterValues.Empty.With(delta, 2).GetCaptured(delta).Value == 2 &&
            ParameterValues.Empty.With(delta, 3).GetCaptured(delta).Value == 3 && callbacks == 1);
        Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(mapper.Argument).Node));

        var text = Sql.Param("xml", SqlXml.Type);
        var payload = Sql.Value(text);
        var xml = new AdvancedPortableMetadata(SqlXml.Type.Descriptor, "xml.copy");
        var output = new AdvancedPortableMetadata(SqlTypes.Text.Descriptor, "string.copy");
        var inputNode = SqlSemanticBuilder.Parameter(text.Id, xml.Type);
        foreach (var kind in new[] { XmlConstruction.SerializeDocument, XmlConstruction.SerializeContent })
        {
            var runtime = kind == XmlConstruction.SerializeDocument ? Sql.XmlSerializeDocument(payload, SqlTypes.Text)
                : Sql.XmlSerializeContent(payload, SqlTypes.Text);
            var expected = SqlSemanticBuilder.SerializeXml(kind, inputNode, xml.Type, output.Type);
            var actual = (XmlConstructionNode)runtime.Node;
            Check(actual.Operation == expected.Operation && expected.Passing == actual.Passing &&
                expected.ResultType.RuntimeClrType is null && expected.ResultType == actual.ResultType &&
                expected.Arguments is [ParameterNode { Type.RuntimeClrType: null, Slot: var slot }] && slot == text.Id);
        }
        Reject("KORM-QUERY-004", () => SqlSemanticBuilder.SerializeXml(XmlConstruction.Forest, inputNode, xml.Type, output.Type));
        Reject("KORM-TYPE-003", () => SqlSemanticBuilder.SerializeXml(XmlConstruction.SerializeDocument,
            inputNode, output.Type, output.Type));
        var doc = Sql.Param("doc", Sql.GetDataType<JsonText>());
        var path = Sql.Param("path", SqlTypes.Text);
        var update = Sql.JsonSet(Sql.Value(doc), Sql.Value(path), Sql.Value(delta));
        var updated = (JsonConstructionNode)update.Node;
        var jsonResult = new AdvancedPortableMetadata(update.TypeDescriptor, "json.copy");
        var portableUpdate = SqlSemanticBuilder.DocumentCall(FunctionId.JsonSet, [],
            [SqlSemanticBuilder.Parameter(doc.Id, new AdvancedPortableMetadata(doc.Type.Descriptor, "json.copy").Type),
             SqlSemanticBuilder.Parameter(path.Id, output.Type), portableDelta], jsonResult.Type);
        Check(updated.Operation == portableUpdate.Operation && updated.ResultType == portableUpdate.ResultType &&
            portableUpdate.ResultType.RuntimeClrType is null && portableUpdate.Arguments.OfType<ParameterNode>()
                .Select(p => p.Slot).SequenceEqual([doc.Id, path.Id, delta.Id]));
    }
}
