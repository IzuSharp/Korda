CREATE TYPE mood AS ENUM ('sad','ok','happy');
CREATE DOMAIN positive_id AS bigint CHECK (VALUE > 0);
CREATE TABLE parent_key(tenant_id bigint,id bigint,PRIMARY KEY(tenant_id,id));
CREATE TABLE child_key(id bigint GENERATED ALWAYS AS IDENTITY,tenant_id bigint NOT NULL,parent_id bigint NOT NULL,
    label varchar(12) DEFAULT NULL,doubled bigint GENERATED ALWAYS AS (parent_id * 2) STORED,status mood,domain_id positive_id,
    FOREIGN KEY(tenant_id,parent_id) REFERENCES parent_key(tenant_id,id));
CREATE TABLE offset_sample(value timetz);
CREATE PROCEDURE bump(INOUT value bigint) LANGUAGE SQL AS $$ SELECT value + 1 $$;
CREATE PROCEDURE clear_value(INOUT value bigint) LANGUAGE SQL AS $$ SELECT NULL::bigint $$;
CREATE TABLE departments(id bigint PRIMARY KEY, name varchar(100) NOT NULL);
CREATE TABLE users(id bigint PRIMARY KEY, name varchar(100) NOT NULL, age bigint,
                   active bigint NOT NULL, department_id bigint);
INSERT INTO departments VALUES (1,'Engineering'),(2,'Operations');
INSERT INTO users VALUES (1,'Alice',32,1,1),(2,'Bob',18,1,1),(3,'Carol',NULL,0,2),
    (4,'Dana',44,1,2),(5,'Eve',18,1,NULL);
