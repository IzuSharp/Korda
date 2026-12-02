using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private Dictionary<ILocalSymbol, DataChangeDeltaTable<object>>? retainedImages;

    private sealed record DeltaColumn(DataChangeDeltaTable<object> Image, string Name) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Image.Column(Name, type);
    }

    private bool TryReadDeltaImage(IOperation input, out object? value)
    {
        value = null;
        if (input is ILocalReferenceOperation { Type: INamedTypeSymbol { Name: "DataChangeDeltaTable", ContainingAssembly.Name: "Korda.Orm.Language" } } local)
        {
            retainedImages ??= new(SymbolEqualityComparer.Default);
            if (!retainedImages.TryGetValue(local.Local, out var image))
            {
                if (NameInspectionLiteral.UnchangedLocalInitializer(local) is not IInvocationOperation initializer ||
                    matcher.Match(initializer.TargetMethod).Binding?.ResultRuleId != "mutation.delta-table")
                    throw new Unproved(local, "ORMPC004", "The row image must retain its original command and relation.");
                // This local and its origin already exist in the application. Aliases share the same change.
                using var ids = new RelationId.AllocationScope(-2L - local.Local.DeclaringSyntaxReferences[0].Span.Start);
                var nested = new StructuralSqlOperand(matcher, ImmutableArray.CreateBuilder<string>()) { retainedImages = retainedImages };
                if (nested.Read(initializer, initializer.Type!) is not DataChangeDeltaTable<object> found || !ReferenceEquals(found.Captured, ParameterValues.Empty))
                    throw new Unproved(local, "ORMPC004", "The row-image definition has unproved inputs.");
                retainedImages.Add(local.Local, image = found);
            }
            TableReads.Add(local);
            value = image;
            return true;
        }
        if (input is IBinaryOperation { OperatorMethod: null, OperatorKind: BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals } comparison &&
            IsImageMember(comparison.LeftOperand, "data-change.image") && comparison.RightOperand.ConstantValue is { HasValue: true, Value: int imageKind } &&
            Read(comparison.LeftOperand, comparison.LeftOperand.Type!) is DataChangeImage actualKind)
        {
            value = (actualKind == (DataChangeImage)imageKind) == (comparison.OperatorKind == BinaryOperatorKind.Equals);
            return true;
        }
        if (input is IPropertyReferenceOperation { Property.Name: "Length", Instance: IPropertyReferenceOperation
            { Property.Name: nameof(ResultShape.Columns), Instance: { } shapeSource } columns } length &&
            length.Property.ContainingType.OriginalDefinition.ToDisplayString() == "System.Collections.Immutable.ImmutableArray<T>" &&
            columns.Property.ContainingType.ToDisplayString() == "Korda.Orm.ResultShape" && IsImageMember(shapeSource, "data-change.shape") &&
            Read(shapeSource, shapeSource.Type!) is ResultShape shape)
        {
            value = shape.Columns.Length;
            return true;
        }
        var call = input as IInvocationOperation;
        var read = input as IPropertyReferenceOperation;
        var method = call?.TargetMethod ?? read?.Property.GetMethod;
        if (method is null || matcher.Match(method).Binding is not { ResultRuleId: "mutation.delta-table", ReplayRecipeId: { } recipe } binding)
            return false;
        var source = call?.Instance ?? read?.Instance;
        var receiver = source is null ? null : Read(source, source.Type!) as DataChangeDeltaTable<object>;
        var args = new object?[method.Parameters.Length];
        if (call is not null)
            foreach (var arg in call.Arguments) args[arg.Parameter!.Ordinal] = Read(arg.Value, arg.Parameter.Type);
        value = (binding.OperationId, receiver, args) switch
        {
            ("data-change.alias", { } table, [string alias]) => table.As(alias),
            ("data-change.column", { } table, [string name, SqlTypeDescriptor type]) => StructuralDocumentConstructor.WithType(type, new DeltaColumn(table, name), input),
            ("data-change.image", { } table, []) => table.Image,
            ("data-change.command", { } table, []) => table.Command,
            ("data-change.shape", { } table, []) => table.Shape,
            ("data-change.old.delete", _, [DeleteBuilder cmd]) => Erase(Sql.OldTable(cmd)),
            ("data-change.old.delete", _, [DeleteBuilder cmd, Projection<object> p]) => Sql.OldTable(cmd, p),
            ("data-change.old.update", _, [UpdateBuilder cmd]) => Erase(Sql.OldTable(cmd)),
            ("data-change.old.update", _, [UpdateBuilder cmd, Projection<object> p]) => Sql.OldTable(cmd, p),
            ("data-change.old.merge", _, [MergeBuilder cmd]) => Erase(Sql.OldTable(cmd)),
            ("data-change.old.merge", _, [MergeBuilder cmd, Projection<object> p]) => Sql.OldTable(cmd, p),
            ("data-change.new.insert", _, [InsertBuilder cmd]) => Erase(Sql.NewTable(cmd)),
            ("data-change.new.insert", _, [InsertBuilder cmd, Projection<object> p]) => Sql.NewTable(cmd, p),
            ("data-change.new.update", _, [UpdateBuilder cmd]) => Erase(Sql.NewTable(cmd)),
            ("data-change.new.update", _, [UpdateBuilder cmd, Projection<object> p]) => Sql.NewTable(cmd, p),
            ("data-change.new.merge", _, [MergeBuilder cmd]) => Erase(Sql.NewTable(cmd)),
            ("data-change.new.merge", _, [MergeBuilder cmd, Projection<object> p]) => Sql.NewTable(cmd, p),
            ("data-change.final.insert", _, [InsertBuilder cmd]) => Erase(Sql.FinalTable(cmd)),
            ("data-change.final.insert", _, [InsertBuilder cmd, Projection<object> p]) => Sql.FinalTable(cmd, p),
            ("data-change.final.update", _, [UpdateBuilder cmd]) => Erase(Sql.FinalTable(cmd)),
            ("data-change.final.update", _, [UpdateBuilder cmd, Projection<object> p]) => Sql.FinalTable(cmd, p),
            ("data-change.final.merge", _, [MergeBuilder cmd]) => Erase(Sql.FinalTable(cmd)),
            ("data-change.final.merge", _, [MergeBuilder cmd, Projection<object> p]) => Sql.FinalTable(cmd, p),
            _ => null
        };
        if (value is null) return false;
        recipes.Add(recipe);
        IncludesStructuralQuery = true;
        return true;

        bool IsImageMember(IOperation part, string id) => part is IPropertyReferenceOperation { Property.GetMethod: { } getter } &&
            matcher.Match(getter).Binding?.OperationId == id;
        static DataChangeDeltaTable<object> Erase(DataChangeDeltaTable<DynamicRecord> table) => new(table.Node, table.Captured, table.Command);
    }
}
