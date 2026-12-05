using System;
using System.Linq;
using System.Text;
using Korda.Orm.Generation.Model;

namespace Korda.Orm.Generation.Emission;

// Generate closed child readers in the parent factory. Only Dapper owns the outer reader loop.
internal static class NestedRowFactoryWriter
{
    internal static void Append(StringBuilder code, RowPlan root)
    {
        var emitter = new Writer(code);
        string bind = emitter.EmitRow(root);
        code.Append($$"""
            public override global::Dapper.RowFactory<{{root.TypeName}}> Bind(ResultShape shape, ProviderServices services)
            {
                var leaves = new RowMember[shape.Columns.Length];
                var state = new Binding(shape, services, leaves);
                // Check every conversion before asking the provider for any read delegate.
                {{bind}}(state, shape.Members, 0, false, "result");
                var read = {{bind}}(state, shape.Members, 0, true, "result");
                return new Factory(state, read!);
            }
            public override global::Dapper.RowFactory<{{root.TypeName}}> BindRaw(ProviderServices services) => throw ShapeError();

            private sealed record Binding(ResultShape Shape, ProviderServices Services, RowMember[] Leaves);
            private sealed class Factory(Binding state, Func<DbDataReader, {{root.TypeName}}> read) : global::Dapper.RowFactory<{{root.TypeName}}>
            {
                public override object? Tokenize(DbDataReader reader, Span<int> tokens, int columnOffset)
                {
                    if (columnOffset != 0 || reader.FieldCount != state.Leaves.Length || tokens.Length != reader.FieldCount)
                        throw ShapeError();
                    for (int i = 0; i < tokens.Length; i++)
                    {
                        var physical = state.Shape.Columns[i];
                        if (physical.Alias != reader.GetName(i)) throw ShapeError();
                        state.Services.ValidateReaderColumn(reader, i, physical, state.Leaves[i]);
                        tokens[i] = i;
                    }
                    return null;
                }
                public override {{root.TypeName}} Read(DbDataReader reader, ReadOnlySpan<int> tokens, int columnOffset, object? factoryState)
                    => read(reader);
            }
            private static ResultMember Find(ImmutableArray<ResultMember> members, string alias, ResultMemberKind kind)
            {
                foreach (var member in members)
                    if (member.Name == alias && member.Kind == kind) return member;
                throw ShapeError();
            }
            private static Func<DbDataReader, T>? Leaf<T>(Binding state, int ordinal, SqlTypeDescriptor logical,
                string? conversion, bool nullable, bool bind)
            {
                var column = state.Shape.Columns[ordinal];
                if (conversion != null && column.ConversionId != null && column.ConversionId != conversion) throw ShapeError();
                string? id = conversion ?? column.ConversionId;
                if (!bind)
                {
                    var leaf = new RowMember(ordinal, column.Alias, typeof(T), nullable, id);
                    state.Services.ValidateResult(column with { Type = logical }, leaf);
                    if (state.Leaves[ordinal] != null) throw ShapeError();
                    state.Leaves[ordinal] = leaf;
                    return null;
                }
                var read = state.Services.BindReader<T>(logical, id);
                return reader => read(reader, ordinal);
            }
            private static KordaOrmException Payload(NestedReadContext ctx) => new("KORM-NESTED-003", "Nested.Decode",
                $"Nested payload at '{ctx.Path}' does not match shape '{ctx.Shape.Id}'.") { ExpressionPath = ctx.Path };
            """);
    }

    private sealed class Writer(StringBuilder output)
    {
        private int serial;
        private void Line(string value) => output.AppendLine(value);
        private static string Q(string value) => SchemaDeclarationWriter.Literal(value);
        private static string Bool(bool value) => value ? "true" : "false";

