package korda.oracle;

import java.util.*;
import org.jooq.*;
import org.jooq.conf.*;
import org.jooq.impl.DSL;
import org.jooq.tools.json.JSONValue;

/** Renders only the closed, typed constructions in this corpus, using the OSS dialect families. */
public final class OracleMain {
    static final class Boundary extends RuntimeException {
        Boundary(String reason) {
            super(reason);
        }
    }

    record Slot(String logicalId, int elementIndex, boolean nullable) {}
    final Map<Param<?>, Slot> slots = new IdentityHashMap<>();
    final DSLContext dsl;

    OracleMain(String profile) {
        var dialect = switch (profile) {
            case "postgres-18" -> SQLDialect.POSTGRES;
            case "sqlite-3.45" -> SQLDialect.SQLITE;
            case "mysql-8.4" -> SQLDialect.MYSQL;
            case "mariadb-11.8" -> SQLDialect.MARIADB;
            default -> throw new IllegalArgumentException("Unknown profile");
        };
        var settings = new Settings()
                           .withRenderKeywordCase(RenderKeywordCase.UPPER)
                           .withRenderQuotedNames(RenderQuotedNames.ALWAYS)
                           .withRenderOptionalAsKeywordForFieldAliases(RenderOptionalKeyword.ON)
                           .withRenderOptionalAsKeywordForTableAliases(RenderOptionalKeyword.ON)
                           .withParamType(ParamType.INDEXED);
        dsl = DSL.using(dialect, settings);
    }

    <T> Param<T> bind(String id, int element, DataType<T> type, T value, boolean nullable) {
        Param<T> param = DSL.val(value, type.nullable(nullable));
        slots.put(param, new Slot(id, element, nullable));
        return param;
    }

    Map<String, Object> render(String id, String key, String profile) {
        String expectedKey = id.equals("ORACLE-NULL-01") ? "users-age-is-null-id"
            : id.startsWith("ORACLE-")                   ? id.substring(7).toLowerCase(Locale.ROOT)
                                                         : "";
        if (!expectedKey.equals(key))
            throw new IllegalArgumentException("Mismatched case construction");
        var result = new LinkedHashMap<String, Object>();
        result.put("case", id);
        result.put("profile", profile);
        result.put("construction", key);
        try {
            QueryPart query = key.startsWith("extra-") ? new FamilyCases(this).extra(key.substring(6))
                : key.startsWith("family-")            ? new FamilyCases(this).query(key.substring(7))
                                                       : new FirstCases(this).query(key);
            List<Object> observed = new ArrayList<>();
            List<Map<String, Object>> layout = new ArrayList<>();
            var listener = VisitListener.onVisitStart(visit -> {
                if (!(visit.queryPart() instanceof Param<?> param) || param.isInline()
                    || visit.context().paramType() == ParamType.INLINED)
                    return;
                var slot = slots.get(param);
                String type = switch (param.getDataType().getTypeName().toLowerCase(Locale.ROOT)) {
                    case "bigint" -> "int64";
                    case "integer", "int" -> "int32";
                    case "varchar" -> "text";
                    case "boolean" -> "boolean";
                    default -> param.getDataType().getTypeName();
                };
                var row = new LinkedHashMap<String, Object>();
                row.put("logicalId", slot == null ? "upstream-" + layout.size() : slot.logicalId());
                row.put("ordinal", layout.size());
                row.put("elementIndex", slot == null ? -1 : slot.elementIndex());
                row.put("nullable", slot == null ? param.getDataType().nullable() : slot.nullable());
                row.put("sqlType", type);
                layout.add(row);
                observed.add(param.getValue());
            });
            String sql = DSL.using(dsl.configuration().deriveAppending(listener)).render(query);
            if (!observed.equals(dsl.extractBindValues(query)))
                throw new IllegalStateException(
                    "Rendered bind traversal disagrees with jOOQ's ordered bind values");
            result.put("status", "rendered");
            result.put("sql", sql);
            result.put("bindings", layout);
        } catch (org.jooq.exception.DataAccessException ex) {
            if (!(key.equals("window-04") || key.equals("extra-qualify"))
                || !ex.getMessage().contains("Settings.transformQualify required")
                || !ex.getMessage().contains("commercial only"))
                throw ex;
            result.put("status", "boundary");
            result.put(
                "reason", "The pinned OSS renderer rejected Settings.transformQualify as commercial-only.");
        } catch (Boundary b) {
            result.put("status", "boundary");
            result.put("reason", b.getMessage());
        }
        return result;
    }

    @SuppressWarnings("removal") // The locked jOOQ release provides this JSON writer.
    public static void main(String[] args) {
        if (args.length != 3)
            throw new IllegalArgumentException("Expected case ID, construction and profile");
        var runner = new OracleMain(args[2]);
        System.out.println(JSONValue.toJSONString(runner.render(args[0], args[1], args[2])));
    }
}
