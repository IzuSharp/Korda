"""Run the emitted ordered and DISTINCT aggregate expressions on the pinned servers."""
import json
from pathlib import Path
import subprocess


def verify(client, family, directory, env=None):
    prefix = 'MySql' if family=='mysql' else 'MariaDb'
    expressions = {p.stem.split('-')[-1]:p.read_text() for p in Path(directory).glob(prefix+'-ordered-json-*.sql')}
    def string(value):
        return 'NULL' if value is None else f"CONVERT(X'{value.encode().hex()}' USING utf8mb4)"
    def probe(which, rows, cap, expected, *, overflow=False, integer_type="BIGINT", unordered=False):
        sql = f"""SET NAMES utf8mb4; CREATE TEMPORARY TABLE matrix_ordered
(k INTEGER, v {integer_type}, t TEXT CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci, j LONGTEXT, b TINYINT);"""
        if rows:
            sql+='INSERT INTO matrix_ordered VALUES '+','.join('('+','.join([
                'NULL' if k is None else str(k),'NULL' if v is None else str(v),string(t),string(j),'NULL' if b is None else str(b)
            ])+')' for k,v,t,j,b in rows)+';'
        sql+=f'SET SESSION group_concat_max_len={cap}; CREATE TEMPORARY TABLE matrix_readback AS SELECT {expressions[which]} AS result FROM matrix_ordered;'
        # MySQL must retain native JSON when the materialized column is nested.
        nested='JSON_ARRAY(result)' if family=='mysql' else "JSON_ARRAY(JSON_EXTRACT(result,'$'))"
        sql+=f'SELECT result,{nested} FROM matrix_readback;'
        run=subprocess.run([*client,'--batch','--raw','--skip-column-names','--default-character-set=utf8mb4'],input=sql,text=True,capture_output=True,env=env)
        if overflow:
            assert run.returncode and 'ERROR 1242 (21000)' in run.stderr,(prefix,which,run.stderr,run.stdout)
            return
        assert not run.returncode,(prefix,which,run.stderr)
        result,wrapped=run.stdout.rstrip('\n').split('\t')
        actual = None if result=='NULL' else json.loads(result)
        assert json.loads(wrapped)==[actual],(prefix,which,wrapped,actual)
        if unordered:
            actual=sorted(actual,key=lambda item:(item is not None,item))
        assert actual==expected,(prefix,which,cap,result,expected)

    values=[12,-4,12,None,20,-22,-4,None,0,-9223372036854775808,9223372036854775807]
    rows=[(i,v,None,None,None) for i,v in enumerate(values)]
    distinct=sorted(set(v for v in values if v is not None))
    descending=[None,*reversed(distinct)]
    size=len(json.dumps(descending,separators=(',',':')).encode())-2
    probe('unique',rows,size,descending)
    probe('unique',rows,size-1,None,overflow=True)
    probe('nullable',rows,size,[*distinct,None])
    probe('unordered',rows,size,[None,*distinct],unordered=True)
    for which,sql_type,low,high in [('small','SMALLINT',-32768,32767),('standard','INTEGER',-2147483648,2147483647)]:
        sample=[(i,v,None,None,None) for i,v in enumerate([low,high,low,None])]
        width=len(json.dumps([None,high,low],separators=(',',':')).encode())-2
        probe(which,sample,width,[None,high,low],integer_type=sql_type)
        probe(which,sample,width-1,None,integer_type=sql_type,overflow=True)
    probe('unique',[],4,None)
    probe('unique',[(1,None,None,None,None),(2,None,None,None,None)],4,[None])

    txt=[(None,4,'last',None,None),(1,2,'A',None,None),(1,3,'a',None,None),(2,1,'雪\n"🐈',None,None),(3,0,None,None,None)]
    expected=['a','A','雪\n"🐈',None,'last']
    size=len(json.dumps(expected,ensure_ascii=False,separators=(',',':')).encode())-2
    probe('text',txt,size,expected)
    probe('text',txt,size-1,None,overflow=True)
    typed=[(2,0,None,'{"x":[1]}',1),(1,0,None,'[null,2]',0),(3,0,None,None,None)]
    probe('nested',typed,128,[[None,2],{'x':[1]},None])
    probe('boolean',typed,32,[False,True,None])
    statement='SELECT '+expressions['bound']+' FROM (SELECT 1 UNION ALL SELECT 2) duplicates'
    markers=','.join('@operand' for _ in range(statement.count('?')))
    setup=f"SET SESSION group_concat_max_len=64;SET @sql=CONVERT(X'{statement.encode().hex()}' USING utf8mb4);PREPARE s FROM @sql;"
    query=setup+f'SET @operand=CAST(-22 AS SIGNED);EXECUTE s USING {markers};SET @operand=NULL;EXECUTE s USING {markers};DEALLOCATE PREPARE s;'
    run=subprocess.run([*client,'--batch','--raw','--skip-column-names'],input=query,text=True,capture_output=True,env=env)
    assert run.returncode==0 and [json.loads(i) for i in run.stdout.splitlines()]==[[-22],[None]],(prefix,run.stderr,run.stdout)
    print(f'{prefix} verified signed integer DISTINCT, full numeric order, exact payload bytes, NULLs and materialized JSON arrays.')


