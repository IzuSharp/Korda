package korda.oracle;

import static org.jooq.impl.DSL.*;
import static org.jooq.impl.SQLDataType.*;

import java.math.BigDecimal;
import java.time.LocalDate;
import org.jooq.*;

/** One source-backed construction per operation family, including explicit non-rendering boundaries. */
final class FamilyCases extends FirstCases {
    static final Table<?> book = table(name("book")), author = table(name("author"));
    static final Field<Long> bid = field(name("id"), BIGINT), aid = col("author", "id", BIGINT);
    static final Field<Long> owner = field(name("author_id"), BIGINT);
    static final Field<Integer> price = field(name("price"), INTEGER);

    FamilyCases(OracleMain runner) {
        super(runner);
    }

    @Override
    QueryPart query(String family) {
        var one = inline(1);
        var two = inline(2);
        var nil = inline((Integer) null, INTEGER);
        var array = array(one, two, nil);
        return switch (family) {
            case "a00" ->
                throw new OracleMain.Boundary(
                    "The model-container fixture observes copying and multiplicity before rendering.");
            case "a01" -> db.select(one.as("order"));
            case "a02" -> {
                var slot = oracle.bind("v", -1, BIGINT, 7L, false);
                yield db.select(slot.as("A"), slot.as("B"));
            }
            case "a03" -> scalar(inline("12").cast(INTEGER));
            case "a04" -> scalar(trueCondition().and(nullCondition()));
            case "a05" -> scalar(two.in(one, nil));
            case "a06" -> scalar(inline("abc").like(inline("a%")));
            case "a07" -> scalar(coalesce(nil, inline(7)));
            case "e00" -> db.select(count().filterWhere(price.ge(inline(10))).as("Value")).from(book);
            case "e01" -> scalar(abs(inline(-3)));
            case "e02" -> scalar(bitAnd(inline(6), inline(3)));
            case "e03" -> scalar(upper(inline("MiXeD")));
            case "e04" -> scalar(binaryOctetLength(inline(new byte[] {0, (byte) 255})));
            case "e05" -> scalar(extract(inline(LocalDate.of(2024, 2, 29)), DatePart.YEAR));
            case "e06" -> scalar(currentUser().isNotNull());
            case "e07" -> db.select(countDistinct(owner).as("Value")).from(book);
            case "e08" ->
                db.select(
                      percentileDisc(inline(new BigDecimal("0.5"))).withinGroupOrderBy(price.asc()).as("Value"))
                    .from(book);
            case "e09" -> db.select(boolAnd(price.gt(inline(0))).as("Value")).from(book);
            case "e10" ->
                db.select(bid.as("Id"), rowNumber().over(orderBy(bid.asc())).as("Value"))
                    .from(book)
                    .orderBy(bid.asc());
            case "e11" -> scalar(cardinality(array));
            case "e12" -> scalar(arrayMap(array, item -> item.add(one)));
            case "e13" ->
                scalar(jsonbGetAttribute(inline(org.jooq.JSONB.valueOf("{\"k\":null}")), inline("k")).isNull());
            case "e14" -> scalar(xmlserializeContent(xmlelement(name("x"), inline("a")), VARCHAR));
            case "e15" -> scalar(function(name("pg_catalog", "length"), INTEGER, inline("abc")));
            case "n01" -> scalar(row(one, two).eq(row(one, two)));
            case "n02" -> {
                var relation =
                    jsonTable(inline(org.jooq.JSON.valueOf("[{\"id\":1},{\"id\":2}]")), inline("$[*]"))
                        .column("id", INTEGER)
                        .path("$.id")
                        .column("ord")
                        .forOrdinality()
                        .as("t");
                var ord = col("t", "ord", BIGINT);
                yield db.select(col("t", "id", INTEGER).as("Id"), ord.as("Ordinal"))
                    .from(relation)
                    .orderBy(ord.asc());
            }
            case "n03" -> {
                var relation = xmltable(inline("/r/i"))
                                   .passing(inline(org.jooq.XML.valueOf("<r><i>1</i><i>2</i></r>")))
                                   .column("id", INTEGER)
                                   .path(".")
                                   .as("t");
                var id = col("t", "id", INTEGER);
                yield db.select(id.as("Id")).from(relation).orderBy(id.asc());
            }
            case "n04" -> scalar(sequence(name("oracle_seq"), BIGINT).nextval());
            case "n05" -> {
                var range = function(name("int4range"), OTHER, one, inline(5), inline("[)"));
                // The OSS core jar has no PostgreSQL extension range operator; operands remain typed
                // QueryParts.
                yield scalar(condition("{0} @> {1}", range, inline(4)));
            }
            case "q01" ->
                db.select(bid.as("Id"), owner.as("AuthorId"))
                    .distinctOn(owner)
                    .from(book)
                    .orderBy(owner.asc(), price.desc(), bid.asc());
            case "q02" ->
                db.select(col("a", "id", BIGINT).as("Id"))
                    .from(author.as("a"))
                    .leftSemiJoin(book.as("b"))
                    .on(col("b", "author_id", BIGINT).eq(col("a", "id", BIGINT)))
                    .orderBy(col("a", "id", BIGINT).asc());
            case "q03" -> {
                var n = col("s", "n", INTEGER);
                yield db.select(n.as("Value"))
                    .from(generateSeries(one, inline(3)).as("s", "n"))
                    .orderBy(n.asc());
            }
            case "q04" -> scalar(two.eq(any(select(price).from(book))));
            case "q05" -> recursive();
            case "q06" ->
                db.select(owner.as("AuthorId"), count().as("Count")).from(book).groupBy(rollup(owner));
            case "q07" ->
                db.select(bid.as("Id"),
                      sum(price)
                          .over(orderBy(bid.asc()).rowsBetweenUnboundedPreceding().andCurrentRow())
                          .as("Value"))
                    .from(book)
                    .orderBy(bid.asc());
            case "q08" -> super.query("set-03");
            case "q09" ->
                db.select(bid.as("Id")).from(book).orderBy(bid.asc()).seekAfter(inline(11L)).limit(one);
            case "q10" -> db.select(bid.as("Id")).from(book).orderBy(bid.asc()).forUpdate().noWait();
            case "m01" -> db.insertInto(departments, idColumn, nameColumn).values(inline(6L), inline("Legal"));
            case "m02" -> db.update(users).set(ageColumn, inline(33)).where(idColumn.eq(inline(1L)));
            case "m03" -> db.deleteFrom(users).where(idColumn.eq(inline(5L)));
            case "m04" -> {
                var target = table(name("merge_target")).as("b");
                var source =
                    values(row(inline(11), inline(15)), row(inline(13), inline(5))).as("s", "id", "price");
                var targetId = col("b", "id", INTEGER);
                var sourceId = col("s", "id", INTEGER);
                var targetPrice = col("b", "price", INTEGER);
                var sourcePrice = col("s", "price", INTEGER);
                yield db.mergeInto(target)
                    .using(source)
                    .on(targetId.eq(sourceId))
                    .whenMatchedThenUpdate()
                    .set(targetPrice, sourcePrice)
                    .whenNotMatchedThenInsert(targetId, targetPrice)
                    .values(sourceId, sourcePrice);
            }
            case "m05" -> super.query("dml-03");
            case "m06" ->
                db.queries(db.insertInto(departments, idColumn, nameColumn).values(inline(6L), inline("Legal")),
                    db.deleteFrom(departments).where(idColumn.eq(inline(6L))));
            case "d01" ->
                db.createTable(name("oracle_item"))
                    .column("id", BIGINT)
                    .column("note", VARCHAR(40))
                    .primaryKey(name("id"));
            case "d02" -> db.createSchema(name("oracle_namespace"));
            case "d03" ->
                db.createDomain(name("oracle_positive"))
                    .as(INTEGER)
                    .constraints(check(field(sql("{0}", keyword("value")), INTEGER).gt(inline(0))));
            case "d04" -> db.createIndex(name("oracle_book_author")).on(book, owner);
            case "d05" ->
                db.createView(name("oracle_expensive")).as(select(bid).from(book).where(price.ge(inline(10))));
            case "d06" ->
                db.createSequence(sequence(name("oracle_new_seq"), INTEGER))
                    .startWith(inline((Number) 5))
                    .incrementBy(inline((Number) 1));
            case "d07" ->
                db.createTable(name("oracle_checked"))
                    .column("id", INTEGER)
                    .constraint(check(field(name("id"), INTEGER).gt(inline(0))));
            case "d08" -> db.commentOnTable(book).is("reader's notes");
            case "d09" -> db.grant(privilege("select")).on(book).toPublic();
            case "r01" ->
                throw new OracleMain.Boundary("Routine parameter metadata has no standalone SQL statement.");
            case "r02" -> db.rollback();
            case "r03" ->
                throw new OracleMain.Boundary(
                    "The selected procedural family is outside the reviewed OSS grammar.");
            case "x01" ->
                db.select(
                    field("'?'", VARCHAR).as("Literal"), oracle.bind("v", -1, BIGINT, 7L, false).as("Value"));
            case "x02" ->
                throw new OracleMain.Boundary("Execution services are outside the independent SQL renderer.");
            case "x03" ->
                throw new OracleMain.Boundary("Parser/translation belongs to the optional parser packet.");
            case "x04" ->
                throw new OracleMain.Boundary("Schema acquisition needs a catalogue or live database.");
            case "x05" ->
                throw new OracleMain.Boundary(
                    "The reviewed OSS source lacks the selected MATCH_RECOGNIZE grammar.");
            default -> throw new IllegalArgumentException("Unknown family " + family);
        };
    }