        internal string EmitRow(RowPlan row, bool positional = false)
        {
            string name = "BindRow" + serial++;
            var children = row.Members.Select(m => m.Nested == null ? null : EmitChild(m.Nested)).ToArray();
            Line($"    private static Func<DbDataReader, {row.TypeName}>? {name}(Binding state, ImmutableArray<ResultMember> members, int start, bool bind, string path)");
            Line("    {");
            Line($"        if (members.Length != {row.Members.Length}) throw ShapeError();");
            for (int i = 0; i < row.Members.Length; i++)
            {
                var m = row.Members[i];
                string path = "path + " + Q("." + m.Alias);
                if (positional)
                {
                    Line($"        var m{i} = members[{i}];");
                    Line($"        if (m{i}.Kind != ResultMemberKind.Scalar) throw ShapeError();");
                }
                else Line($"        var m{i} = Find(members, {Q(m.Alias)}, ResultMemberKind.{m.Nested?.Kind ?? "Scalar"});");
                if (m.Nested == null)
                {
                    Line($"        if (m{i}.Width != 1) throw ShapeError();");
                    Line($"        var read{i} = Leaf<{m.TypeName}>(state, start + m{i}.FirstOrdinal, m{i}.LogicalType, {ConvertId(m)}, {Bool(m.Nullable)}, bind);");
                }
                else
                    Line($"        var read{i} = {children[i]}(state, m{i}, start + m{i}.FirstOrdinal, bind, {path});");
            }
            Line("        if (!bind) return null;");
            if (positional)
            {
                Line("        return reader => " + Construct(row, i => $"read{i}!(reader)") + ";");
                Line("    }");
                return name;
            }
            Line("        var order = new int[members.Length];");
            Line("        for (int i = 0; i < order.Length; i++) order[i] = members[i].Name switch");
            Line("        {");
            for (int i = 0; i < row.Members.Length; i++)
                Line($"            {Q(row.Members[i].Alias)} => {i},");
            Line("            _ => throw ShapeError()");
            Line("        };");
            Line("        return reader =>");
            Line("        {");
            for (int i = 0; i < row.Members.Length; i++)
                Line($"            {row.Members[i].TypeName} value{i} = default!;");
            Line("            foreach (int memberIndex in order)");
            Line("            {");
            Line("                switch (memberIndex)");
            Line("                {");
            for (int i = 0; i < row.Members.Length; i++)
                Line($"                    case {i}: value{i} = read{i}!(reader); break;");
            Line("                }");
            Line("            }");
            Line("            return " + Construct(row, i => "value" + i) + ";");
            Line("        };");
            Line("    }");
            return name;
        }

