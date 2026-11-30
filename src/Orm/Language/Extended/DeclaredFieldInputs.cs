namespace Korda.Orm;

internal sealed class DeclaredFieldInputs : IFieldInputFactory
{
    private static readonly DeclaredFieldInputs Instance = new();
    private DeclaredFieldInputs() { }

    IField IFieldInputFactory.Capture<T>(T input, SqlType<T> type) => Sql.Value(input, type);

    internal static IField Capture(DynamicCell cell) => cell.Capture(Instance);

    internal static IField Capture(IField declaration, DynamicRecord row, int index) =>
        QueryProjection.Payload(declaration).CaptureCell(row, index, Instance);

    internal static IField Capture(IField declaration, object? input) =>
        input is IField expression ? expression : QueryProjection.Payload(declaration).CaptureInput(input, Instance);
}
