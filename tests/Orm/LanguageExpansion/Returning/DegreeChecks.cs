using Korda.Orm;

internal static class DegreeChecks
{
    internal static void Run(Mutation command, Field<int> field)
    {
        Check(command.ReturningResult(field).Projection.Fields.Length == 1);
        Check(command.ReturningResult(field, field).Projection.Fields.Length == 2);
        Check(command.ReturningResult(field, field, field).Projection.Fields.Length == 3);
        Check(command.ReturningResult(field, field, field, field).Projection.Fields.Length == 4);
        Check(command.ReturningResult(field, field, field, field, field).Projection.Fields.Length == 5);
        Check(command.ReturningResult(field, field, field, field, field, field).Projection.Fields.Length == 6);
        Check(command.ReturningResult(field, field, field, field, field, field, field).Projection.Fields.Length == 7);
        Check(command.ReturningResult(field, field, field, field, field, field, field, field).Projection.Fields.Length == 8);
        Check(command.ReturningResult(field, field, field, field, field, field, field, field, field).Projection.Fields.Length == 9);
        Check(command.ReturningResult(field, field, field, field, field, field, field, field, field, field).Projection.Fields.Length == 10);
        Check(command.ReturningResult(field, field, field, field, field, field, field, field, field, field, field).Projection.Fields.Length == 11);
        Check(command.ReturningResult(field, field, field, field, field, field, field, field, field, field, field, field).Projection.Fields.Length == 12);
        Check(command.ReturningResult(field, field, field, field, field, field, field, field, field, field, field, field, field).Projection.Fields.Length == 13);
        Check(command.ReturningResult(field, field, field, field, field, field, field, field, field, field, field, field, field, field).Projection.Fields.Length == 14);
        Check(command.ReturningResult(field, field, field, field, field, field, field, field, field, field, field, field, field, field, field).Projection.Fields.Length == 15);
        Check(command.ReturningResult(field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field).Projection.Fields.Length == 16);
        Check(command.ReturningResult(field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field).Projection.Fields.Length == 17);
        Check(command.ReturningResult(field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field).Projection.Fields.Length == 18);
        Check(command.ReturningResult(field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field).Projection.Fields.Length == 19);
        Check(command.ReturningResult(field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field).Projection.Fields.Length == 20);
        Check(command.ReturningResult(field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field).Projection.Fields.Length == 21);
        Check(command.ReturningResult(field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field, field).Projection.Fields.Length == 22);
        static void Check(bool ok)
        {
            if (!ok) throw new InvalidOperationException("Incorrect static RETURNING degree.");
        }
    }
}
