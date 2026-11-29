namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Declares a common table expression using its projected names.</summary>
    public static WithAsStep With(string name) =>
        new(EmptyWith(false), Sql.Name(name), []);

    /// <summary>Declares a common table expression with ordered column aliases.</summary>
    public static WithAsStep With(string name, params string[] aliases) =>
        new(EmptyWith(false), Sql.Name(name), aliases);

    /// <summary>Declares a common table expression with ordered column aliases.</summary>
    public static WithAsStep With(string name, IEnumerable<string> aliases) =>
        new(EmptyWith(false), Sql.Name(name), aliases.ToArray());

    /// <summary>Declares a common table expression with 1 column alias.</summary>
    public static WithAsStep1 With(string name, string column1) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1));

    /// <summary>Declares a common table expression with 2 column aliases.</summary>
    public static WithAsStep2 With(string name, string column1, string column2) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1, column2));

    /// <summary>Declares a common table expression with 3 column aliases.</summary>
    public static WithAsStep3 With(string name, string column1, string column2, string column3) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1, column2, column3));

    /// <summary>Declares a common table expression with 4 column aliases.</summary>
    public static WithAsStep4 With(string name, string column1, string column2, string column3, string column4) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1, column2, column3, column4));

    /// <summary>Declares a common table expression with 5 column aliases.</summary>
    public static WithAsStep5 With(string name, string column1, string column2, string column3, string column4, string column5) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1, column2, column3, column4, column5));

    /// <summary>Declares a common table expression with 6 column aliases.</summary>
    public static WithAsStep6 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6));

    /// <summary>Declares a common table expression with 7 column aliases.</summary>
    public static WithAsStep7 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7));

    /// <summary>Declares a common table expression with 8 column aliases.</summary>
    public static WithAsStep8 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8));

    /// <summary>Declares a common table expression with 9 column aliases.</summary>
    public static WithAsStep9 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9));

    /// <summary>Declares a common table expression with 10 column aliases.</summary>
    public static WithAsStep10 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10));

    /// <summary>Declares a common table expression with 11 column aliases.</summary>
    public static WithAsStep11 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11));

    /// <summary>Declares a common table expression with 12 column aliases.</summary>
    public static WithAsStep12 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12));

    /// <summary>Declares a common table expression with 13 column aliases.</summary>
    public static WithAsStep13 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13));

    /// <summary>Declares a common table expression with 14 column aliases.</summary>
    public static WithAsStep14 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14));

    /// <summary>Declares a common table expression with 15 column aliases.</summary>
    public static WithAsStep15 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15));

    /// <summary>Declares a common table expression with 16 column aliases.</summary>
    public static WithAsStep16 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15, string column16) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16));

    /// <summary>Declares a common table expression with 17 column aliases.</summary>
    public static WithAsStep17 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15, string column16, string column17) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17));

    /// <summary>Declares a common table expression with 18 column aliases.</summary>
    public static WithAsStep18 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15, string column16, string column17,
        string column18) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18));

    /// <summary>Declares a common table expression with 19 column aliases.</summary>
    public static WithAsStep19 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15, string column16, string column17,
        string column18, string column19) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19));

    /// <summary>Declares a common table expression with 20 column aliases.</summary>
    public static WithAsStep20 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15, string column16, string column17,
        string column18, string column19, string column20) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19,
        column20));

    /// <summary>Declares a common table expression with 21 column aliases.</summary>
    public static WithAsStep21 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15, string column16, string column17,
        string column18, string column19, string column20, string column21) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19,
        column20, column21));

    /// <summary>Declares a common table expression with 22 column aliases.</summary>
    public static WithAsStep22 With(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15, string column16, string column17,
        string column18, string column19, string column20, string column21, string column22) =>
        new(EmptyWith(false), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19,
        column20, column21, column22));

    /// <summary>Declares a common table expression using its projected names.</summary>
    public static WithAsStep With(SqlName name) =>
        new(EmptyWith(false), name, []);

    /// <summary>Declares a common table expression with ordered column aliases.</summary>
    public static WithAsStep With(SqlName name, params SqlName[] aliases) =>
        new(EmptyWith(false), name, aliases.Select(NameOperations.Segment).ToArray());

    /// <summary>Declares a common table expression with ordered column aliases.</summary>
    public static WithAsStep With(SqlName name, IEnumerable<SqlName> aliases) =>
        new(EmptyWith(false), name, aliases.Select(NameOperations.Segment).ToArray());

    /// <summary>Declares a common table expression with 1 column alias.</summary>
    public static WithAsStep1 With(SqlName name, SqlName column1) =>
        new(EmptyWith(false), name.Fields(column1));

    /// <summary>Declares a common table expression with 2 column aliases.</summary>
    public static WithAsStep2 With(SqlName name, SqlName column1, SqlName column2) =>
        new(EmptyWith(false), name.Fields(column1, column2));

    /// <summary>Declares a common table expression with 3 column aliases.</summary>
    public static WithAsStep3 With(SqlName name, SqlName column1, SqlName column2, SqlName column3) =>
        new(EmptyWith(false), name.Fields(column1, column2, column3));

    /// <summary>Declares a common table expression with 4 column aliases.</summary>
    public static WithAsStep4 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4) =>
        new(EmptyWith(false), name.Fields(column1, column2, column3, column4));

    /// <summary>Declares a common table expression with 5 column aliases.</summary>
    public static WithAsStep5 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5) =>
        new(EmptyWith(false), name.Fields(column1, column2, column3, column4, column5));

    /// <summary>Declares a common table expression with 6 column aliases.</summary>
    public static WithAsStep6 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6) =>
        new(EmptyWith(false), name.Fields(column1, column2, column3, column4, column5, column6));

    /// <summary>Declares a common table expression with 7 column aliases.</summary>
    public static WithAsStep7 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7) =>
        new(EmptyWith(false), name.Fields(column1, column2, column3, column4, column5, column6, column7));

    /// <summary>Declares a common table expression with 8 column aliases.</summary>
    public static WithAsStep8 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8) =>
        new(EmptyWith(false), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8));

    /// <summary>Declares a common table expression with 9 column aliases.</summary>
    public static WithAsStep9 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9) =>
        new(EmptyWith(false), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9));

    /// <summary>Declares a common table expression with 10 column aliases.</summary>
    public static WithAsStep10 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10) =>
        new(EmptyWith(false), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10));

    /// <summary>Declares a common table expression with 11 column aliases.</summary>
    public static WithAsStep11 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11) =>
        new(EmptyWith(false), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11));

    /// <summary>Declares a common table expression with 12 column aliases.</summary>
    public static WithAsStep12 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12) =>
        new(EmptyWith(false), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12));

    /// <summary>Declares a common table expression with 13 column aliases.</summary>
    public static WithAsStep13 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13) =>
        new(EmptyWith(false), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13));

    /// <summary>Declares a common table expression with 14 column aliases.</summary>
    public static WithAsStep14 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14) =>
        new(EmptyWith(false), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14));

    /// <summary>Declares a common table expression with 15 column aliases.</summary>
    public static WithAsStep15 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15) =>
        new(EmptyWith(false), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15));

    /// <summary>Declares a common table expression with 16 column aliases.</summary>
    public static WithAsStep16 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15, SqlName column16) =>
        new(EmptyWith(false), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16));

    /// <summary>Declares a common table expression with 17 column aliases.</summary>
    public static WithAsStep17 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15, SqlName column16,
        SqlName column17) =>
        new(EmptyWith(false), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17));

    /// <summary>Declares a common table expression with 18 column aliases.</summary>
    public static WithAsStep18 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15, SqlName column16,
        SqlName column17, SqlName column18) =>
        new(EmptyWith(false), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18));

    /// <summary>Declares a common table expression with 19 column aliases.</summary>
    public static WithAsStep19 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15, SqlName column16,
        SqlName column17, SqlName column18, SqlName column19) =>
        new(EmptyWith(false), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19));

    /// <summary>Declares a common table expression with 20 column aliases.</summary>
    public static WithAsStep20 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15, SqlName column16,
        SqlName column17, SqlName column18, SqlName column19, SqlName column20) =>
        new(EmptyWith(false), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19,
        column20));

    /// <summary>Declares a common table expression with 21 column aliases.</summary>
    public static WithAsStep21 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15, SqlName column16,
        SqlName column17, SqlName column18, SqlName column19, SqlName column20, SqlName column21) =>
        new(EmptyWith(false), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19,
        column20, column21));

    /// <summary>Declares a common table expression with 22 column aliases.</summary>
    public static WithAsStep22 With(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15, SqlName column16,
        SqlName column17, SqlName column18, SqlName column19, SqlName column20, SqlName column21,
        SqlName column22) =>
        new(EmptyWith(false), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19,
        column20, column21, column22));

    /// <summary>Declares a common table expression using its projected names.</summary>
    public static WithAsStep WithRecursive(string name) =>
        new(EmptyWith(true), Sql.Name(name), []);

    /// <summary>Declares a common table expression with ordered column aliases.</summary>
    public static WithAsStep WithRecursive(string name, params string[] aliases) =>
        new(EmptyWith(true), Sql.Name(name), aliases);

    /// <summary>Declares a common table expression with ordered column aliases.</summary>
    public static WithAsStep WithRecursive(string name, IEnumerable<string> aliases) =>
        new(EmptyWith(true), Sql.Name(name), aliases.ToArray());

    /// <summary>Declares a common table expression with 1 column alias.</summary>
    public static WithAsStep1 WithRecursive(string name, string column1) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1));

    /// <summary>Declares a common table expression with 2 column aliases.</summary>
    public static WithAsStep2 WithRecursive(string name, string column1, string column2) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1, column2));

    /// <summary>Declares a common table expression with 3 column aliases.</summary>
    public static WithAsStep3 WithRecursive(string name, string column1, string column2, string column3) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1, column2, column3));

    /// <summary>Declares a common table expression with 4 column aliases.</summary>
    public static WithAsStep4 WithRecursive(string name, string column1, string column2, string column3, string column4) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1, column2, column3, column4));

    /// <summary>Declares a common table expression with 5 column aliases.</summary>
    public static WithAsStep5 WithRecursive(string name, string column1, string column2, string column3, string column4, string column5) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1, column2, column3, column4, column5));

    /// <summary>Declares a common table expression with 6 column aliases.</summary>
    public static WithAsStep6 WithRecursive(string name, string column1, string column2, string column3, string column4, string column5,
        string column6) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6));

    /// <summary>Declares a common table expression with 7 column aliases.</summary>
    public static WithAsStep7 WithRecursive(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7));

    /// <summary>Declares a common table expression with 8 column aliases.</summary>
    public static WithAsStep8 WithRecursive(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8));

    /// <summary>Declares a common table expression with 9 column aliases.</summary>
    public static WithAsStep9 WithRecursive(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9));

    /// <summary>Declares a common table expression with 10 column aliases.</summary>
    public static WithAsStep10 WithRecursive(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10));

    /// <summary>Declares a common table expression with 11 column aliases.</summary>
    public static WithAsStep11 WithRecursive(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11));

    /// <summary>Declares a common table expression with 12 column aliases.</summary>
    public static WithAsStep12 WithRecursive(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12));

    /// <summary>Declares a common table expression with 13 column aliases.</summary>
    public static WithAsStep13 WithRecursive(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13));

    /// <summary>Declares a common table expression with 14 column aliases.</summary>
    public static WithAsStep14 WithRecursive(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14));

    /// <summary>Declares a common table expression with 15 column aliases.</summary>
    public static WithAsStep15 WithRecursive(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15));

    /// <summary>Declares a common table expression with 16 column aliases.</summary>
    public static WithAsStep16 WithRecursive(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15, string column16) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16));

    /// <summary>Declares a common table expression with 17 column aliases.</summary>
    public static WithAsStep17 WithRecursive(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15, string column16, string column17) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17));

    /// <summary>Declares a common table expression with 18 column aliases.</summary>
    public static WithAsStep18 WithRecursive(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15, string column16, string column17,
        string column18) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18));

    /// <summary>Declares a common table expression with 19 column aliases.</summary>
    public static WithAsStep19 WithRecursive(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15, string column16, string column17,
        string column18, string column19) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19));

    /// <summary>Declares a common table expression with 20 column aliases.</summary>
    public static WithAsStep20 WithRecursive(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15, string column16, string column17,
        string column18, string column19, string column20) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19,
        column20));

    /// <summary>Declares a common table expression with 21 column aliases.</summary>
    public static WithAsStep21 WithRecursive(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15, string column16, string column17,
        string column18, string column19, string column20, string column21) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19,
        column20, column21));

    /// <summary>Declares a common table expression with 22 column aliases.</summary>
    public static WithAsStep22 WithRecursive(string name, string column1, string column2, string column3, string column4, string column5,
        string column6, string column7, string column8, string column9, string column10, string column11,
        string column12, string column13, string column14, string column15, string column16, string column17,
        string column18, string column19, string column20, string column21, string column22) =>
        new(EmptyWith(true), Sql.Name(name).Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19,
        column20, column21, column22));

    /// <summary>Declares a common table expression using its projected names.</summary>
    public static WithAsStep WithRecursive(SqlName name) =>
        new(EmptyWith(true), name, []);

    /// <summary>Declares a common table expression with ordered column aliases.</summary>
    public static WithAsStep WithRecursive(SqlName name, params SqlName[] aliases) =>
        new(EmptyWith(true), name, aliases.Select(NameOperations.Segment).ToArray());

    /// <summary>Declares a common table expression with ordered column aliases.</summary>
    public static WithAsStep WithRecursive(SqlName name, IEnumerable<SqlName> aliases) =>
        new(EmptyWith(true), name, aliases.Select(NameOperations.Segment).ToArray());

    /// <summary>Declares a common table expression with 1 column alias.</summary>
    public static WithAsStep1 WithRecursive(SqlName name, SqlName column1) =>
        new(EmptyWith(true), name.Fields(column1));

    /// <summary>Declares a common table expression with 2 column aliases.</summary>
    public static WithAsStep2 WithRecursive(SqlName name, SqlName column1, SqlName column2) =>
        new(EmptyWith(true), name.Fields(column1, column2));

    /// <summary>Declares a common table expression with 3 column aliases.</summary>
    public static WithAsStep3 WithRecursive(SqlName name, SqlName column1, SqlName column2, SqlName column3) =>
        new(EmptyWith(true), name.Fields(column1, column2, column3));

    /// <summary>Declares a common table expression with 4 column aliases.</summary>
    public static WithAsStep4 WithRecursive(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4) =>
        new(EmptyWith(true), name.Fields(column1, column2, column3, column4));

    /// <summary>Declares a common table expression with 5 column aliases.</summary>
    public static WithAsStep5 WithRecursive(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5) =>
        new(EmptyWith(true), name.Fields(column1, column2, column3, column4, column5));

    /// <summary>Declares a common table expression with 6 column aliases.</summary>
    public static WithAsStep6 WithRecursive(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6) =>
        new(EmptyWith(true), name.Fields(column1, column2, column3, column4, column5, column6));

    /// <summary>Declares a common table expression with 7 column aliases.</summary>
    public static WithAsStep7 WithRecursive(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7) =>
        new(EmptyWith(true), name.Fields(column1, column2, column3, column4, column5, column6, column7));

    /// <summary>Declares a common table expression with 8 column aliases.</summary>
    public static WithAsStep8 WithRecursive(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8) =>
        new(EmptyWith(true), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8));

    /// <summary>Declares a common table expression with 9 column aliases.</summary>
    public static WithAsStep9 WithRecursive(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9) =>
        new(EmptyWith(true), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9));

    /// <summary>Declares a common table expression with 10 column aliases.</summary>
    public static WithAsStep10 WithRecursive(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10) =>
        new(EmptyWith(true), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10));

    /// <summary>Declares a common table expression with 11 column aliases.</summary>
    public static WithAsStep11 WithRecursive(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11) =>
        new(EmptyWith(true), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11));

    /// <summary>Declares a common table expression with 12 column aliases.</summary>
    public static WithAsStep12 WithRecursive(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12) =>
        new(EmptyWith(true), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12));

    /// <summary>Declares a common table expression with 13 column aliases.</summary>
    public static WithAsStep13 WithRecursive(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13) =>
        new(EmptyWith(true), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13));

    /// <summary>Declares a common table expression with 14 column aliases.</summary>
    public static WithAsStep14 WithRecursive(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14) =>
        new(EmptyWith(true), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14));

    /// <summary>Declares a common table expression with 15 column aliases.</summary>
    public static WithAsStep15 WithRecursive(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15) =>
        new(EmptyWith(true), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15));

    /// <summary>Declares a common table expression with 16 column aliases.</summary>
    public static WithAsStep16 WithRecursive(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15, SqlName column16) =>
        new(EmptyWith(true), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16));

    /// <summary>Declares a common table expression with 17 column aliases.</summary>
    public static WithAsStep17 WithRecursive(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15, SqlName column16,
        SqlName column17) =>
        new(EmptyWith(true), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17));

    /// <summary>Declares a common table expression with 18 column aliases.</summary>
    public static WithAsStep18 WithRecursive(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15, SqlName column16,
        SqlName column17, SqlName column18) =>
        new(EmptyWith(true), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18));

    /// <summary>Declares a common table expression with 19 column aliases.</summary>
    public static WithAsStep19 WithRecursive(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15, SqlName column16,
        SqlName column17, SqlName column18, SqlName column19) =>
        new(EmptyWith(true), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19));

    /// <summary>Declares a common table expression with 20 column aliases.</summary>
    public static WithAsStep20 WithRecursive(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15, SqlName column16,
        SqlName column17, SqlName column18, SqlName column19, SqlName column20) =>
        new(EmptyWith(true), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19,
        column20));

    /// <summary>Declares a common table expression with 21 column aliases.</summary>
    public static WithAsStep21 WithRecursive(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15, SqlName column16,
        SqlName column17, SqlName column18, SqlName column19, SqlName column20, SqlName column21) =>
        new(EmptyWith(true), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19,
        column20, column21));

    /// <summary>Declares a common table expression with 22 column aliases.</summary>
    public static WithAsStep22 WithRecursive(SqlName name, SqlName column1, SqlName column2, SqlName column3, SqlName column4, SqlName column5,
        SqlName column6, SqlName column7, SqlName column8, SqlName column9, SqlName column10, SqlName column11,
        SqlName column12, SqlName column13, SqlName column14, SqlName column15, SqlName column16,
        SqlName column17, SqlName column18, SqlName column19, SqlName column20, SqlName column21,
        SqlName column22) =>
        new(EmptyWith(true), name.Fields(column1, column2, column3, column4, column5, column6, column7, column8, column9, column10,
        column11, column12, column13, column14, column15, column16, column17, column18, column19,
        column20, column21, column22));
}