    QueryPart extra(String key) {
        var one = inline(1);
        var nil = inline((Integer) null, INTEGER);
        var two = inline(2);
        var empty = select(price).from(book).where(price.gt(inline(99)));
        return switch (key) {
            case "qualify" ->
                db.selectDistinct(bid.as("Id"), owner.as("AuthorId"))
                    .from(book)
                    .qualify(rowNumber().over(partitionBy(owner).orderBy(price.desc(), bid.asc())).eq(one))
                    .orderBy(owner.asc(), bid.asc())
                    .limit(inline(2));
            case "anti" ->
                db.select(col("a", "id", BIGINT).as("Id"))
                    .from(author.as("a"))
                    .leftAntiJoin(book.as("b"))
                    .on(col("b", "author_id", BIGINT).eq(col("a", "id", BIGINT)))
                    .orderBy(col("a", "id", BIGINT).asc());
            case "filter-sum", "filter-empty" -> {
                var filtered = key.equals("filter-empty") ? price.gt(inline(99)) : price.ge(inline(10));
                yield db
                    .select(
                        count().filterWhere(filtered).as("Count"), sum(price).filterWhere(filtered).as("Sum"))
                    .from(book);
            }
            case "groups", "groups-unsupported" ->
                db.select(bid.as("Id"),
                      count()
                          .over(orderBy(owner.asc()).groupsBetweenCurrentRow().andCurrentRow().excludeTies())
                          .as("Value"))
                    .from(book)
                    .orderBy(bid.asc());
            case "quantifier-null" -> {
                var v = values(row(one), row(nil.cast(INTEGER))).as("v", "x");
                yield scalar(two.eq(any(select(field(name("x"), INTEGER)).from(v))));
            }
            case "quantifier-empty" ->
                db.select(
                    two.eq(any(empty)).as("Any"), two.eq(all(empty)).as("All"), two.notIn(empty).as("NotIn"));
            case "json-kinds" -> {
                var k = inline("k");
                yield db.select(
                    jsonbGetAttribute(inline(org.jooq.JSONB.valueOf("{}")), k).isNull().as("Missing"),
                    jsonbGetAttribute(inline(org.jooq.JSONB.valueOf("{\"k\":null}")), k)
                        .isNull()
                        .as("JsonNull"),
                    jsonbGetAttribute(inline((org.jooq.JSONB) null, JSONB), k).isNull().as("SqlNull"));
            }
            case "merge-cardinality" -> {
                var target = table(name("merge_target")).as("b");
                var source = values(row(inline(11), inline(15)), row(inline(11), inline(30))).as("s", "id", "price");
                yield db.mergeInto(target).using(source).on(col("b", "id", INTEGER).eq(col("s", "id", INTEGER)))
                    .whenMatchedThenUpdate().set(col("b", "price", INTEGER), col("s", "price", INTEGER));
            }
            case "merge-unsupported" -> query("m04");
            case "jsontable-unsupported" -> query("n02");
            case "xmltable-unsupported" -> query("n03");
            case "array-unsupported" -> query("e11");
            case "empty-reader" -> ids(one.eq(inline(0)));
            case "nested-duplicate" -> db.select(multiset(select(one).unionAll(select(one))).as("Children"));
            default -> throw new IllegalArgumentException("Unknown supplemental construction " + key);
        };
    }
}
