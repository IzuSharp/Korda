CREATE TYPE mood AS ENUM ('sad','ok','happy');
CREATE DOMAIN positive_id AS bigint CHECK (VALUE > 0);
CREATE TABLE parent_key(tenant_id bigint,id bigint,PRIMARY KEY(tenant_id,id));
CREATE TABLE child_key(id bigint GENERATED ALWAYS AS IDENTITY,tenant_id bigint NOT NULL,parent_id bigint NOT NULL,
    label varchar(12) DEFAULT NULL,doubled bigint GENERATED ALWAYS AS (parent_id * 2) STORED,status mood,domain_id positive_id,
    FOREIGN KEY(tenant_id,parent_id) REFERENCES parent_key(tenant_id,id));
CREATE TABLE offset_sample(value timetz);
CREATE PROCEDURE bump(INOUT value bigint) LANGUAGE SQL AS $$ SELECT value + 1 $$;
CREATE PROCEDURE clear_value(INOUT value bigint) LANGUAGE SQL AS $$ SELECT NULL::bigint $$;