        private string EmitChild(NestedMemberPlan nested)
        {
            string name = "BindChild" + serial++;
            bool collection = nested.Kind == "Collection", optional = nested.Kind == "OptionalRow";
            string element = nested.ElementType;
            string? rowReader = !collection && nested.Row != null ? EmitRow(nested.Row, nested.Positional) : null;
            string? jsonReader = collection ? EmitJsonRow(nested) : null;
            string result = collection ? $"ImmutableArray<{element}>" : optional ? $"NestedRow<{element}>" : element;
            Line($"    private static Func<DbDataReader, {result}>? {name}(Binding state, ResultMember member, int start, bool bind, string path)");
            Line("    {");
            Line("        var shape = member.Nested ?? throw ShapeError();");
            Line($"        if (shape.MappingId != {Q(nested.ElementIdentity)}) throw ShapeError();");
            if (collection)
            {
                Line("        if (member.Width != 1 || state.Shape.Columns[start].ConversionId != \"nested.payload.utf8\") throw ShapeError();");
                Line($"        Validate{jsonReader}(shape, state.Services);");
                Line("        var wire = state.Shape.Columns[start].Type with { Nullability = SqlNullability.NonNull };");
                Line("        var bytes = Leaf<ReadOnlyMemory<byte>>(state, start, wire, \"nested.payload.utf8\", false, bind);");
                Line("        if (!bind) return null;");
                Line($"        return reader => {{ var data = bytes!(reader); return NestedJsonDecoder.ReadCollection<{element}>(data, new(data, shape, path, shape.Budget.MaxDepth), {jsonReader}); }};");
            }
            else
            {
                Line($"        if (shape.RowColumns.Length != member.Width || (shape.Presence == NestedPresencePolicy.Required) == {Bool(optional)}) throw ShapeError();");
                Line("        if (shape.RowMembers.IsEmpty || (long)shape.RowMembers[^1].FirstOrdinal + shape.RowMembers[^1].Width != member.Width) throw ShapeError();");
                Line("        for (int i = 0; i < member.Width; i++)");
                Line("        {");
                Line("            var physical = state.Shape.Columns[start + i];");
                Line("            if (shape.RowColumns[i] != (physical with { Ordinal = i })) throw ShapeError();");
                Line("        }");
                if (optional)
                {
                    Line("        var discriminator = state.Shape.Columns[start].Type with { Nullability = SqlNullability.NonNull };");
                    Line("        if (discriminator.Id.Value != \"int64\") throw ShapeError();");
                    Line("        var present = Leaf<long>(state, start, discriminator, state.Shape.Columns[start].ConversionId, false, bind);");
                }
                if (rowReader != null)
                    Line($"        var child = {rowReader}(state, shape.RowMembers, start, bind, path);");
                else if (nested.VariableRecord)
                {
                    Line("        if (!bind) { NestedDynamicRowReader.Validate(shape, state.Services, start, state.Leaves); return null; }");
                    Line("        var child = NestedDynamicRowReader.Bind(shape, state.Services, start);");
                }
                else
                {
                    Line("        if (shape.RowMembers is not [{Kind:ResultMemberKind.Scalar, Width:1} scalar]) throw ShapeError();");
                    Line($"        var child = Leaf<{element}>(state, start + scalar.FirstOrdinal, scalar.LogicalType, null, {Bool(IsNullable(element))}, bind);");
                }
                Line("        if (!bind) return null;");
                Line(optional ? $"        return reader => NestedJsonCells.Presence(reader.IsDBNull(start) ? null : present!(reader), path) ? NestedRow<{element}>.Some(child!(reader)) : NestedRow<{element}>.None;" : "        return child;");
            }
            Line("    }");
            return name;
        }

        private static bool IsNullable(string type) => type.EndsWith("?", StringComparison.Ordinal);
        private static string ConvertId(MemberPlan m) => m.ConversionId == null ? "null" : Q(m.ConversionId);
        private static string Construct(RowPlan row, Func<int, string> read)
        {
            var args = row.Constructor.Parameters.Select(read);
            var assignments = row.Constructor.Assignments.Select(i => "@" + row.Members[i].Name + " = " + read(i));
            return $"new {row.TypeName}({string.Join(", ", args)})" + (row.Constructor.Assignments.IsEmpty ? "" : " { " + string.Join(", ", assignments) + " }");
        }

