package korda.oracle;

import static org.jooq.impl.DSL.*;
import static org.jooq.impl.SQLDataType.*;

import java.math.BigDecimal;
import java.util.ArrayList;
import java.util.List;
import org.jooq.*;

class FirstCases {
    final OracleMain oracle;
    final DSLContext db;
    static final Table<?> users = table(name("users"));
    static final Table<?> departments = table(name("departments"));
    static final Table<?> u = users.as("u"), v = users.as("v"), d = departments.as("d");
    static final Field<Long> uid = col("u", "id", BIGINT), vid = col("v", "id", BIGINT);
    static final Field<Long> dept = col("u", "dept_id", BIGINT), did = col("d", "id", BIGINT);
    static final Field<Integer> age = col("u", "age", INTEGER);
    static final Field<String> uname = col("u", "name", VARCHAR);
    static final Field<Long> idColumn = field(name("id"), BIGINT);
    static final Field<Integer> ageColumn = field(name("age"), INTEGER);
    static final Field<String> nameColumn = field(name("name"), VARCHAR);

    FirstCases(OracleMain oracle) {
        this.oracle = oracle;
        this.db = oracle.dsl;
    }

    static <T> Field<T> col(String table, String name, DataType<T> type) {
        return field(name(table, name), type);
    }

    Select<?> ids(Condition where) {
        return db.select(uid.as("Id")).from(u).where(where).orderBy(uid.asc());
    }

    Select<?> scalar(Field<?> value) {
        return db.select(value.as("Value"));
    }

    QueryPart truth(String key) {
        int n = Integer.parseInt(key.substring(6)) - 1;
        Condition[] values = {trueCondition(), falseCondition(), nullCondition()};
        if (n < 0 || n >= 21)
            throw new IllegalArgumentException("Unknown truth case");
        if (n >= 18)
            return scalar(values[n - 18].not());
        return scalar(n < 9 ? values[n / 3].and(values[n % 3]) : values[(n - 9) / 3].or(values[(n - 9) % 3]));
    }

    QueryPart membership(int count, boolean negated) {
        Long[] input = negated ? new Long[] {1L, null}
            : count == 3       ? new Long[] {1L, 3L, 5L}
            : count == 1       ? new Long[] {2L}
                               : new Long[] {};
        List<Field<Long>> params = new ArrayList<>();
        for (int i = 0; i < input.length; i++) params.add(oracle.bind("ids", i, BIGINT, input[i], negated));
        Field<?>[] list = params.toArray(Field<?>[] ::new);
        return ids(negated ? uid.notIn(list) : uid.in(list));
    }

    QueryPart recursive() {
        var n = field(name("n"), INTEGER);
        var cte = name("numbers").fields("n").as(select(inline(1)).unionAll(
            select(n.plus(inline(1))).from(table(name("numbers"))).where(n.lt(inline(3)))));
        return db.withRecursive(cte).select(n.as("Value")).from(cte).orderBy(n.asc());
    }

