namespace Korda.Orm.MySql;

internal static class CatalogQueries
{
    internal const string Tables = """
        SELECT TABLE_CATALOG,TABLE_SCHEMA,TABLE_NAME,TABLE_TYPE,ENGINE
        FROM information_schema.TABLES
        WHERE TABLE_SCHEMA NOT IN ('mysql','information_schema','performance_schema','sys')
        ORDER BY TABLE_SCHEMA,TABLE_NAME
        """;

    internal const string Columns = """
        SELECT TABLE_CATALOG,TABLE_SCHEMA,TABLE_NAME,COLUMN_NAME,ORDINAL_POSITION,
               COLUMN_DEFAULT,IS_NULLABLE,DATA_TYPE,COLUMN_TYPE,
               CHARACTER_MAXIMUM_LENGTH,NUMERIC_PRECISION,NUMERIC_SCALE,
               DATETIME_PRECISION,CHARACTER_SET_NAME,COLLATION_NAME,
               EXTRA,GENERATION_EXPRESSION
        FROM information_schema.COLUMNS
        WHERE TABLE_SCHEMA NOT IN ('mysql','information_schema','performance_schema','sys')
        ORDER BY TABLE_SCHEMA,TABLE_NAME,ORDINAL_POSITION
        """;

    internal const string Keys = """
        SELECT tc.CONSTRAINT_CATALOG,tc.CONSTRAINT_SCHEMA,tc.TABLE_NAME,
               tc.CONSTRAINT_NAME,tc.CONSTRAINT_TYPE,kcu.ORDINAL_POSITION,
               kcu.COLUMN_NAME,kcu.REFERENCED_TABLE_SCHEMA,kcu.REFERENCED_TABLE_NAME,
               kcu.REFERENCED_COLUMN_NAME,kcu.POSITION_IN_UNIQUE_CONSTRAINT
        FROM information_schema.TABLE_CONSTRAINTS tc
        JOIN information_schema.KEY_COLUMN_USAGE kcu
          ON tc.CONSTRAINT_CATALOG=kcu.CONSTRAINT_CATALOG
         AND tc.CONSTRAINT_SCHEMA=kcu.CONSTRAINT_SCHEMA
         AND tc.TABLE_NAME=kcu.TABLE_NAME AND tc.CONSTRAINT_NAME=kcu.CONSTRAINT_NAME
        WHERE tc.CONSTRAINT_SCHEMA NOT IN ('mysql','information_schema','performance_schema','sys')
          AND tc.CONSTRAINT_TYPE IN ('PRIMARY KEY','UNIQUE','FOREIGN KEY')
        ORDER BY tc.CONSTRAINT_SCHEMA,tc.TABLE_NAME,tc.CONSTRAINT_NAME,kcu.ORDINAL_POSITION
        """;

    internal const string References = """
        SELECT CONSTRAINT_CATALOG,CONSTRAINT_SCHEMA,CONSTRAINT_NAME,TABLE_NAME,
               UNIQUE_CONSTRAINT_CATALOG,UNIQUE_CONSTRAINT_SCHEMA,UNIQUE_CONSTRAINT_NAME,
               REFERENCED_TABLE_NAME,MATCH_OPTION,UPDATE_RULE,DELETE_RULE
        FROM information_schema.REFERENTIAL_CONSTRAINTS
        WHERE CONSTRAINT_SCHEMA NOT IN ('mysql','information_schema','performance_schema','sys')
        ORDER BY CONSTRAINT_SCHEMA,TABLE_NAME,CONSTRAINT_NAME
        """;
}
