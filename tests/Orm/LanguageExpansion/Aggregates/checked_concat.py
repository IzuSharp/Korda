"""Execute the generated ordered concat SQL, including materialized result widths and capacity errors."""
import os
from pathlib import Path
import shlex
import subprocess
import sys


def verify(prefix):
    for family, variable in [('MySql','KORDA_SCALAR_MYSQL_CLIENT'),('MariaDb','KORDA_SCALAR_MARIADB_CLIENT')]:
        if variable not in os.environ:
            continue
        client = shlex.split(os.environ[variable]) + ['--batch','--raw','--skip-column-names','--default-character-set=utf8mb4','mysql']
        sql = dict(line.split('\t',1) for line in Path(f'{prefix}.{family}.concat').read_text().splitlines())
        def execute(name, rows, cap, *, error=False):
            schema = """SET NAMES utf8mb4; SET SESSION sql_mode=CONCAT_WS(',',@@session.sql_mode,'ANSI_QUOTES');
CREATE TEMPORARY TABLE concat_inputs(i INT,v VARCHAR(255) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci,b VARBINARY(255));"""
            inserts = 'INSERT INTO concat_inputs VALUES '+','.join(rows)+';' if rows else ''
            query = f"SET SESSION group_concat_max_len={cap};" +schema+inserts+f"CREATE TEMPORARY TABLE concat_stored AS SELECT {sql[name]} AS r FROM concat_inputs; SELECT IFNULL(HEX(r),'NULL') FROM concat_stored;"
            run = subprocess.run(client,input=query,text=True,capture_output=True)
            if error:
                assert run.returncode and '1242' in run.stderr,(family,name,'missing capacity error',run.stdout,run.stderr)
                return
            assert run.returncode==0,(family,name,run.stderr)
            return run.stdout.strip()
        def row(i, s, b=None):
            text = 'NULL' if s is None else f"CONVERT(X'{s.encode().hex()}' USING utf8mb4)"
            blob = 'NULL' if b is None else f"X'{b.hex()}'"
            return f"({i if i is not None else 'NULL'},{text},{blob})"
        def check(name, rows, cap, expected):
            value = execute(name,rows,cap)
            want = 'NULL' if expected is None else expected.hex().upper()
            assert value==want,(family,name,cap,want,value)

        base = [row(3,'é'),row(1,'α'),row(2,'b'),row(None,'Z'),row(4,None)]
        text = 'α,b,é,Z'.encode()
        check('text',base,len(text),text)
        execute('text',base,len(text)-1,error=True)
        check('filtered',base,64,'b,é'.encode())
        check('text',[row(1,'')],4,b'')
        check('text',[row(1,None)],4,None)
        check('text',[],4,None)
        multi = [row(2,'雪'),row(1,'A')]
        joined = 'A🌱雪'.encode()
        check('unicode',multi,len(joined),joined)
        execute('unicode',multi,len(joined)-1,error=True)

        distinct = [row(1,'a'),row(4,'A'),row(2,'long'),row(3,'é'),row(6,'long'),row(7,None)]
        answer='a,long,é'.encode()
        check('distinct',distinct,len(answer),answer)
        execute('distinct',distinct,len(answer)-1,error=True)
        # Different lengths can compare equal under this native collation. Give
        # enough room for every representative, then check the selected spelling.
        check('distinct',[row(1,'a'),row(2,'á'),row(3,'long')],16,b'a,long')
        # Under a tighter budget, collation-equal spellings of different octet
        # widths may leave the native representative's length unproved.
        execute('distinct',[row(1,'a'),row(2,'á'),row(3,'z')],4,error=True)
        binary = [row(2,None,b'\x00\x83'),row(1,None,b'\xff\x00'),row(3,None,None)]
        check('binary',binary,6,b'\xff\x00\xff\x00\x00\x83')
        execute('binary',binary,5,error=True)
        print(f'{family} verified ordered text/binary concatenation, DISTINCT, FILTER, UTF-8 byte budgets and materialization.')


if __name__=='__main__':
    verify(sys.argv[1])
