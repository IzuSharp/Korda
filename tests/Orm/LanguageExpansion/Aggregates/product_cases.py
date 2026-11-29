"""Execute the native PRODUCT query (including its outer group/frame) using actual databases."""
from decimal import Decimal
from pathlib import Path
import json
import os
import shlex
import sqlite3
import subprocess
import sys
from uuid import uuid4


def verify(path):
    sql = {(r['family'], r['name']): r['sql'] for r in json.loads(Path(path).read_text())}
    profiles = {'PostgreSql': 'POSTGRES', 'MySql': 'MYSQL', 'MariaDb': 'MARIADB', 'Sqlite': None}
    for family, command in profiles.items():
        variable = f'KORDA_SCALAR_{command}_CLIENT'
        if command and not os.getenv(variable):
            continue
        pg, lite = family == 'PostgreSql', family == 'Sqlite'
        database = sqlite3.connect(':memory:') if lite else None
        client = None if lite else (shlex.split(os.environ[variable]) +
                    (['-X','-qAt','-F','|','-P','null=NULL','-v','ON_ERROR_STOP=1'] if pg else
                     ['--batch','--raw','--skip-column-names','--default-character-set=utf8mb4']))
        def execute(query, *, limits=''):
            if lite:
                return database.execute(query).fetchall()
            setup = '' if pg else "SET SESSION sql_mode=CONCAT_WS(',',@@sql_mode,'ANSI_QUOTES'); "
            result = subprocess.run(client, input=setup+limits+query+';', text=True, capture_output=True)
            if result.returncode:
                raise RuntimeError(f"{family}: {result.stderr[-900:]}")
            return [tuple(None if s == 'NULL' else s for s in line.split('|') if pg) if pg else
                    tuple(None if s == 'NULL' else s for s in line.split('\t')) for line in result.stdout.splitlines()]

        def check(name, values, expected, *, decimal=False, limits=''):
            integer = 'INTEGER' if lite or pg else 'SIGNED'
            dtype = ('TEXT' if lite else 'DECIMAL(65,28)') if decimal else integer
            data = ' UNION ALL '.join(f"SELECT {i},{group},CAST(" + ('NULL' if v is None else "'" + str(v) + "'") +
                    f' AS {dtype})' for i,(group,v) in enumerate(values,1)) or f'SELECT 1,1,CAST(NULL AS {dtype}) WHERE 1=0'
            body = sql[family,name]
            query = (f'WITH RECURSIVE pv(id,g,v) AS ({data}), ' + body.removeprefix('WITH RECURSIVE ')
                     if body.startswith('WITH RECURSIVE ') else f'WITH pv(id,g,v) AS ({data}) ' + body)
            actual = execute(query,limits=limits)
            convert = lambda rows: [tuple(None if v is None else Decimal(str(v)) for v in row) for row in rows]
            if convert(actual) != convert(expected):
                raise AssertionError(f'{family}/{name}: expected {expected}, observed {actual}')
            return query

        mixed = [(1,-2),(1,-2),(2,2),(2,3),(2,None)]
        check('plain',mixed,[(24,)])
        check('distinct',mixed,[(-12,)])
        check('both',mixed,[(24,-12)])
        check('plain',[(1,None),(1,0),(2,-3)],[(0,)])
        check('plain',[(1,None)],[(None,)])
        check('plain',[],[(None,)])
        check('constant',mixed,[(243,)])
        check('constant',[],[(None,)])
        check('filter',mixed,[(-12,)])
        check('groups',mixed,[(1,4),(2,6)])
        check('decimal',[(1,'1.0000000000000000000000000001'),(1,'1')],[('1.0000000000000000000000000001',)],decimal=True)
        check('decimal',[(1,'0.00000000000000000001'),(1,'0.00000000000000000001'),
                         (1,'100000000000000000000')],[('0.00000000000000000001',)],decimal=True)
        check('distinct-decimal',[(1,'-2'),(1,'-2.000'),(1,'2.00'),(1,'-3')],[(12,)],decimal=True)
        check('decimal',[(1,'79228162514264337593543950335')],[('79228162514264337593543950335',)],decimal=True)
        if family!='MariaDb':
            check('window',mixed,[(1,-2),(2,-2),(3,-4),(4,6),(5,3)])
        def fails(name, values, expected, **opts):
            try:
                check(name,values,[],**opts)
            except (RuntimeError, sqlite3.OperationalError) as error:
                if expected not in str(error): raise
            else: raise AssertionError(f'{family} emitted a partial result for {name}')

        if family=='MariaDb':
            # The input includes complete quoted elements followed by a truncated final
            # element: validity of the resulting JSON alone cannot prove completeness.
            fails('plain',mixed,'1242',limits='SET SESSION group_concat_max_len=12;')
            fails('plain',[(1,7),(1,7),(1,7),(1,7)],'1242',limits='SET SESSION max_recursive_iterations=2;')
        if family=='MySql':
            fails('plain',[(1,7),(1,7),(1,7),(1,7)],'3636',limits='SET SESSION cte_max_recursion_depth=2;')
        if not pg:
            fails('decimal',[(1,'79228162514264337593543950336')],'integer overflow' if lite else '1242',decimal=True)

        # Each call mutates a session-scoped counter. The group contains a NULL input,
        # so neither duplicated expression evaluation nor NULL elimination can pass.
        if lite:
            ticks=[]
            def tick(x):
                ticks.append(x)
                return x
            database.create_function("product_tick",1,tick)
            check('volatile',mixed,[(24,)])
            if len(ticks)!=len(mixed): raise AssertionError(('SQLite volatile evaluations',ticks))
            database.close()
        else:
            vals=', '.join(str(v) if v is not None else 'NULL' for _,v in mixed)
            rows=' UNION ALL '.join(f'SELECT {v} AS v' for v in vals.split(', '))
            query=sql[family,'volatile']
            table='CREATE TEMPORARY TABLE pv AS '+rows+'; '
            schema='korda_product_'+uuid4().hex
            if pg:
                setup=table+"CREATE TEMP SEQUENCE product_ticks; CREATE FUNCTION pg_temp.product_tick(x int) RETURNS int VOLATILE LANGUAGE sql AS $$ SELECT CASE WHEN nextval('pg_temp.product_ticks')>0 THEN x ELSE x END $$; "
                counter="; SELECT last_value FROM pg_temp.product_ticks"
            else:
                setup=f"CREATE DATABASE {schema}; USE {schema}; "+table+"SET @product_ticks=0; CREATE FUNCTION product_tick(x INT) RETURNS INT NOT DETERMINISTIC NO SQL RETURN IF((@product_ticks:=@product_ticks+1)>0,x,x); "
                counter="; SELECT @product_ticks"
            try:
                vals=execute(setup+query+counter)
                if [(Decimal(v[0])) for v in vals]!=[Decimal(24),Decimal(5)]:
                    raise AssertionError(f'{family} volatile product did not evaluate each factor once: {vals}')
            finally:
                if not pg: execute(f'DROP DATABASE IF EXISTS {schema}')
        print(f'{family} verified exact grouped PRODUCT, DISTINCT, FILTER, decimal cancellation and null cardinality.',flush=True)


if __name__=='__main__': verify(sys.argv[1])
