CREATE TABLE row_alias(id INTEGER PRIMARY KEY AUTOINCREMENT,value TEXT);
CREATE TABLE row_desc(id INTEGER PRIMARY KEY DESC,value TEXT);
CREATE TABLE strict_key(id TEXT PRIMARY KEY,value TEXT) STRICT;
CREATE TABLE ordered_key(tenant INTEGER,id INTEGER,PRIMARY KEY(tenant,id)) WITHOUT ROWID;
CREATE TABLE generated_value(id INTEGER PRIMARY KEY,amount INTEGER NOT NULL,
  doubled INTEGER GENERATED ALWAYS AS (amount * 2) STORED,
  default_null TEXT DEFAULT NULL, no_default TEXT);
CREATE TRIGGER generated_value AFTER INSERT ON generated_value BEGIN SELECT 1; END;
CREATE TABLE fk_value(tenant INTEGER,id INTEGER, FOREIGN KEY(tenant,id) REFERENCES ordered_key);
CREATE TABLE quoted("PRIMARY" INTEGER PRIMARY KEY, "a,b)" INTEGER, doubled INTEGER AS (("a,b)" + 1) /*,(*/ * 2));
CREATE VIEW totals AS SELECT count(*) AS total FROM row_alias;
CREATE TRIGGER totals INSTEAD OF INSERT ON totals BEGIN SELECT 1; END;
CREATE TABLE indexed_values(id INTEGER,value TEXT);
CREATE UNIQUE INDEX unconditional ON indexed_values(value,id);
CREATE UNIQUE INDEX partial_only ON indexed_values(value) WHERE value IS NOT NULL;
CREATE UNIQUE INDEX expression_only ON indexed_values(length(value));
CREATE TABLE departments(id bigint PRIMARY KEY, name varchar(100) NOT NULL);
CREATE TABLE users(id bigint PRIMARY KEY, name varchar(100) NOT NULL, age bigint,
                   active bigint NOT NULL, department_id bigint);
INSERT INTO departments VALUES (1,'Engineering'),(2,'Operations');
INSERT INTO users VALUES (1,'Alice',32,1,1),(2,'Bob',18,1,1),(3,'Carol',NULL,0,2),
    (4,'Dana',44,1,2),(5,'Eve',18,1,NULL);