        private string EmitJsonRow(NestedMemberPlan plan)
        {
            string name = "JsonRow" + serial++;
            if (plan.VariableRecord)
            {
                Line($"    private static void Validate{name}(NestedShapeDescriptor shape, ProviderServices services) => NestedDynamicRecords.Validate(shape, services.Profile);");
                Line($"    private static DynamicRecord {name}(ref global::System.Text.Json.Utf8JsonReader r, NestedReadContext ctx) => NestedDynamicRecords.Read(ref r, ctx);");
                return name;
            }
            var row = plan.Row;
            var members = row?.Members;
            int count = members?.Length ?? 1;
            var children = new string?[count];
            for (int i = 0; i < count; i++)
                if (members?[i].Nested is { } child) children[i] = EmitJsonRow(child);

            Line($"    private static void Validate{name}(NestedShapeDescriptor shape, ProviderServices services)");
            Line("    {");
            Line($"        if (shape.JsonMembers.Length != {count} || shape.MappingId != {Q(plan.ElementIdentity)}) throw ShapeError();");
            if (row != null && !plan.Positional) Line($"        var seen = new bool[{count}];");
            Line("        for (int i = 0; i < shape.JsonMembers.Length; i++)");
            Line("        {");
            Line("            var cell = shape.JsonMembers[i];");
            Line("            if (cell.CellIndex != i) throw ShapeError();");
            string selector = plan.Positional ? "cell.CellIndex" : "cell.Name";
            string Case(int index) => plan.Positional ? index.ToString(System.Globalization.CultureInfo.InvariantCulture) : Q(row!.Members[index].Alias);
            if (row != null) Line($"            switch ({selector}) {{");
            for (int i = 0; i < count; i++)
            {
                var member = members?[i];
                if (member != null)
                {
                    Line($"            case {Case(i)}:");
                    if (!plan.Positional) Line($"                if (seen[{i}]) throw ShapeError(); seen[{i}] = true;");
                }
                string type = member?.TypeName ?? plan.ElementType;
                string? conversion = member?.ConversionId;
                Line($"                if (cell.Kind != ResultMemberKind.{member?.Nested?.Kind ?? "Scalar"} || cell.LogicalType.ClrType != typeof({member?.TypeOfName ?? plan.ElementTypeOf})) throw ShapeError();");
                if (member?.Nested != null)
                {
                    Line("                if (cell.Nested == null || cell.ConversionId != null) throw ShapeError();");
                    Line($"                Validate{children[i]}(cell.Nested, services);");
                }
                else
                {
                    if (conversion != null)
                        Line($"                if (cell.ConversionId != null && cell.ConversionId != {Q(conversion)}) throw ShapeError();");
                    var (ids, conversions, _) = JsonType(type);
                    string id = conversion == null ? "cell.ConversionId" : Q(conversion);
                    Line($"                if (!(cell.LogicalType.Id.Value is {ids}) || !({id} is {conversions}))");
                    Line("                    throw new KordaOrmException(\"KORM-NESTED-006\", \"Nested.Cell\",");
                    Line("                        $\"Nested cell '{cell.LogicalType.Id.Value}' has no lossless encoding for '{services.Profile.Family}'.\")");
                    Line("                        { Profile = services.Profile, ExpressionPath = cell.Name };");
                }
                if (member != null) Line("                break;");
            }
            if (row != null) Line("            default: throw ShapeError(); }");
            Line("        }");
            Line("    }");

            Line($"    private static {plan.ElementType} {name}(ref global::System.Text.Json.Utf8JsonReader r, NestedReadContext ctx)");
            Line("    {");
            Line("        if (r.TokenType != global::System.Text.Json.JsonTokenType.StartArray) throw Payload(ctx);");
            for (int i = 0; i < count; i++) Line($"        {members?[i].TypeName ?? plan.ElementType} value{i} = default!;");
            Line("        foreach (var cell in ctx.Shape.JsonMembers)");
            Line("        {");
            Line("            if (!r.Read()) throw Payload(ctx);");
            if (row != null) Line($"            switch ({selector}) {{");
            for (int i = 0; i < count; i++)
            {
                var m = members?[i];
                string type = m?.TypeName ?? plan.ElementType;
                if (m != null) Line($"            case {Case(i)}:");
                if (m?.Nested is { } child)
                {
                    string context = $"child{i}";
                    Line($"                var {context} = ctx.Child(cell.Nested!, cell.Name);");
                    if (child.Kind == "Collection")
                        Line($"                value{i} = NestedJsonDecoder.ReadCollectionValue<{child.ElementType}>(ref r, {context}, {children[i]});");
                    else if (child.Kind == "RequiredRow")
                        Line($"                value{i} = {children[i]}(ref r, {context});");
                    else
                    {
                        Line($"                if (r.TokenType != global::System.Text.Json.JsonTokenType.StartArray || !r.Read() || r.TokenType == global::System.Text.Json.JsonTokenType.EndArray) throw Payload({context});");
                        Line($"                bool present{i} = NestedJsonCells.Presence(r.TokenType == global::System.Text.Json.JsonTokenType.Number && r.TryGetInt64(out var bit{i}) ? bit{i} : null, {context}.Path);");
                        Line($"                if (!r.Read()) throw Payload({context});");
                        Line($"                if (present{i}) value{i} = NestedRow<{child.ElementType}>.Some({children[i]}(ref r, {context}));");
                        Line($"                else if (r.TokenType != global::System.Text.Json.JsonTokenType.Null) throw Payload({context});");
                        Line($"                if (!r.Read() || r.TokenType != global::System.Text.Json.JsonTokenType.EndArray) throw Payload({context});");
                    }
                }
                else
                {
                    var (_, _, method) = JsonType(type);
                    string conversion = m?.ConversionId == null ? "cell.ConversionId" : Q(m.ConversionId);
                    bool nullable = m?.Nullable ?? IsNullable(type);
                    string args = method switch {
                        "Int16" or "Int32" or "Double" => ", " + conversion + ", cell.Name",
                        "Decimal" => ", cell.LogicalType.Facets, " + conversion + ", cell.Name",
                        "Time" or "Timestamp" or "Instant" => ", cell.LogicalType.Facets.Precision ?? 6",
                        "Json" or "Jsonb" => ", " + Bool(nullable), _ => ""
                    };
                    string read = method == "" ? "throw ShapeError()" : $"NestedJsonCells.{method}(ref r, ctx{args})";
                    if (method is "Json" or "Jsonb")
                    {
                        if (!nullable) read += " ?? throw Payload(ctx)";
                    }
                    else if (nullable) read = "r.TokenType == global::System.Text.Json.JsonTokenType.Null ? default(" + type + ") : " + read;
                    Line($"                value{i} = {read};");
                }
                if (m != null) Line("                break;");
            }
            if (row != null) Line("            default: throw Payload(ctx); }");
            Line("        }");
            Line("        if (!r.Read() || r.TokenType != global::System.Text.Json.JsonTokenType.EndArray) throw Payload(ctx);");
            Line("        return " + (row == null ? "value0" : Construct(row, i => "value" + i)) + ";");
            Line("    }");
            return name;
        }

