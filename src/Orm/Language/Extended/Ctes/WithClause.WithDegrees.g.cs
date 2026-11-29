namespace Korda.Orm;

public partial class WithClause
{
    /// <summary>Declares a common table expression using its projected names.</summary>
    public WithAsStep With(string name) =>
        new(this, Sql.Name(name), []);

    /// <summary>Declares a common table expression with ordered column aliases.</summary>
    public WithAsStep With(string name, params string[] aliases) =>
        new(this, Sql.Name(name), aliases);

    /// <summary>Declares a common table expression with ordered column aliases.</summary>
    public WithAsStep With(string name, IEnumerable<string> aliases) =>
        new(this, Sql.Name(name), aliases.ToArray());

    /// <summary>Declares a common table expression with 1 column alias.</summary>
    public WithAsStep1 With(string name, string column1) =>
        new(this, Sql.Name(name).Fields(column1));

    /// <summary>Declares a common table expression with 2 column aliases.</summary>
    public WithAsStep2 With(string name, string column1, string column2) =>
        new(this, Sql.Name(name).Fields(column1, column2));

    /// <summary>Declares a common table expression with 3 column aliases.</summary>
    public WithAsStep3 With(string name, string column1, string column2, string column3) =>
        new(this, Sql.Name(name).Fields(column1, column2, column3));

    /// <summary>Declares a common table expression with 4 column aliases.</summary>
    public WithAsStep4 With(string name, string column1, string column2, string column3, string column4) =>
        new(this, Sql.Name(name).Fields(column1, column2, column3, column4));

    /// <summary>Declares a common table expression with 5 column aliases.</summary>
    public WithAsStep5 With(string name, string column1, string column2, string column3, string column4, string column5) =>
        new(this, Sql.Name(name).Fields(column1, column2, column3, column4, column5));

