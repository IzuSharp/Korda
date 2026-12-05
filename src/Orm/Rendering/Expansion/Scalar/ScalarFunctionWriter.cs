namespace Korda.Orm;

// Independent implementation of the profile grammar for the corresponding jOOQ
// QOM scalar accept methods at 3c58109e7ab69772de75e640852935ee7e284177.
internal static class ScalarFunctionWriter
{
    // The caller has already checked the selected profile's version and capabilities.
    // A missing grammar within an owned operation fails closed before visiting any operand.
    internal static bool TryWrite(FunctionNode node, ISqlWriter writer)
    {
        if (node.Function == FunctionId.Length)
        {
            if (node.Distinct || node.Arguments is not [var value] || node.ResultType.Id != SqlTypes.Int64.Descriptor.Id ||
                SqlSemanticBuilder.RelationalFieldType(value)?.Id != SqlTypes.Text.Descriptor.Id)
                throw new KordaOrmException("KORM-QUERY-002", "Text.Length", "Expected one text operand and a signed 64-bit result.");
            var (prefix, suffix) = writer.Profile.Family switch
            {
                DatabaseFamily.Sqlite => ("LENGTH(", ")"),
                DatabaseFamily.PostgreSql => ("CAST(CHAR_LENGTH(", ") AS BIGINT)"),
                DatabaseFamily.MySql or DatabaseFamily.MariaDb => ("CAST(CHAR_LENGTH(", ") AS SIGNED)"),
                _ => throw ExpansionSelect.Unsupported(writer.Profile, "text.length64.profile", "Function.Length")
            };
            writer.Write(prefix);
            writer.Visit(value, 0);
            writer.Write(suffix);
            return true;
        }
        if (node.Function is FunctionId.Extract or FunctionId.ExtractLarge)
        {
            TemporalExtractWriter.Write(node, writer);
            return true;
        }
        if (TemporalPartWriter.TryWrite(node, writer)) return true;
        if (ScalarFunctions.Signature(node.Function) is not { } spec) return false;
        var args = node.Arguments;
        var family = writer.Profile.Family;
        if (args.Length < spec.MinimumArguments || !spec.Variadic && args.Length > spec.Inputs.Length || node.Distinct)
            throw new KordaOrmException("KORM-QUERY-002", "ScalarFunction", "Invalid scalar function argument list.");
        bool postgres = family == DatabaseFamily.PostgreSql;
        bool sqlite = family == DatabaseFamily.Sqlite;
        bool mysql = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        void Sql(string token) => writer.Write(token);
        void Arg(int index) => WriteArgument(node, writer, index);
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
        KordaOrmException Unimplemented(string? path = null) =>
            ExpansionSelect.Unsupported(writer.Profile, node.Function.ToString(), path ?? "Function." + node.Function);

        if (PortableScalarWriter.TryWrite(node, writer)) return true;

        if (SqliteMathWriter.TryWrite(node, writer)) return true;

        if (TemporalScalarWriter.TryWrite(node, writer)) return true;

        string? limitation = node.Function switch
        {
            FunctionId.Md5 or FunctionId.BinaryMd5 when sqlite => "sqlite.digest.md5-unavailable",
            FunctionId.RegexpReplaceAll or FunctionId.RegexpReplaceFirst when sqlite => "sqlite.regex.replacement-unavailable",
            FunctionId.RegexpReplaceFirst when family == DatabaseFamily.MariaDb => "mariadb.regex.replacement-occurrence-unavailable",
            FunctionId.Trunc when sqlite && node.ResultType.Id.Value == "float64" => "sqlite.numeric-trunc.decimal-places",
            _ => null
        };
        if (limitation is not null) throw ExpansionSelect.Unsupported(writer.Profile, limitation, "Function." + node.Function);

        // Text-protocol and prepared parameters can infer DECIMAL or BIGINT for the
        // same Float64 expression. Preserve the operation's rounding and expose its declared wire type.
        bool doubleResult = mysql && node.ResultType.Id == SqlTypes.Float64.Descriptor.Id && node.Function is
            FunctionId.Abs or FunctionId.Ceil or FunctionId.Floor or FunctionId.Minus or FunctionId.Neg or FunctionId.Round or FunctionId.Trunc or
            FunctionId.Pi or FunctionId.Tau;
        if (doubleResult) Sql("CAST(");
        switch (node.Function)
        {
            case FunctionId.VendorAesDecrypt or FunctionId.VendorAesEncrypt when mysql:
                if (!writer.Profile.Settings.TryGetValue("block_encryption_mode", out var mode) || mode != "aes-128-ecb")
                    throw Unimplemented("Profile.Settings.block_encryption_mode");
                Call(node.Function == FunctionId.VendorAesEncrypt ? "AES_ENCRYPT" : "AES_DECRYPT"); break;
            case FunctionId.VendorCompress or FunctionId.VendorUncompress or FunctionId.VendorUncompressedLength when mysql:
                if (!writer.Profile.Settings.TryGetValue("have_compress", out var compression) || compression != "YES")
                    throw Unimplemented("Profile.Settings.have_compress");
                Call(node.Function switch { FunctionId.VendorCompress => "COMPRESS", FunctionId.VendorUncompress => "UNCOMPRESS", _ => "UNCOMPRESSED_LENGTH" }); break;
            case FunctionId.VendorDesDecrypt or FunctionId.VendorDesEncrypt when family == DatabaseFamily.MariaDb:
                Call(node.Function == FunctionId.VendorDesDecrypt ? "DES_DECRYPT" : "DES_ENCRYPT"); break;
            case FunctionId.VendorDecode or FunctionId.VendorEncode when family == DatabaseFamily.MariaDb:
                Call(node.Function == FunctionId.VendorDecode ? "DECODE" : "ENCODE"); break;
            case FunctionId.VendorPassword when family == DatabaseFamily.MariaDb:
                if (!writer.Profile.Settings.TryGetValue("old_passwords", out var oldPasswords) || oldPasswords != "0")
                    throw Unimplemented("Profile.Settings.old_passwords");
                if (node.ResultType.Id == SqlTypes.Binary.Descriptor.Id) Sql("CAST(");
                Call("PASSWORD");
                if (node.ResultType.Id == SqlTypes.Binary.Descriptor.Id) Sql(" AS BINARY)");
                break;
            case FunctionId.VendorSha1 or FunctionId.VendorSha2 when mysql:
                if (node.ResultType.Id == SqlTypes.Binary.Descriptor.Id) Sql("CAST(");
                Call(node.Function == FunctionId.VendorSha1 ? "SHA1" : "SHA2");
                if (node.ResultType.Id == SqlTypes.Binary.Descriptor.Id) Sql(" AS BINARY)");
                break;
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
            case FunctionId.Abs: Call("ABS"); break;
            case FunctionId.Minus:
            case FunctionId.Neg: Sql("(-"); Arg(0); Sql(")"); break;
            case FunctionId.E: Sql(family == DatabaseFamily.PostgreSql ? "EXP(CAST(1 AS double precision))" : "EXP(1.0)"); break;
            case FunctionId.Tau: Sql("(2.0 * PI())"); break;
            case FunctionId.Rand: Sql(postgres ? "RANDOM()" : "RAND()"); break;
            case FunctionId.Sign when postgres:
                // PostgreSQL SIGN returns double precision for a double operand. The Fluent result is Int32.
                Sql("CAST("); Call("SIGN"); Sql(" AS INTEGER)"); break;
            case FunctionId.Sign: Call("SIGN"); break;
            case FunctionId.Deg: Call("DEGREES"); break;
            case FunctionId.Rad: Call("RADIANS"); break;
            case FunctionId.Cot: Call("COT"); break;
            case FunctionId.Acot: Sql("((PI() / 2.0) - ATAN("); Arg(0); Sql("))"); break;
            case FunctionId.Cbrt when postgres: Call("CBRT"); break;
            case FunctionId.Coth when postgres: Sql("(1.0 / TANH("); Arg(0); Sql("))"); break;
            case FunctionId.Acoth when postgres: Sql("ATANH(1.0 / "); Arg(0); Sql(")"); break;
            case FunctionId.Root: Sql("POWER("); Arg(0); Sql(", (1.0 / "); Arg(1); Sql("))"); break;
            case FunctionId.Log: Sql("(LN("); Arg(0); Sql(") / LN("); Arg(1); Sql("))"); break;
            case FunctionId.Square when sqlite:
                Materialized("a * a"); break;
            case FunctionId.Square: Sql("POWER("); Arg(0); Sql(", 2)"); break;
            case FunctionId.Round when postgres && args.Length == 2:
                Sql("CAST(ROUND(CAST("); Arg(0); Sql(" AS NUMERIC), "); Arg(1); Sql(") AS DOUBLE PRECISION)"); break;
            case FunctionId.Round: Call("ROUND"); break;
            case FunctionId.Trunc when postgres:
                if (args.Length == 1) Call("TRUNC");
                else { Sql("CAST(TRUNC(CAST("); Arg(0); Sql(" AS NUMERIC), "); Arg(1); Sql(") AS DOUBLE PRECISION)"); }
                break;
            case FunctionId.Trunc when mysql:
                Sql("TRUNCATE("); Arg(0); Sql(", "); if (args.Length == 2) Arg(1); else Sql("0"); Sql(")"); break;
            case FunctionId.WidthBucket when postgres: Call("WIDTH_BUCKET"); break;
            case FunctionId.BitNand:
            case FunctionId.BitNor:
            case FunctionId.BitXNor:
                if (node.Function == FunctionId.BitXNor && sqlite) { Materialized("~((a | b) - (a & b))"); break; }
                if (mysql) Sql("CAST(");
                Sql("(~"); Binary(node.Function switch { FunctionId.BitNand => " & ", FunctionId.BitNor => " | ", _ => postgres ? " # " : " ^ " });
                Sql(")"); if (mysql) Sql(" AS SIGNED)"); break;
            case FunctionId.BitGet:
                if (mysql) Sql("CAST(");
                Sql("(("); Arg(0); Sql(" >> "); Arg(1); Sql(") & 1)");
                if (mysql) Sql(" AS SIGNED)");
                break;
            case FunctionId.BitSet when sqlite:
                var setBit = SignedInt32("a | (1 << b)");
                var clearBit = SignedInt32("a & ~(1 << b)");
                Materialized(args.Length == 2 ? setBit : "CASE c WHEN 0 THEN " + clearBit + " WHEN 1 THEN " + setBit + " END"); break;
            case FunctionId.BitSet when postgres:
                if (args.Length == 2) { Sql("("); Arg(0); Sql(" | (1 << "); Arg(1); Sql("))"); }
                else
                {
                    RequireRepeat(0, 1);
                    Sql("(CASE "); Arg(2); Sql(" WHEN 0 THEN ("); Arg(0); Sql(" & ~(1 << "); Arg(1);
                    Sql(")) WHEN 1 THEN ("); Arg(0); Sql(" | (1 << "); Arg(1); Sql(")) END)");
                }
                break;
            case FunctionId.BitCount when postgres:
                Sql("CAST(BIT_COUNT(CAST("); Arg(0); Sql(" AS BIT(32))) AS INTEGER)"); break;
            case FunctionId.BitCount when mysql:
                Sql("CAST(BIT_COUNT("); Arg(0); Sql(" & 4294967295) AS SIGNED)"); break;
            case FunctionId.BitCount when sqlite:
                Sql("(WITH RECURSIVE bits(n, total) AS (SELECT ("); Arg(0);
                Sql(" & 4294967295), 0 UNION ALL SELECT (n & (n - 1)), total + 1 FROM bits WHERE n > 0) SELECT total FROM bits WHERE n = 0)"); break;
            case FunctionId.Ascii when !sqlite: Call("ASCII"); break;
            case FunctionId.BitLength when sqlite: Sql("("); Call("OCTET_LENGTH"); Sql(" * 8)"); break;
            case FunctionId.BitLength: Call("BIT_LENGTH"); break;
            case FunctionId.Chr when mysql:
                // Without a character set CHAR has a binary wire type on both MySQL-family drivers.
                Sql("CHAR("); Arg(0); Sql(" USING utf8mb4)"); break;
            case FunctionId.Chr: Call(postgres ? "CHR" : "CHAR"); break;
            case FunctionId.Space when mysql: Call("SPACE"); break;
            case FunctionId.Space when postgres: Sql("REPEAT(' ', "); Arg(0); Sql(")"); break;
            case FunctionId.Left when !sqlite: Call("LEFT"); break;
            case FunctionId.Right when !sqlite: Call("RIGHT"); break;
            case FunctionId.Repeat when !sqlite: Call("REPEAT"); break;
            case FunctionId.Lower: Call("LOWER"); break;
            case FunctionId.Upper: Call("UPPER"); break;
            case FunctionId.Md5 when !sqlite: Call("MD5"); break;
            case FunctionId.ConcatWs when sqlite:
                // SQLite 3.45's native CONCAT_WS skips empty strings as well as NULL.
                Sql("(WITH ws_sep(s) AS MATERIALIZED (SELECT "); Arg(0);
                Sql("), ws_values(i, v) AS MATERIALIZED (VALUES ");
                for (int i = 1; i < args.Length; i++)
                {
                    if (i != 1) Sql(", ");
                    Sql("("); Sql(i.ToString(System.Globalization.CultureInfo.InvariantCulture)); Sql(", "); Arg(i); Sql(")");
                }
                Sql(") SELECT CASE WHEN s IS NULL THEN NULL ELSE COALESCE(GROUP_CONCAT(v, s ORDER BY i), '') END FROM ws_sep CROSS JOIN ws_values)");
                break;
            case FunctionId.ConcatWs: Call("CONCAT_WS"); break;
            case FunctionId.Concat when args.IsEmpty: Sql("NULL"); break;
            case FunctionId.Concat when args.Length == 1: Arg(0); break;
            case FunctionId.Concat when mysql: Call("CONCAT"); break;
            case FunctionId.Concat:
                Sql("(");
                for (int i = 0; i < args.Length; i++)
                {
                    if (i != 0) Sql(" || ");
                    Arg(i);
                }
                Sql(")"); break;
            case FunctionId.SplitPart when postgres: Call("SPLIT_PART"); break;
            case FunctionId.SubstringIndex when mysql: Call("SUBSTRING_INDEX"); break;
            case FunctionId.Translate when postgres: Call("TRANSLATE"); break;
            case FunctionId.Lpad when !sqlite:
            case FunctionId.Rpad when !sqlite:
                Sql(node.Function == FunctionId.Lpad ? "LPAD(" : "RPAD(");
                Arg(0); Sql(", "); Arg(1); Sql(", "); if (args.Length == 3) Arg(2); else Sql("' '"); Sql(")"); break;
            case FunctionId.RegexpReplaceAll when postgres:
                Sql("REGEXP_REPLACE("); Arg(0); Sql(", "); Arg(1); Sql(", "); Arg(2); Sql(", 'g')"); break;
            case FunctionId.RegexpReplaceAll when mysql: Call("REGEXP_REPLACE"); break;
            case FunctionId.RegexpReplaceFirst when postgres: Call("REGEXP_REPLACE"); break;
            case FunctionId.RegexpReplaceFirst when family == DatabaseFamily.MySql:
                Sql("REGEXP_REPLACE("); Arg(0); Sql(", "); Arg(1); Sql(", "); Arg(2); Sql(", 1, 1)"); break;
            case FunctionId.ToHex when postgres: Call("TO_HEX"); break;
            case FunctionId.Position:
            case FunctionId.BinaryPosition:
                if (mysql)
                {
                    Sql("LOCATE("); Arg(1); Sql(", "); Arg(0); if (args.Length == 3) { Sql(", "); Arg(2); } Sql(")");
                }
                else if (sqlite && args.Length == 3)
                    Materialized("CASE INSTR(SUBSTR(a, c), b) WHEN 0 THEN 0 ELSE INSTR(SUBSTR(a, c), b) + c - 1 END");
                else if (sqlite) Call("INSTR");
                else if (args.Length == 2) { Sql("POSITION("); Arg(1); Sql(" IN "); Arg(0); Sql(")"); }
                else
                {
                    RequireRepeat(0, 1, 2);
                    void Locate() { Sql("POSITION("); Arg(1); Sql(" IN SUBSTRING("); Arg(0); Sql(", "); Arg(2); Sql("))"); }
                    Sql("(CASE "); Locate(); Sql(" WHEN 0 THEN 0 ELSE "); Locate(); Sql(" + "); Arg(2); Sql(" - 1 END)");
                }
                break;
            case FunctionId.BinaryLtrim when postgres: Call("LTRIM"); break;
            case FunctionId.BinaryRtrim when postgres: Call("RTRIM"); break;
            case FunctionId.BinaryTrim when postgres: Call("BTRIM"); break;
            case FunctionId.BinaryLtrim when sqlite:
            case FunctionId.BinaryRtrim when sqlite:
            case FunctionId.BinaryTrim when sqlite:
                // Work on single-byte substrings. SQLite's text TRIM cannot preserve arbitrary bytes.
                Sql("(WITH RECURSIVE v(a, b) AS MATERIALIZED (SELECT "); Arg(0); Sql(", "); Arg(1); Sql("), ");
                Sql("l(i) AS (SELECT 1");
                if (node.Function != FunctionId.BinaryRtrim)
                    Sql(" UNION ALL SELECT i + 1 FROM l, v WHERE i <= LENGTH(a) AND INSTR(b, SUBSTR(a, i, 1)) > 0");
                Sql("), r(j) AS (SELECT LENGTH(a) FROM v");
                if (node.Function != FunctionId.BinaryLtrim)
                    Sql(" UNION ALL SELECT j - 1 FROM r, v WHERE j > 0 AND INSTR(b, SUBSTR(a, j, 1)) > 0");
                Sql(") SELECT CASE WHEN b IS NULL THEN NULL ELSE SUBSTR(a, (SELECT MAX(i) FROM l), ");
                Sql("MAX(0, (SELECT MIN(j) FROM r) - (SELECT MAX(i) FROM l) + 1)) END FROM v)");
                break;
            case FunctionId.Overlay:
            case FunctionId.BinaryOverlay:
                if (postgres)
                {
                    Sql("OVERLAY("); Arg(0); Sql(" PLACING "); Arg(1); Sql(" FROM "); Arg(2);
                    if (args.Length == 4) { Sql(" FOR "); Arg(3); } Sql(")");
                }
                else if (sqlite)
                {
                    string suffix = "SUBSTR(a, c + " + (args.Length == 4 ? "d" : "LENGTH(b)") + ")";
                    var concat = "SUBSTR(a, 1, c - 1) || b || " + suffix;
                    Materialized(node.Function == FunctionId.BinaryOverlay ? "CAST(" + concat + " AS BLOB)" : concat);
                }
                else
                {
                    if (args.Length == 3) RequireRepeat(1);
                    Sql("INSERT("); Arg(0); Sql(", "); Arg(2); Sql(", ");
                    if (args.Length == 4) Arg(3);
                    else { Sql(node.Function == FunctionId.BinaryOverlay ? "OCTET_LENGTH(" : "CHAR_LENGTH("); Arg(1); Sql(")"); }
                    Sql(", "); Arg(1); Sql(")");
                }
                break;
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
            case FunctionId.Digits when sqlite:
                Materialized("CASE WHEN a IS NOT NULL THEN PRINTF('%010d', ABS(a)) END"); break;
            case FunctionId.Digits:
                Sql("LPAD(CAST(ABS(CAST("); Arg(0);
                Sql(postgres ? " AS BIGINT)) AS TEXT), 10, '0')" : " AS SIGNED)) AS CHAR), 10, '0')"); break;
            case FunctionId.Trim or FunctionId.Ltrim or FunctionId.Rtrim when args.Length == 2 && mysql:
                Sql(node.Function switch { FunctionId.Trim => "TRIM(BOTH ", FunctionId.Ltrim => "TRIM(LEADING ", _ => "TRIM(TRAILING " });
                Arg(1); Sql(" FROM "); Arg(0); Sql(")"); break;
            case FunctionId.Trim when postgres && args.Length == 2: Call("BTRIM"); break;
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
            case FunctionId.LocalDateAdd:
            case FunctionId.DateSub:
            case FunctionId.LocalDateSub:
                bool add = node.Function is FunctionId.DateAdd or FunctionId.LocalDateAdd;
                if (postgres) Binary(add ? " + " : " - ");
                else if (sqlite)
                {
                    Sql("DATE("); Arg(0); Sql(add ? ", (" : ", (-("); Arg(1);
                    Sql(add ? " || ' days'))" : ") || ' days'))");
                }
                else
                {
                    Sql(add ? "CAST(DATE_ADD(" : "CAST(DATE_SUB("); Arg(0); Sql(", INTERVAL "); Arg(1); Sql(" DAY) AS DATE)");
                }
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
            case FunctionId.CurrentCatalog: Sql(sqlite ? "''" : postgres ? "CAST(CURRENT_DATABASE() AS text)" : "DATABASE()"); break;
            case FunctionId.CurrentSchema: Sql(sqlite ? "''" : postgres ? "CAST(CURRENT_SCHEMA AS text)" : "DATABASE()"); break;
            case FunctionId.CurrentUser: Sql(sqlite ? "''" : postgres ? "CAST(CURRENT_USER AS text)" : "CURRENT_USER()"); break;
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
        if (doubleResult) Sql(" AS DOUBLE)");
        return true;

        static string SignedInt32(string expression) =>
            "(((((" + expression + ") & 4294967295) + 2147483648) & 4294967295) - 2147483648)";

        void RequireRepeat(params int[] indices)
        {
            if (indices.Any(i => !SqlSemanticBuilder.Effects(args[i]).CanDuplicate)) throw Unimplemented();
        }

        void Materialized(string expression)
        {
            // Evaluate each SQL child once even if the emulation uses its value several times.
            Sql("(WITH scalar_args("); Sql(args.Length switch { 1 => "a", 2 => "a, b", 3 => "a, b, c", 4 => "a, b, c, d",
                _ => throw Unimplemented() }); Sql(") AS MATERIALIZED (SELECT ");
            for (int i = 0; i < args.Length; ++i) { if (i > 0) Sql(", "); Arg(i); }
            Sql(") SELECT "); Sql(expression); Sql(" FROM scalar_args)");
        }

        void UuidText() =>
            Sql("SUBSTR(v, 1, 8) || '-' || SUBSTR(v, 9, 4) || '-' || SUBSTR(v, 13, 4) || '-' || SUBSTR(v, 17, 4) || '-' || SUBSTR(v, 21, 12)");
    }
    internal static void WriteArgument(FunctionNode node, ISqlWriter writer, int index)
    {
        var argument = node.Arguments[index];
        // An untyped NULL (including a NULL driver parameter) can make MySQL return
        // binary metadata for a character expression. Leave actual column collations intact.
        bool characterInput = index == 0 && argument is (ParameterNode or LiteralNode { Value: TypedLiteral.NullValue }) &&
            writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb &&
            (node.Function is FunctionId.Replace or FunctionId.Substring or FunctionId.Mid or
                FunctionId.Left or FunctionId.Right or FunctionId.Lower or FunctionId.Upper or
                FunctionId.Trim or FunctionId.Ltrim or FunctionId.Rtrim or FunctionId.Repeat or FunctionId.Reverse ||
             writer.Profile.Family == DatabaseFamily.MySql && node.Function is
                (FunctionId.Overlay or FunctionId.Lpad or FunctionId.Rpad or FunctionId.SplitPart or FunctionId.SubstringIndex));
        if (characterInput) writer.Write("CONVERT(");
        writer.Visit(argument, 0);
        if (characterInput) writer.Write(" USING utf8mb4)");
    }

}