        private static (string Ids, string Conversions, string Method) JsonType(string type)
        {
            return type.TrimEnd('?').Replace("global::", "") switch
            {
                "short" => ("\"int16\"", "null or \"cast.int16.checked\"", "Int16"),
                "int" => ("\"int32\"", "null or \"cast.int32.checked\"", "Int32"),
                "long" => ("\"int64\"", "null", "Int64"),
                "bool" => ("\"boolean\"", "null", "Boolean"),
                "string" => ("\"text\"", "null", "Text"),
                "float" => ("\"float32\"", "null", "Single"),
                "double" => ("\"float64\"", "null or \"aggregate.floating.double\"", "Double"),
                "decimal" => ("\"decimal\"", "null or \"aggregate.int-sum.decimal\" or \"aggregate.numeric-avg.decimal\" or \"aggregate.decimal-sum.decimal\"", "Decimal"),
                "byte[]" => ("\"binary\"", "null", "Binary"),
                "System.Guid" => ("\"uuid\"", "null", "Uuid"),
                "System.DateOnly" => ("\"date\"", "null", "Date"),
                "System.TimeOnly" => ("\"time\"", "null", "Time"),
                "System.DateTime" => ("\"timestamp\"", "null", "Timestamp"),
                "System.DateTimeOffset" => ("\"timestamptz\"", "null", "Instant"),
                "Korda.Orm.JsonText" => ("\"json\"", "null", "Json"),
                "Korda.Orm.JsonbText" => ("\"pg.jsonb\"", "null", "Jsonb"),
                _ => ("null", "null", "")
            };
        }
    }
}