def verify_low_packet(client,directory,env=None):
    """Run on an isolated connection with max_allowed_packet already configured to 4096."""
    expressions={p.stem.split('-')[-1]:p.read_text() for p in Path(directory).glob('MySql-ordered-json-*.sql')}
    def execute(statement, expected, *, error=False):
        cli=[*client,'--batch','--skip-column-names','--raw']
        prefix='SET NAMES utf8mb4; SET SESSION group_concat_max_len=8192; SET SESSION cte_max_recursion_depth=2000; '
        run=subprocess.run(cli,input=prefix+statement+'; SHOW WARNINGS;',capture_output=True,text=True,env=env)
        if error:
            assert run.returncode and 'ERROR 1242 (21000)' in run.stderr,(run.stderr,run.stdout[-100:])
        else:
            assert run.returncode==0 and len(run.stdout.splitlines())==1,(run.stderr,run.stdout[-200:])
            assert json.loads(run.stdout)==expected,(len(run.stdout),expected if not isinstance(expected,list) else len(expected))
    execute('SELECT @@session.max_allowed_packet',4096)
    for n in (840,841,842):
        prefix=f'WITH RECURSIVE matrix_ordered(v) AS (SELECT 0 UNION ALL SELECT v+1 FROM matrix_ordered WHERE v<{n-1})'
        numbers=list(reversed(range(n)))
        for key,expected in [('unique',numbers),('wrapper',[numbers]),('doublewrapper',[[numbers]])]:
            size=len(json.dumps(expected,separators=(', ',': ')))
            select='SELECT '+expressions[key]+' AS j FROM matrix_ordered'
            for statement in [prefix+' '+select,prefix+', checked_json AS ('+select+') SELECT j FROM checked_json',
                              prefix+' SELECT j FROM ('+select+') AS checked_json',
                              'CREATE TEMPORARY TABLE packet_json AS '+prefix+' '+select+'; SELECT j FROM packet_json']:
                execute(statement,expected,error=size>4096)

    # Two strings have canonical width 4096 (the comma carries one space).
    for second in (2044,2045):
        table=f"(SELECT 1 k,1 v,REPEAT('a',2044) t UNION ALL SELECT 2,2,REPEAT('b',{second})) AS matrix_ordered"
        execute('SELECT '+expressions['text']+' FROM '+table,['a'*2044,'b'*second],error=second!=2044)
    # Serializing a singleton can itself produce zero bytes plus warning 1301.
    # The aggregate must recognize that native failure before emitting JSON.
    execute('SELECT '+expressions['text']+" FROM (SELECT 1 k,1 v,REPEAT('a',4093) t) AS matrix_ordered",None,error=True)
    print('MySQL 4096-byte packets verified canonical direct, derived, CTE and unary nested array widths.')
