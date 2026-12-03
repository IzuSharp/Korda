using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private readonly Dictionary<ILocalSymbol, TableLike> retainedRowSources = new(SymbolEqualityComparer.Default);

    private TableLike RetainedRowSource(ILocalReferenceOperation read, bool document, bool projected = false)
    {
        if (!retainedRowSources.TryGetValue(read.Local, out var table))
        {
            if (NameInspectionLiteral.UnchangedLocalInitializer(read) is not IInvocationOperation initializer ||
                matcher.Match(initializer.TargetMethod).Binding is not { } binding ||
                (document ? binding.ReplayRecipeId != "Korda.Orm.DocumentTableSource.As" : projected
                    ? binding.ResultRuleId is not ("relation.named-columns" or "relation.closed-source" or "relation.closed-join" or "aggregate.filter") &&
                      binding.ReplayRecipeId != "Korda.Orm.SqlFragment.AsTable"
                    : binding.ResultRuleId != "relation.closed-source"))
                throw new Unproved(read, "ORMPC004", "The row source needs a closed unchanged declaration.");
            // This declaration already ran in the caller. A disjoint private range represents its
            // identities in the host, including any aliases, while replay retains the actual local.
            long privateStart = -((1L + read.Local.DeclaringSyntaxReferences[0].Span.Start) << 32);
            using var identities = new RelationId.AllocationScope(privateStart);
            var nested = new StructuralSqlOperand(matcher, ImmutableArray.CreateBuilder<string>());
            if (nested.Read(initializer, initializer.Type!) is not TableLike result ||
                (document ? result is not DocumentTable || identities.Used != 1 : projected ? result is not (ModifiedTable or SampleTable or TableView or SqlFragmentTable) : result is not TableFunction || identities.Used < 1) ||
                !projected && nested.TableReads.Count != 0 || !ReferenceEquals(result.Captured, ParameterValues.Empty))
                throw new Unproved(read, "ORMPC004", "The row source needs a closed unchanged declaration.");
            retainedRowSources.Add(read.Local, table = result);
        }
        TableReads.Add(read);
        return table;
    }

    private bool TryReadFunctionOutput(IOperation source, out object? result)
    {
        result = null;
        if (source is ILocalReferenceOperation local && local.Type?.ToDisplayString() == "Korda.Orm.TableFunction" &&
            local.Type.ContainingAssembly.Identity.GetDisplayName() == typeof(TableFunction).Assembly.FullName)
        {
            result = RetainedRowSource(local, document: false);
            return true;
        }
        if (source is IPropertyReferenceOperation item && IsRowsFromItem(item, matcher))
        {
            if (item.Arguments is not [{ Value.ConstantValue: { HasValue: true, Value: int index } }])
                throw new Unproved(item, "ORMPC004", "The selected table-function position must be a constant.");
            if (Read(item.Instance!, item.Instance!.Type!) is not ImmutableArray<TableFunction> tables)
                throw UnknownFunctionOutput(item);
            if ((uint)index >= (uint)tables.Length)
                throw new Unproved(item, "ORMPC008", "The table-function index is outside the declared ROWS FROM sources.");
            result = tables[index];
            return true;
        }
        var (member, instance) = source switch
        {
            IInvocationOperation call => (call.TargetMethod, call.Instance),
            IPropertyReferenceOperation property => (property.Property.GetMethod, property.Instance),
            _ => default
        };
        if (member is null || instance is null ||
            matcher.Match(member).Binding is not { ResultRuleId: "relation.function-output" } binding) return false;
        var recipe = "Korda.Orm.TableFunction." + member.Name;
        if (binding.SemanticRecipeId != recipe || binding.ReplayRecipeId != recipe ||
            Read(instance, instance.Type!) is not TableFunction function) throw UnknownFunctionOutput(source);
        if (member.Name == "get_Shape") result = function.Shape;
        else if (member.Name == nameof(TableFunction.Column) && source is IInvocationOperation column)
        {
            var name = column.Arguments.Single(a => a.Parameter!.Ordinal == 0);
            var type = column.Arguments.Single(a => a.Parameter!.Ordinal == 1);
            if (Read(name.Value, name.Parameter!.Type) is not string alias || Read(type.Value, type.Parameter!.Type) is not SqlTypeDescriptor descriptor)
                throw UnknownFunctionOutput(column);
            result = StructuralDocumentConstructor.WithType(descriptor, new FunctionColumn(function, alias), column);
        }
        else throw UnknownFunctionOutput(source);
        IncludesStructuralQuery = true;
        recipes.Add(recipe);
        return true;
    }

    internal static bool IsRowsFromItem(IPropertyReferenceOperation item, KnownMethodMatcher matcher) =>
        item is { Property.IsIndexer: true, Instance: IInvocationOperation list } &&
        SymbolEqualityComparer.Default.Equals(item.Property.ContainingType, list.TargetMethod.ReturnType) &&
        matcher.Match(list.TargetMethod).Binding?.OperationId == "relation.rows-from.get-tables";

    private sealed record JsonRowSource(string Method, Field<string>? Path) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> document) => Method == nameof(Sql.JsonEach) ? Sql.JsonEach(document, Path) : Sql.JsonTree(document, Path);
    }

    private sealed record FunctionColumn(TableFunction Table, string Name) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Table.Column(Name, type);
    }

    private static Unproved UnknownFunctionOutput(IOperation at) =>
        new(at, "ORMPC004", "The function output needs a known table, column name and SQL type.");
}