    /// <summary>Declares a common table expression with 6 column aliases.</summary>
    public WithAsStep6 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6) =>
        new(this, Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6));

    /// <summary>Declares a common table expression with 7 column aliases.</summary>
    public WithAsStep7 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7) =>
        new(this, Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7));

    /// <summary>Declares a common table expression with 8 column aliases.</summary>
    public WithAsStep8 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8) =>
        new(this, Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8));

    /// <summary>Declares a common table expression with 9 column aliases.</summary>
    public WithAsStep9 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9) =>
        new(this, Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9));

    /// <summary>Declares a common table expression with 10 column aliases.</summary>
    public WithAsStep10 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10) =>
        new(this, Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10));

    /// <summary>Declares a common table expression with 11 column aliases.</summary>
    public WithAsStep11 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11) =>
        new(this, Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11));

    /// <summary>Declares a common table expression with 12 column aliases.</summary>
    public WithAsStep12 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12) =>
        new(this, Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12));

    /// <summary>Declares a common table expression with 13 column aliases.</summary>
    public WithAsStep13 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13) =>
        new(this, Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13));

    /// <summary>Declares a common table expression with 14 column aliases.</summary>
    public WithAsStep14 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14) =>
        new(this, Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14));

    /// <summary>Declares a common table expression with 15 column aliases.</summary>
    public WithAsStep15 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15) =>
        new(this, Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15));

    /// <summary>Declares a common table expression with 16 column aliases.</summary>
    public WithAsStep16 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15, string column16) =>
        new(this, Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16));

    /// <summary>Declares a common table expression with 17 column aliases.</summary>
    public WithAsStep17 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15, string column16, string column17) =>
        new(this, Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17));

    /// <summary>Declares a common table expression with 18 column aliases.</summary>
    public WithAsStep18 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15, string column16, string column17,
        string column18) =>
        new(this, Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18));

    /// <summary>Declares a common table expression with 19 column aliases.</summary>
    public WithAsStep19 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15, string column16, string column17,
        string column18, string column19) =>
        new(this, Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19));

    /// <summary>Declares a common table expression with 20 column aliases.</summary>
    public WithAsStep20 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15, string column16, string column17,
        string column18, string column19, string column20) =>
        new(this, Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19,
        column20));

    /// <summary>Declares a common table expression with 21 column aliases.</summary>
    public WithAsStep21 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15, string column16, string column17,
        string column18, string column19, string column20, string column21) =>
        new(this, Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19,
        column20, column21));

    /// <summary>Declares a common table expression with 22 column aliases.</summary>
    public WithAsStep22 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15, string column16, string column17,
        string column18, string column19, string column20, string column21, string column22) =>
        new(this, Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19,
        column20, column21, column22));

    /// <summary>Declares a common table expression using its projected names.</summary>
    public WithAsStep With(SqlName name) =>
        new(this, name, []);

    /// <summary>Declares a common table expression with ordered column aliases.</summary>
    public WithAsStep With(SqlName name, params SqlName[] aliases) =>
        new(this, name, aliases.Select(NameOperations.Segment).ToArray());

    /// <summary>Declares a common table expression with ordered column aliases.</summary>
    public WithAsStep With(SqlName name, IEnumerable<SqlName> aliases) =>
        new(this, name, aliases.Select(NameOperations.Segment).ToArray());

    /// <summary>Declares a common table expression with 1 column alias.</summary>
    public WithAsStep1 With(SqlName name, SqlName column1) =>
        new(this, name.Fields(column1));

    /// <summary>Declares a common table expression with 2 column aliases.</summary>
    public WithAsStep2 With(SqlName name, SqlName column1, SqlName column2) =>
        new(this, name.Fields(column1, column2));

    /// <summary>Declares a common table expression with 3 column aliases.</summary>
    public WithAsStep3 With(SqlName name, SqlName column1, SqlName column2, SqlName column3) =>
        new(this, name.Fields(column1, column2, column3));

    /// <summary>Declares a common table expression with 4 column aliases.</summary>
    public WithAsStep4 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4) =>
        new(this, name.Fields(column1, column2, column3, column4));

    /// <summary>Declares a common table expression with 5 column aliases.</summary>
    public WithAsStep5 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5) =>
        new(this, name.Fields(column1, column2, column3, column4, column5));

    /// <summary>Declares a common table expression with 6 column aliases.</summary>
    public WithAsStep6 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6) =>
        new(this, name.Fields(column1, column2, column3, column4, column5, column6));

    /// <summary>Declares a common table expression with 7 column aliases.</summary>
    public WithAsStep7 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7) =>
        new(this, name.Fields(column1, column2, column3, column4, column5, column6, column7));

    /// <summary>Declares a common table expression with 8 column aliases.</summary>
    public WithAsStep8 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8) =>
        new(this, name.Fields(column1, column2, column3, column4, column5, column6, column7, column8));

    /// <summary>Declares a common table expression with 9 column aliases.</summary>
    public WithAsStep9 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9) =>
        new(this, name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9));

    /// <summary>Declares a common table expression with 10 column aliases.</summary>
    public WithAsStep10 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10) =>
        new(this, name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10));

    /// <summary>Declares a common table expression with 11 column aliases.</summary>
    public WithAsStep11 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11) =>
        new(this, name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11));

    /// <summary>Declares a common table expression with 12 column aliases.</summary>
    public WithAsStep12 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12) =>
        new(this, name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12));

    /// <summary>Declares a common table expression with 13 column aliases.</summary>
    public WithAsStep13 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13) =>
        new(this, name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13));

    /// <summary>Declares a common table expression with 14 column aliases.</summary>
    public WithAsStep14 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14) =>
        new(this, name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14));

    /// <summary>Declares a common table expression with 15 column aliases.</summary>
    public WithAsStep15 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15) =>
        new(this, name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15));

    /// <summary>Declares a common table expression with 16 column aliases.</summary>
    public WithAsStep16 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15, SqlName column16) =>
        new(this, name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16));

    /// <summary>Declares a common table expression with 17 column aliases.</summary>
    public WithAsStep17 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15, SqlName column16,
        SqlName column17) =>
        new(this, name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17));

    /// <summary>Declares a common table expression with 18 column aliases.</summary>
    public WithAsStep18 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15, SqlName column16,
        SqlName column17, SqlName column18) =>
        new(this, name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18));

    /// <summary>Declares a common table expression with 19 column aliases.</summary>
    public WithAsStep19 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15, SqlName column16,
        SqlName column17, SqlName column18, SqlName column19) =>
        new(this, name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19));

    /// <summary>Declares a common table expression with 20 column aliases.</summary>
    public WithAsStep20 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15, SqlName column16,
        SqlName column17, SqlName column18, SqlName column19, SqlName column20) =>
        new(this, name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19,
        column20));

    /// <summary>Declares a common table expression with 21 column aliases.</summary>
    public WithAsStep21 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15, SqlName column16,
        SqlName column17, SqlName column18, SqlName column19, SqlName column20, SqlName column21) =>
        new(this, name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19,
        column20, column21));

    /// <summary>Declares a common table expression with 22 column aliases.</summary>
    public WithAsStep22 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15, SqlName column16,
        SqlName column17, SqlName column18, SqlName column19, SqlName column20, SqlName column21,
        SqlName column22) =>
        new(this, name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19,
        column20, column21, column22));

    /// <summary>Selects 1 typed field in declaration order.</summary>
    public Query<T1> Select<T1>(Field<T1> field1) =>
        Bind(Sql.Select(field1));

    /// <summary>Selects 1 typed field with duplicate elimination.</summary>
    public Query<T1> SelectDistinct<T1>(Field<T1> field1) =>
        Select(field1).Distinct();

    /// <summary>Selects 2 typed fields in declaration order.</summary>
    public Query<Row<T1, T2>> Select<T1, T2>(Field<T1> field1, Field<T2> field2) =>
        Bind(Sql.Select(field1, field2));

    /// <summary>Selects 2 typed fields with duplicate elimination.</summary>
    public Query<Row<T1, T2>> SelectDistinct<T1, T2>(Field<T1> field1, Field<T2> field2) =>
        Select(field1, field2).Distinct();

    /// <summary>Selects 3 typed fields in declaration order.</summary>
    public Query<Row<T1, T2, T3>> Select<T1, T2, T3>(Field<T1> field1, Field<T2> field2, Field<T3> field3) =>
        Bind(Sql.Select(field1, field2, field3));

    /// <summary>Selects 3 typed fields with duplicate elimination.</summary>
    public Query<Row<T1, T2, T3>> SelectDistinct<T1, T2, T3>(Field<T1> field1, Field<T2> field2, Field<T3> field3) =>
        Select(field1, field2, field3).Distinct();

    /// <summary>Selects 4 typed fields in declaration order.</summary>
    public Query<Row<T1, T2, T3, T4>> Select<T1, T2, T3, T4>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4) =>
        Bind(Sql.Select(field1, field2, field3, field4));

    /// <summary>Selects 4 typed fields with duplicate elimination.</summary>
    public Query<Row<T1, T2, T3, T4>> SelectDistinct<T1, T2, T3, T4>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4) =>
        Select(field1, field2, field3, field4).Distinct();

    /// <summary>Selects 5 typed fields in declaration order.</summary>
    public Query<Row<T1, T2, T3, T4, T5>> Select<T1, T2, T3, T4, T5>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5) =>
        Bind(Sql.Select(field1, field2, field3, field4, field5));

    /// <summary>Selects 5 typed fields with duplicate elimination.</summary>
    public Query<Row<T1, T2, T3, T4, T5>> SelectDistinct<T1, T2, T3, T4, T5>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5) =>
        Select(field1, field2, field3, field4, field5).Distinct();

    /// <summary>Selects 6 typed fields in declaration order.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6>> Select<T1, T2, T3, T4, T5, T6>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6) =>
        Bind(Sql.Select(field1, field2, field3, field4, field5, field6));

    /// <summary>Selects 6 typed fields with duplicate elimination.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6>> SelectDistinct<T1, T2, T3, T4, T5, T6>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6) =>
        Select(field1, field2, field3, field4, field5, field6).Distinct();

    /// <summary>Selects 7 typed fields in declaration order.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7>> Select<T1, T2, T3, T4, T5, T6, T7>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7) =>
        Bind(Sql.Select(field1, field2, field3, field4, field5, field6, field7));

    /// <summary>Selects 7 typed fields with duplicate elimination.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7) =>
        Select(field1, field2, field3, field4, field5, field6, field7).Distinct();

    /// <summary>Selects 8 typed fields in declaration order.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8>> Select<T1, T2, T3, T4, T5, T6, T7, T8>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8) =>
        Bind(Sql.Select(field1, field2, field3, field4, field5, field6, field7, field8));

    /// <summary>Selects 8 typed fields with duplicate elimination.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8).Distinct();

    /// <summary>Selects 9 typed fields in declaration order.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9) =>
        Bind(Sql.Select(field1, field2, field3, field4, field5, field6, field7, field8, field9));

    /// <summary>Selects 9 typed fields with duplicate elimination.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8, field9).Distinct();

    /// <summary>Selects 10 typed fields in declaration order.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10) =>
        Bind(Sql.Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10));

    /// <summary>Selects 10 typed fields with duplicate elimination.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10).Distinct();

    /// <summary>Selects 11 typed fields in declaration order.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11) =>
        Bind(Sql.Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11));

    /// <summary>Selects 11 typed fields with duplicate elimination.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11).Distinct();

    /// <summary>Selects 12 typed fields in declaration order.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12) =>
        Bind(Sql.Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12));

    /// <summary>Selects 12 typed fields with duplicate elimination.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12).Distinct();

    /// <summary>Selects 13 typed fields in declaration order.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12, Field<T13> field13) =>
        Bind(Sql.Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12,
        field13));

    /// <summary>Selects 13 typed fields with duplicate elimination.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12, Field<T13> field13) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12,
        field13).Distinct();

    /// <summary>Selects 14 typed fields in declaration order.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12, Field<T13> field13, Field<T14> field14) =>
        Bind(Sql.Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12,
        field13, field14));

    /// <summary>Selects 14 typed fields with duplicate elimination.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12, Field<T13> field13, Field<T14> field14) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12,
        field13, field14).Distinct();

    /// <summary>Selects 15 typed fields in declaration order.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12, Field<T13> field13, Field<T14> field14, Field<T15> field15) =>
        Bind(Sql.Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12,
        field13, field14, field15));

    /// <summary>Selects 15 typed fields with duplicate elimination.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12, Field<T13> field13, Field<T14> field14, Field<T15> field15) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12,
        field13, field14, field15).Distinct();

    /// <summary>Selects 16 typed fields in declaration order.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12, Field<T13> field13, Field<T14> field14, Field<T15> field15,
        Field<T16> field16) =>
        Bind(Sql.Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12,
        field13, field14, field15, field16));

    /// <summary>Selects 16 typed fields with duplicate elimination.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12, Field<T13> field13, Field<T14> field14, Field<T15> field15,
        Field<T16> field16) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12,
        field13, field14, field15, field16).Distinct();

    /// <summary>Selects 17 typed fields in declaration order.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12, Field<T13> field13, Field<T14> field14, Field<T15> field15,
        Field<T16> field16, Field<T17> field17) =>
        Bind(Sql.Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12,
        field13, field14, field15, field16, field17));

    /// <summary>Selects 17 typed fields with duplicate elimination.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12, Field<T13> field13, Field<T14> field14, Field<T15> field15,
        Field<T16> field16, Field<T17> field17) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12,
        field13, field14, field15, field16, field17).Distinct();

    /// <summary>Selects 18 typed fields in declaration order.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12, Field<T13> field13, Field<T14> field14, Field<T15> field15,
        Field<T16> field16, Field<T17> field17, Field<T18> field18) =>
        Bind(Sql.Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12,
        field13, field14, field15, field16, field17, field18));

    /// <summary>Selects 18 typed fields with duplicate elimination.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12, Field<T13> field13, Field<T14> field14, Field<T15> field15,
        Field<T16> field16, Field<T17> field17, Field<T18> field18) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12,
        field13, field14, field15, field16, field17, field18).Distinct();

    /// <summary>Selects 19 typed fields in declaration order.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12, Field<T13> field13, Field<T14> field14, Field<T15> field15,
        Field<T16> field16, Field<T17> field17, Field<T18> field18, Field<T19> field19) =>
        Bind(Sql.Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12,
        field13, field14, field15, field16, field17, field18, field19));

    /// <summary>Selects 19 typed fields with duplicate elimination.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12, Field<T13> field13, Field<T14> field14, Field<T15> field15,
        Field<T16> field16, Field<T17> field17, Field<T18> field18, Field<T19> field19) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12,
        field13, field14, field15, field16, field17, field18, field19).Distinct();

    /// <summary>Selects 20 typed fields in declaration order.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12, Field<T13> field13, Field<T14> field14, Field<T15> field15,
        Field<T16> field16, Field<T17> field17, Field<T18> field18, Field<T19> field19, Field<T20> field20) =>
        Bind(Sql.Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12,
        field13, field14, field15, field16, field17, field18, field19, field20));

    /// <summary>Selects 20 typed fields with duplicate elimination.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12, Field<T13> field13, Field<T14> field14, Field<T15> field15,
        Field<T16> field16, Field<T17> field17, Field<T18> field18, Field<T19> field19, Field<T20> field20) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12,
        field13, field14, field15, field16, field17, field18, field19, field20).Distinct();

    /// <summary>Selects 21 typed fields in declaration order.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12, Field<T13> field13, Field<T14> field14, Field<T15> field15,
        Field<T16> field16, Field<T17> field17, Field<T18> field18, Field<T19> field19, Field<T20> field20,
        Field<T21> field21) =>
        Bind(Sql.Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12,
        field13, field14, field15, field16, field17, field18, field19, field20, field21));

    /// <summary>Selects 21 typed fields with duplicate elimination.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12, Field<T13> field13, Field<T14> field14, Field<T15> field15,
        Field<T16> field16, Field<T17> field17, Field<T18> field18, Field<T19> field19, Field<T20> field20,
        Field<T21> field21) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12,
        field13, field14, field15, field16, field17, field18, field19, field20, field21).Distinct();

    /// <summary>Selects 22 typed fields in declaration order.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> Select<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12, Field<T13> field13, Field<T14> field14, Field<T15> field15,
        Field<T16> field16, Field<T17> field17, Field<T18> field18, Field<T19> field19, Field<T20> field20,
        Field<T21> field21, Field<T22> field22) =>
        Bind(Sql.Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12,
        field13, field14, field15, field16, field17, field18, field19, field20, field21, field22));

    /// <summary>Selects 22 typed fields with duplicate elimination.</summary>
    public Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4, Field<T5> field5,
        Field<T6> field6, Field<T7> field7, Field<T8> field8, Field<T9> field9, Field<T10> field10,
        Field<T11> field11, Field<T12> field12, Field<T13> field13, Field<T14> field14, Field<T15> field15,
        Field<T16> field16, Field<T17> field17, Field<T18> field18, Field<T19> field19, Field<T20> field20,
        Field<T21> field21, Field<T22> field22) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12,
        field13, field14, field15, field16, field17, field18, field19, field20, field21, field22).Distinct();
}