    QueryPart query(String key) {
        if (key.matches("truth-(0[1-9]|1[0-9]|2[01])"))
            return truth(key);
        Field<Integer> nil = inline((Integer) null, INTEGER);
        Field<Integer> one = inline(1), two = inline(2);
        var nullRow = row(nil, one);
        return switch (key) {
            case "users-age-is-null-id" -> ids(age.isNull());
            case "null-02" -> ids(age.eq(oracle.bind("age", -1, INTEGER, null, true)));
            case "null-03" -> scalar(nullRow.isNull());
            case "null-04" -> scalar(nullRow.isNotNull());
            case "list-01" -> membership(0, false);
            case "list-02" -> membership(1, false);
            case "list-03" -> membership(3, false);
            case "list-04" -> membership(2, true);
            case "scope-01" ->
                db.select(uid.as("LeftId"), vid.as("RightId"))
                    .from(u)
                    .join(v)
                    .on(dept.eq(col("v", "dept_id", BIGINT)))
                    .where(uid.lt(vid))
                    .orderBy(uid.asc(), vid.asc());
            case "scope-02" -> db.select(vid.as("Id")).from(u);
            case "scope-03" -> db.select(uid.as("Id")).from(u).crossJoin(select(uid).asTable("s"));
            case "scope-04" -> ids(exists(select(inline(1)).from(d).where(did.eq(dept))));
            case "set-01" -> db.select(one.as("Value")).union(select(two).except(select(one)));
            case "set-02" ->
                db.select(idColumn.as("Value"))
                    .from(users)
                    .orderBy(idColumn.asc())
                    .limit(one)
                    .unionAll(select(inline(2L).as("Value")))
                    .orderBy(field(name("Value"), BIGINT).asc())
                    .limit(two);
            case "set-03" -> db.select(one.as("Value")).unionAll(select(one.as("Value")));
            case "set-04" ->
                throw new OracleMain.Boundary(
                    "The typed jOOQ union rejects unequal degrees at Java compile time.");
            case "cte-01" -> recursive();
            case "cte-02" -> {
                var c = name("self").fields("n").as(
                    select(field(name("self", "n"), INTEGER)).from(table(name("self"))));
                yield db.with(c).selectFrom(c);
            }
            case "cte-03" -> {
                var a = name("a").fields("n").as(select(field(name("b", "n"), INTEGER)).from(table(name("b"))));
                var b = name("b").fields("n").as(select(one));
                yield db.with(a, b).selectFrom(a);
            }
            case "window-01" ->
                db.select(uid.as("Id"), rowNumber().over(partitionBy(dept).orderBy(uid.asc())).as("Value"))
                    .from(u)
                    .orderBy(uid.asc());
            case "window-02" ->
                db.select(uid.as("Id"),
                      count().over(orderBy(uid.asc()).rowsBetweenPreceding(1).andCurrentRow()).as("Value"))
                    .from(u)
                    .orderBy(uid.asc());
            case "window-03" ->
                db.select(count().over(orderBy(uid, age).rangeBetweenPreceding(1).andCurrentRow()).as("Value"))
                    .from(u);
            case "window-04" -> db.select(uid.as("Id")).from(u).qualify(rand().gt(inline(BigDecimal.ZERO)));
            case "dml-01" ->
                db.insertInto(departments)
                    .columns(idColumn, nameColumn)
                    .values(oracle.bind("id1", -1, BIGINT, 6L, false),
                        oracle.bind("name1", -1, VARCHAR, "Legal", false))
                    .values(oracle.bind("id2", -1, BIGINT, 7L, false),
                        oracle.bind("name2", -1, VARCHAR, "HR", false));
            case "dml-02" -> db.rollback();
            case "dml-03", "dml-04" ->
                db.update(users)
                    .set(ageColumn, inline(33))
                    .where(idColumn.eq(inline(1L)))
                    .returningResult(idColumn.as("Id"));
            case "dml-05" ->
                db.update(users).set(ageColumn, one).set(ageColumn, two).where(idColumn.eq(inline(1L)));
            case "agg-01" -> db.select(count().as("Value")).from(u).where(uid.lt(inline(0L)));
            case "agg-02" -> db.select(sum(age).as("Value")).from(u).where(uid.lt(inline(0L)));
            case "agg-03" -> db.select(sum(age).as("Value")).from(u);
            case "agg-04" -> db.select(avg(age.cast(DECIMAL(18, 2))).as("Value")).from(u);
            case "types-01" -> scalar(inline((Long) null, BIGINT).cast(BIGINT));
            case "types-02" ->
                db.select(inline(org.jooq.JSONB.valueOf("null")).isNull().as("JsonIsSqlNull"),
                    inline((JSONB) null, JSONB).isNull().as("SqlIsNull"));
            case "types-03" -> scalar(array(one, two, nil));
            case "types-04" -> {
                var empty = function(name("int4range"), OTHER, one, one);
                var unbounded = function(name("int4range"), OTHER, nil, inline(5));
                yield db.select(function(name("isempty"), BOOLEAN, empty).as("Empty"),
                    function(name("lower_inf"), BOOLEAN, unbounded).as("LowerInfinite"));
            }
            case "types-05" -> scalar(inline(new BigDecimal("1e29")).cast(DECIMAL(38, 0)));
            case "nested-01" ->
                db.select(when(did.isNull(), inline((org.jooq.JSONB) null, JSONB))
                              .otherwise(jsonbArray(col("d", "name", VARCHAR)))
                              .as("Child"))
                    .from(u)
                    .leftJoin(d)
                    .on(dept.eq(did))
                    .where(uid.eq(inline(5L)));
            case "nested-02" ->
                db.select(when(uid.isNull(), inline((org.jooq.JSONB) null, JSONB))
                              .otherwise(jsonbArray(age))
                              .as("Child"))
                    .from(u)
                    .where(uid.eq(inline(3L)));
            case "nested-03", "nested-04", "nested-05" -> {
                long dep = key.equals("nested-03") ? 1 : key.equals("nested-04") ? 2 : 99;
                var children = select(uid).from(u).where(dept.eq(inline(dep)));
                yield db.select(
                    (key.equals("nested-03") ? multiset(children.orderBy(uid.asc())) : multiset(children))
                        .as("Children"));
            }
            case "nested-06" -> db.select(jsonArrayAgg(uname).orderBy(uid.asc()).as("Children")).from(u);
            case "param-01" -> {
                var slot = oracle.bind("id", -1, BIGINT, 2L, false);
                yield ids(uid.eq(slot).or(uid.eq(slot)));
            }
            case "param-02" ->
                ids(uid.eq(oracle.bind("first", -1, BIGINT, 1L, false))
                        .or(uid.eq(oracle.bind("second", -1, BIGINT, 3L, false))));
            case "param-03" -> ids(uname.eq(oracle.bind("name", -1, VARCHAR, "O'Reilly", false)));
            case "param-04" -> {
                var slot = oracle.bind("value", -1, BIGINT, 4L, false);
                yield scalar(when(slot.cast(BIGINT).isNull(), inline(0L)).otherwise(slot));
            }
            default -> throw new IllegalArgumentException("Unknown construction " + key);
        };
    }
}
