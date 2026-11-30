namespace Korda.Orm;

internal static class UpdateAssignmentRenderer
{
    // The UPDATE statement writer delegates its whole SET list here, after binding its target and FROM relations.
    internal static void Write(UpdateNode command, ISqlWriter writer)
    {
        DmlValidator.ValidateProfile(command, writer.Profile);
        if (writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
        {
            Separated(DmlValidator.ScalarAssignments(command.Assignments, writer.Profile), Scalar);
            return;
        }

        Separated(command.Assignments, item =>
        {
            if (item is AssignmentNode scalar)
            {
                Scalar(scalar);
                return;
            }
            var row = (RowAssignmentNode)item;
            writer.Write("(");
            Separated(DmlValidator.AssignedColumns(row), column => writer.Write(writer.Identifier(column.Name)));
            writer.Write(") = ");
            if (row.Value is RowValueNode values)
            {
                writer.Write(writer.Profile.Family == DatabaseFamily.PostgreSql ? "ROW(" : "(");
                Separated(values.Items, value => writer.Visit(value, 0));
                writer.Write(")");
            }
            else Subquery(row.Value);
        });

        void Scalar(AssignmentNode assignment)
        {
            if (!command.From.IsEmpty && writer.Profile.Family is (DatabaseFamily.MySql or DatabaseFamily.MariaDb))
                writer.Visit(assignment.Target, 0);
            else writer.Write(writer.Identifier(assignment.Target.Name));
            writer.Write(" = ");
            if (assignment.Value is QueryNode query) Subquery(query);
            else writer.Visit(assignment.Value, 0);
        }

        void Subquery(SqlNode query)
        {
            writer.Write("(");
            writer.Visit(query, 0);
            writer.Write(")");
        }

        void Separated<T>(IEnumerable<T> items, Action<T> writeItem)
        {
            bool first = true;
            foreach (var item in items)
            {
                if (!first) writer.Write(", ");
                writeItem(item);
                first = false;
            }
        }
    }
}
