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
                     if body.startswith('WITH RECURSIVE ') else
                     f'WITH pv(id,g,v) AS ({data}), ' + body.removeprefix('WITH ') if body.startswith('WITH ') else
                     f'WITH pv(id,g,v) AS ({data}) ' + body)
            # The table is a physical source in the logical query. MariaDB resolves
            # nested recursive CTEs against the selected database, not a detached
            # WITH prefix around the test SQL.
            if family=='MariaDb':
                data = data.replace('SELECT 1,1,','SELECT 1 AS id,1 AS g,',1) if not values else data
                table = f'CREATE TEMPORARY TABLE pv(id INT,g INT,v {dtype if decimal else "BIGINT"}); '
                query = 'USE mysql; ' + table + 'INSERT INTO pv ' + data + '; ' + body
            actual = execute(query,limits=limits)
            convert = lambda rows: [tuple(None if v is None else Decimal(str(v)) for v in row) for row in rows]
            if convert(actual) != convert(expected):
                raise AssertionError(f'{family}/{name}: expected {expected}, observed {actual}')
            return query

        mixed = [(1,-2),(1,-2),(2,2),(2,3),(2,None)]
        check('plain',mixed,[(24,)])
        check('distinct',mixed,[(-12,)])
        check('both',mixed,[(24,-12)])
        ordered = [(1,'-2'),(2,'10'),(3,'-100'),(4,'0'),(5,'2'),(6,'1.0000000000000000000000000002'),
                   (7,'1.0000000000000000000000000001')]
        check('sort-products',ordered,[ordered[i] for i in (2,0,3,6,5,4,1)],decimal=True)
        check('having-window',mixed,[(2,1)])
        check('nested-sum',mixed,[(1,10),(2,10)])
        check('plain',[(1,None),(1,0),(2,-3)],[(0,)])
        check('plain',[(1,None)],[(None,)])
        check('plain',[],[(None,)])
        check('constant',mixed,[(243,)])
        check('constant',[],[(None,)])
        check('constant-distinct',mixed,[(3,)])
        check('decimal-literal',[(1,1)],[('1.0000000000000000000000000002',)])
        if lite:
            values = [*ordered, (8,'0.1'), (8,'0.1'), (9,None)]
            check('derived-below',values,[ordered[2],ordered[0],ordered[3],(8,'0.01'),ordered[6],ordered[5]],decimal=True)
            check('cte-exact',values,[ordered[5],ordered[4],ordered[1]],decimal=True)
        check('filter',mixed,[(-12,)])
        check('groups',mixed,[(1,4),(2,6)])
        check('decimal',[(1,'1.0000000000000000000000000001'),(1,'1')],[('1.0000000000000000000000000001',)],decimal=True)
        check('decimal',[(1,'0.00000000000000000001'),(1,'0.00000000000000000001'),
                         (1,'100000000000000000000')],[('0.00000000000000000001',)],decimal=True)
        check('distinct-decimal',[(1,'-2'),(1,'-2.000'),(1,'2.00'),(1,'-3')],[(12,)],decimal=True)
        check('decimal',[(1,'79228162514264337593543950335')],[('79228162514264337593543950335',)],decimal=True)
        check('empty-frame',mixed,[(1,6),(2,3),(3,None),(4,None),(5,None)])
        check('window',mixed,[(1,-2),(2,-2),(3,-4),(4,6),(5,3)])
        check('partition',mixed,[(1,4),(2,4),(3,6),(4,6),(5,6)])
        check('range',mixed,[(1,4),(2,4),(3,24),(4,24),(5,24)])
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
        overflow = 'integer overflow' if lite else 'more than one row' if pg else '1242'
        for test in ('decimal','decimal-predicate'):
            fails(test,[(1,'79228162514264337593543950335'),(1,'2')],overflow,decimal=True)
        fails('decimal',[(1,'0.0000000000000000000000000001'),(1,'0.1')],overflow,decimal=True)
        check('decimal',[(1,'79228162514264337593543950335'),(1,2),(1,0)],[(0,)],decimal=True)

        # Each call mutates a session-scoped counter. The group contains a NULL input,
        # so neither duplicated expression evaluation nor NULL elimination can pass.
        if lite:
            ticks=[]
            def tick(x):
                ticks.append(x)
                return x
            database.create_function("product_tick",1,tick)
            check('volatile',mixed,[(24,)])
            if len(ticks)!=len(mixed): raise AssertionError(('SQLite volatile group',ticks))
            ticks.clear()
            check('volatile-window',mixed,[(1,-2),(2,4),(3,-4),(4,6),(5,3)])
            if len(ticks)!=len(mixed): raise AssertionError(('SQLite volatile evaluations',ticks))
            database.close()
        else:
            vals=', '.join(str(v) if v is not None else 'NULL' for _,v in mixed)
            rows=' UNION ALL '.join(f'SELECT {i} AS id,{v} AS v' for i,v in enumerate(vals.split(', '),1))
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
                if not pg: execute(f'DROP DATABASE {schema}')
                vals = execute(setup + sql[family,'volatile-window'] + counter)
                if [tuple(Decimal(x) for x in row) for row in vals] != [(1,-2),(2,4),(3,-4),(4,6),(5,3),(5,)]:
                    raise AssertionError(f'{family} repeated a volatile window input: {vals}')
            finally:
                if not pg: execute(f'DROP DATABASE IF EXISTS {schema}')
        print(f'{family} verified exact grouped PRODUCT, DISTINCT, FILTER, decimal cancellation and null cardinality.',flush=True)


if __name__=='__main__': verify(sys.argv[1])
