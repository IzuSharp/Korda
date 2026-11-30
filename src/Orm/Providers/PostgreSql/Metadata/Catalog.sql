WITH RECURSIVE rel AS (
  SELECT c.oid, n.nspname, c.relname, c.relkind
  FROM pg_catalog.pg_class c
  JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
  WHERE c.relkind IN ('r','p','v','m','f')
    AND n.nspname <> 'information_schema'
    AND n.nspname !~ '^pg_'
), col AS (
  SELECT a.*, d.adbin, r.nspname, r.relname
  FROM pg_catalog.pg_attribute a
  JOIN rel r ON r.oid=a.attrelid
  LEFT JOIN pg_catalog.pg_attrdef d
    ON d.adrelid=a.attrelid AND d.adnum=a.attnum
  WHERE a.attnum>0 AND NOT a.attisdropped
), type_ids(oid) AS (
  SELECT DISTINCT atttypid FROM col
  UNION
  SELECT child.oid FROM type_ids i
  JOIN pg_catalog.pg_type t ON t.oid=i.oid
  LEFT JOIN pg_catalog.pg_range g ON g.rngtypid=t.oid
  CROSS JOIN LATERAL unnest(ARRAY[t.typelem,t.typbasetype,g.rngsubtype]) child(oid)
  WHERE child.oid IS NOT NULL AND child.oid<>0
), rows AS (
  SELECT 'relation' AS kind, r.oid::text AS object_key,
    jsonb_build_object('oid',r.oid,'schema',r.nspname,'name',r.relname,
      'kind',r.relkind) AS payload FROM rel r
  UNION ALL
  SELECT 'column',a.attrelid::text||':'||a.attnum::text,
    jsonb_build_object('relation',a.attrelid,'attnum',a.attnum,'name',a.attname,
      'type',a.atttypid,'typmod',a.atttypmod,'dimensions',a.attndims,
      'notNull',a.attnotnull,'identity',a.attidentity,
      'generated',a.attgenerated,
      'expression',pg_catalog.pg_get_expr(a.adbin,a.attrelid),
      'collationSchema',cn.nspname,'collationName',cl.collname,
      'characterSet',current_setting('server_encoding'),
      'sequenceStart',sq.seqstart,'sequenceIncrement',sq.seqincrement,
      'sequenceMin',sq.seqmin,'sequenceMax',sq.seqmax,
      'sequenceCache',sq.seqcache,'sequenceCycle',sq.seqcycle)
  FROM col a
  LEFT JOIN pg_catalog.pg_collation cl ON cl.oid=a.attcollation
  LEFT JOIN pg_catalog.pg_namespace cn ON cn.oid=cl.collnamespace
  LEFT JOIN pg_catalog.pg_depend dp
    ON dp.refclassid='pg_catalog.pg_class'::regclass
   AND dp.refobjid=a.attrelid AND dp.refobjsubid=a.attnum
   AND dp.classid='pg_catalog.pg_class'::regclass AND dp.deptype='i'
  LEFT JOIN pg_catalog.pg_sequence sq ON sq.seqrelid=dp.objid
  UNION ALL
  SELECT 'type',t.oid::text,
    jsonb_build_object('oid',t.oid,'schema',n.nspname,'name',t.typname,
      'kind',t.typtype,'category',t.typcategory,'base',t.typbasetype,
      'element',t.typelem,'typmod',t.typtypmod,'notNull',t.typnotnull,
      'subtype',g.rngsubtype,'collationSchema',tcns.nspname,
      'collationName',tc.collname,'characterSet',current_setting('server_encoding'))
  FROM type_ids i JOIN pg_catalog.pg_type t ON t.oid=i.oid
  JOIN pg_catalog.pg_namespace n ON n.oid=t.typnamespace
  LEFT JOIN pg_catalog.pg_range g ON g.rngtypid=t.oid
  LEFT JOIN pg_catalog.pg_collation tc ON tc.oid=t.typcollation
  LEFT JOIN pg_catalog.pg_namespace tcns ON tcns.oid=tc.collnamespace
  UNION ALL
  SELECT 'enum',e.enumtypid::text||':'||e.oid::text,
    jsonb_build_object('type',e.enumtypid,'order',e.enumsortorder,'label',e.enumlabel)
  FROM pg_catalog.pg_enum e JOIN type_ids i ON i.oid=e.enumtypid
  UNION ALL
  SELECT 'constraint',k.oid::text,
    jsonb_build_object('relation',k.conrelid,'name',k.conname,'kind',k.contype,
      'columns',k.conkey,'target',k.confrelid,'targetColumns',k.confkey,
      'update',k.confupdtype,'delete',k.confdeltype,
      'match',k.confmatchtype,'deferrable',k.condeferrable,
      'initiallyDeferred',k.condeferred,'index',k.conindid)
  FROM pg_catalog.pg_constraint k JOIN rel r ON r.oid=k.conrelid
  WHERE k.contype IN ('p','u','f')
)
SELECT kind,object_key,payload::text FROM rows ORDER BY kind,object_key;
