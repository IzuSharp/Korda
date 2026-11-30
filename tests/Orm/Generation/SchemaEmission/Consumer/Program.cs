using System.Runtime.CompilerServices;
using Example.Archive;
using Korda.Orm;

if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Native AOT required.");
var table = Tables.Archive;
var alias = table.As("a");
var row = new Example.Archive.Rows.Archive(long.MaxValue, null);
var metadata = Example.Archive.TableRefs.Archive.Metadata;
if (table.Table.Id == alias.Table.Id || table.Id.TypeDescriptor.Id.Value != "int64" ||
    table.Id.TypeDescriptor.Facets.Precision != null || metadata.Columns[0].Facets.Precision != 19 ||
    alias.Refine.TypeDescriptor.Nullability != SqlNullability.Nullable || row.Id != long.MaxValue ||
    row.Refine is not null || metadata.Columns.Length != 3 || !metadata.Columns[2].Hidden ||
    metadata.Keys.Single().Columns.Single() != metadata.Columns[0].Id)
    throw new InvalidOperationException("Typed alias, nullable columns or physical metadata changed.");
if (!Example.Archive.Types.moodLabels.Values.SequenceEqual([
    (Example.Archive.Types.mood.@class, "class"), (Example.Archive.Types.mood.is_u002D_active, "is-active")]))
    throw new InvalidOperationException("Enum labels must preserve exact database spelling and ordinal values.");
Console.WriteLine("Generated schema declarations passed under Native AOT.");
