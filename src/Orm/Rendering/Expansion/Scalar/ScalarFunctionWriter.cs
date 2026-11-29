namespace Korda.Orm;

// Independent implementation of the profile grammar for the corresponding jOOQ
// QOM scalar accept methods at 3c58109e7ab69772de75e640852935ee7e284177.
internal static class ScalarFunctionWriter
{
    // The caller has already checked the selected profile's version and capabilities.
    // A missing grammar within an owned operation fails closed before visiting any operand.
    internal static bool TryWrite(FunctionNode node, ISqlWriter writer)
    {
        if (ScalarFunctions.Signature(node.Function) is not { } spec) return false;
        var args = node.Arguments;
        var family = writer.Profile.Family;
        if (args.Length < spec.MinimumArguments || args.Length > spec.Inputs.Length || node.Distinct)
            throw new KordaOrmException("KORM-QUERY-002", "ScalarFunction", "Invalid scalar function argument list.");
        bool postgres = family == DatabaseFamily.PostgreSql;
        bool sqlite = family == DatabaseFamily.Sqlite;
        bool mysql = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        void Sql(string token) => writer.Write(token);
        void Arg(int index) => writer.Visit(args[index], 0);
        void Call(string name)
        {
            Sql(name); Sql("(");
            for (int i = 0; i < args.Length; ++i)
            {
                if (i != 0) Sql(", ");
                Arg(i);
            }
            Sql(")");
        }
        void Binary(string op)
        {
            Sql("("); Arg(0); Sql(op); Arg(1); Sql(")");
        }
        void SignedBits(string op)
        {
            if (mysql) Sql("CAST(");
            Binary(op);
            if (mysql) Sql(" AS SIGNED)");
        }
        KordaOrmException Unimplemented() => new("KORM-DIALECT-001", node.Function.ToString(),
            "The scalar operation has no implemented grammar for this profile.") { Profile = writer.Profile };

        // SQLite's math extension is optional. The maintained baseline profile does
        // not guarantee it, even when the workstation's own SQLite happens to have it.
        if (sqlite && spec.Result == ScalarType.Float64) throw Unimplemented();

        switch (node.Function)
        {
            case FunctionId.Acos: Call("ACOS"); break;
            case FunctionId.Asin: Call("ASIN"); break;
            case FunctionId.Atan: Call("ATAN"); break;
            case FunctionId.Acosh when !mysql: Call("ACOSH"); break;
            case FunctionId.Asinh when !mysql: Call("ASINH"); break;
            case FunctionId.Atanh when !mysql: Call("ATANH"); break;
            case FunctionId.Cos: Call("COS"); break;
            case FunctionId.Cosh when !mysql: Call("COSH"); break;
            case FunctionId.Sin: Call("SIN"); break;
            case FunctionId.Sinh when !mysql: Call("SINH"); break;
            case FunctionId.Tan: Call("TAN"); break;
            case FunctionId.Tanh when !mysql: Call("TANH"); break;
            case FunctionId.Exp: Call("EXP"); break;
            case FunctionId.Ln: Call("LN"); break;
            case FunctionId.Log10: Call("LOG10"); break;
            case FunctionId.Sqrt: Call("SQRT"); break;
            case FunctionId.Power: Call("POWER"); break;
            case FunctionId.Atan2: Call("ATAN2"); break;
            case FunctionId.Ceil: Call("CEIL"); break;
            case FunctionId.Floor: Call("FLOOR"); break;
            case FunctionId.Pi: Call("PI"); break;
            case FunctionId.BitAnd: SignedBits(" & "); break;
            case FunctionId.BitOr: SignedBits(" | "); break;
            case FunctionId.BitXor when postgres: Binary(" # "); break;
            case FunctionId.BitXor when mysql: SignedBits(" ^ "); break;
            case FunctionId.BitXor when sqlite:
                foreach (var arg in args)
                    if (!SqlSemanticBuilder.Effects(arg).CanDuplicate) throw Unimplemented();
                Sql("("); Binary(" | "); Sql(" - "); Binary(" & "); Sql(")");
                break;
            case FunctionId.BitNot:
                if (mysql) Sql("CAST(");
                Sql("(~"); Arg(0); Sql(")");
                if (mysql) Sql(" AS SIGNED)");
                break;
            case FunctionId.Shl when postgres: Binary(" << "); break;
            case FunctionId.Shl:
                // Mask the low 32 bits, then sign extend the requested width. Avoid overflowing
                // SQLite's Int64 addition and MySQL's unsigned subtraction at the sign boundary.
                Sql("(");
                if (mysql) Sql("CAST(");
                Sql("((("); Binary(" << "); Sql(" & 4294967295) + 2147483648) & 4294967295)");
                if (mysql) Sql(" AS SIGNED)");
                Sql(" - 2147483648)");
                break;
            case FunctionId.Shr when mysql:
                Sql("CAST(FLOOR("); Arg(0); Sql(" / POWER(2, "); Arg(1); Sql(")) AS SIGNED)");
                break;
            case FunctionId.Shr: Binary(" >> "); break;
            case FunctionId.CharLength: Call(sqlite ? "LENGTH" : "CHAR_LENGTH"); break;
            case FunctionId.OctetLength: Call("OCTET_LENGTH"); break;
            case FunctionId.Substring:
            case FunctionId.Mid:
            case FunctionId.BinarySubstring:
                Call(sqlite ? "SUBSTR" : "SUBSTRING");
                break;
            case FunctionId.Replace:
                if (args.Length == 3) Call("REPLACE");
                else { Sql("REPLACE("); Arg(0); Sql(", "); Arg(1); Sql(", '')"); }
                break;
            case FunctionId.Trim: Call("TRIM"); break;
            case FunctionId.Ltrim: Call("LTRIM"); break;
            case FunctionId.Rtrim: Call("RTRIM"); break;
            case FunctionId.Reverse when !sqlite: Call("REVERSE"); break;
            case FunctionId.BinaryLength:
            case FunctionId.BinaryOctetLength: Call(sqlite ? "LENGTH" : "OCTET_LENGTH"); break;
            case FunctionId.BinaryBitLength:
                if (sqlite) { Sql("("); Call("LENGTH"); Sql(" * 8)"); }
                else Call("BIT_LENGTH");
                break;
            case FunctionId.BinaryConcat when sqlite:
                Sql("CAST("); Binary(" || "); Sql(" AS BLOB)"); break;
            case FunctionId.BinaryConcat when postgres: Binary(" || "); break;
            case FunctionId.BinaryConcat: Call("CONCAT"); break;
            case FunctionId.BinaryMd5 when postgres:
                Sql("DECODE("); Call("MD5"); Sql(", 'hex')"); break;
            case FunctionId.BinaryMd5 when mysql:
                Sql("UNHEX("); Call("MD5"); Sql(")"); break;
            case FunctionId.DateAdd:
            case FunctionId.DateSub:
                bool add = node.Function == FunctionId.DateAdd;
                if (postgres) Binary(add ? " + " : " - ");
                else if (sqlite)
                {
                    Sql("DATE("); Arg(0); Sql(add ? ", (" : ", (-("); Arg(1);
                    Sql(add ? " || ' days'))" : ") || ' days'))");
                }
                else { Sql(add ? "DATE_ADD(" : "DATE_SUB("); Arg(0); Sql(", INTERVAL "); Arg(1); Sql(" DAY)"); }
                break;
            case FunctionId.Year:
            case FunctionId.Month:
            case FunctionId.Day:
                var unit = node.Function switch { FunctionId.Year => "YEAR", FunctionId.Month => "MONTH", _ => "DAY" };
                if (sqlite)
                {
                    Sql(node.Function switch { FunctionId.Year => "CAST(STRFTIME('%Y', ", FunctionId.Month => "CAST(STRFTIME('%m', ", _ => "CAST(STRFTIME('%d', " });
                    Arg(0); Sql(") AS INTEGER)");
                }
                else { Sql("CAST(EXTRACT("); Sql(unit); Sql(" FROM "); Arg(0); Sql(mysql ? ") AS SIGNED)" : ") AS INTEGER)"); }
                break;
            case FunctionId.CurrentDate: Sql("CURRENT_DATE"); break;
            case FunctionId.CurrentCatalog: Sql(sqlite ? "''" : postgres ? "CURRENT_DATABASE()" : "DATABASE()"); break;
            case FunctionId.CurrentSchema: Sql(sqlite ? "''" : postgres ? "CURRENT_SCHEMA" : "DATABASE()"); break;
            case FunctionId.CurrentUser: Sql(sqlite ? "''" : postgres ? "CURRENT_USER" : "CURRENT_USER()"); break;
            case FunctionId.Uuid when postgres: Sql("GEN_RANDOM_UUID()"); break;
            case FunctionId.Uuid when mysql: Sql("UUID()"); break;
            case FunctionId.Uuid when sqlite:
                Sql("(WITH u(v) AS MATERIALIZED (SELECT LOWER(HEX(RANDOMBLOB(16)))) SELECT "); UuidText(); Sql(" FROM u)");
                break;
            case FunctionId.UuidToBin when family == DatabaseFamily.MySql: Call("UUID_TO_BIN"); break;
            case FunctionId.UuidToBin:
                Sql(postgres ? "DECODE(REPLACE(CAST(" : "UNHEX(REPLACE(CAST("); Arg(0);
                Sql(postgres ? " AS TEXT), '-', ''), 'hex')" : sqlite ? " AS TEXT), '-', ''))" : " AS CHAR), '-', ''))");
                break;
            case FunctionId.BinToUuid when postgres:
                Sql("CAST(ENCODE("); Arg(0); Sql(", 'hex') AS UUID)"); break;
            case FunctionId.BinToUuid when family == DatabaseFamily.MySql: Call("BIN_TO_UUID"); break;
            case FunctionId.BinToUuid when sqlite:
                Sql("(WITH u(v) AS MATERIALIZED (SELECT LOWER(HEX("); Arg(0);
                Sql("))) SELECT CASE WHEN LENGTH(v) = 32 THEN "); UuidText(); Sql(" END FROM u)");
                break;
            default: throw Unimplemented();
        }
        return true;

        void UuidText() =>
            Sql("SUBSTR(v, 1, 8) || '-' || SUBSTR(v, 9, 4) || '-' || SUBSTR(v, 13, 4) || '-' || SUBSTR(v, 17, 4) || '-' || SUBSTR(v, 21, 12)");
    }
}
