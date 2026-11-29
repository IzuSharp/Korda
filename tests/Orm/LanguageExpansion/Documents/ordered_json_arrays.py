"""Run the emitted ordered and DISTINCT aggregate expressions on the pinned servers."""
import json
from pathlib import Path
import subprocess


def verify(client, family, directory):
    prefix = 'MySql' if family=='mysql' else 'MariaDb'
    expressions = {p.stem.split('-')[-1]:p.read_text() for p in Path(directory).glob(prefix+'-ordered-json-*.sql')}
    def string(value):
        return 'NULL' if value is None else f"CONVERT(X'{value.encode().hex()}' USING utf8mb4)"
    def probe(which, rows, cap, expected, *, overflow=False, integer_type="BIGINT", unordered=False):
        sql = f"""SET NAMES utf8mb4; USE mysql; CREATE TEMPORARY TABLE matrix_ordered
(k INTEGER, v {integer_type}, t TEXT CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci, j LONGTEXT, b TINYINT);"""
        if rows:
            sql+='INSERT INTO matrix_ordered VALUES '+','.join('('+','.join([
                'NULL' if k is None else str(k),'NULL' if v is None else str(v),string(t),string(j),'NULL' if b is None else str(b)
            ])+')' for k,v,t,j,b in rows)+';'
        sql+=f'SET SESSION group_concat_max_len={cap}; CREATE TEMPORARY TABLE matrix_readback AS SELECT {expressions[which]} AS result FROM matrix_ordered;'
        # MySQL must retain native JSON when the materialized column is nested.
        nested='JSON_ARRAY(result)' if family=='mysql' else "JSON_ARRAY(JSON_EXTRACT(result,'$'))"
        sql+=f'SELECT result,{nested} FROM matrix_readback;'
        run=subprocess.run([*client,'--batch','--raw','--skip-column-names','--default-character-set=utf8mb4'],input=sql,text=True,capture_output=True)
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
    run=subprocess.run([*client,'--batch','--raw','--skip-column-names'],input=query,text=True,capture_output=True)
    assert run.returncode==0 and [json.loads(i) for i in run.stdout.splitlines()]==[[-22],[None]],(prefix,run.stderr,run.stdout)
    print(f'{prefix} verified signed integer DISTINCT, full numeric order, exact payload bytes, NULLs and materialized JSON arrays.')
