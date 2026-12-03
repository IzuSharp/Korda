"""Verify JSON_VALUE binary results using the PostgreSQL bytea input grammar."""
import hashlib
import json
import subprocess


def cases():
    yield None, None
    yield '{}', 'ff01'
    yield '{"v":null}', None
    yield '{"v":[1]}', 'ff02'
    yield '{"v":{}}', 'ff02'
    for token, text in [('true','t'), ('false','f'), ('1.2300','1.2300'), ('1e-2','0.01'),
                        ('1e309','1' + '0' * 309), ('12345678901234567890123456789012','12345678901234567890123456789012')]:
        yield '{"v":' + token + '}', text.encode().hex()
    for text in ('', 'abc', 'é𝌆', 'Ａ', '\n', '\t', 'x' * 240):
        yield json.dumps({'v':text}), text.encode().hex()
    for text, result in [(r'\x',''),(r'\x0a fF 00','0aff00'),(r'\xab','ab'),(r'\x0 a','ff02'),
                         (r'\x0AB','ff02'),(r'\Xff','ff02'),(r'a\000b\177\200\377','6100627f80ff'),
                         (r'\400','ff02'),(r'\777','ff02'),(r'\08','ff02'),(r'\1234','5334'),
                         (r'x\\y','785c79'),(r'\n','ff02'),(r'\\000','5c303030'),
                         (r'\\\101','5c41'),(r'\12','ff02'),(r'\1a0','ff02')]:
        yield json.dumps({'v':text}), result
    for ws in (' ', '\t', '\r', '\n', '\v', '\f', '\u00a0'):
        yield json.dumps({'v':r'\xAB' + ws + 'cd'}), 'abcd' if ws in ' \t\r\n' else 'ff02'

    for code in range(256):
        value = "π" + chr(92) + format(code, "03o") + "a"
        yield json.dumps({"v": value}), ("π".encode() + bytes([code]) + b"a").hex()


def verify(client, directory, family, env):
    commands = ["SET NAMES utf8mb4", "CREATE TEMPORARY TABLE binary_rows(payload LONGTEXT,selector TEXT)",
                "SET @selector='$.v', @missing=X'FF01', @invalid=X'FF02'"]
    expected = []
    for source in ('fixed', 'bound', 'stored'):
        file = directory / (family + '-binary-' + source)
        sql = file.with_suffix('.sql').read_text()
        args = file.with_suffix('.arguments').read_text()
        commands.extend(('SET @statement=CONVERT(0x' + sql.encode().hex() + ' USING utf8mb4)', 'PREPARE q FROM @statement'))
        for doc, result in cases():
            encoded = 'NULL' if doc is None else 'CONVERT(0x' + doc.encode().hex() + ' USING utf8mb4)'
            commands.append('SET @doc=' + encoded)
            if source == 'stored':
                commands.extend(('DELETE FROM binary_rows','INSERT INTO binary_rows VALUES(@doc,@selector)'))
            commands.append('EXECUTE q USING ' + args)
            expected.append((source, doc, result))
        commands.append('DEALLOCATE PREPARE q')
    result = subprocess.run([*client, '--batch', '--raw', '--skip-column-names'], env=env, text=True, capture_output=True,
                            input=';\n'.join(commands) + ';\n')
    assert not result.returncode, (family, len(result.stdout.splitlines()), result.stderr[-1300:])
    for row, value in zip(expected, result.stdout.splitlines(), strict=True):
        assert value == ('NULL' if row[2] is None else row[2]), (family, row, value)
    return len(expected)


def verify_packet(client, directory, family, env=None):
    """Run on a dedicated 64 KiB endpoint; hash the result on the server before transport."""
    file = directory / (family + '-binary-fixed')
    sql = file.with_suffix('.sql').read_text()
    if sql.count('LOWER(HEX(q.bytes))') != 1:
        raise ValueError('A single prepared binary projection is required.')
    sql = sql.replace('LOWER(HEX(q.bytes))', 'SHA2(q.bytes,256)')
    args = file.with_suffix('.arguments').read_text()
    commands = ['SET NAMES utf8mb4', 'SELECT @@max_allowed_packet',
                "SET @missing=X'FF01',@invalid=X'FF02'", 'SET @q=CONVERT(0x' + sql.encode().hex() + ' USING utf8mb4)',
                'PREPARE q FROM @q']
    expected = []
    length = 58240
    for boundary in range(1, 8):
        for distance in (-2, 0, 2):
            for text, decoded in [(r'\377', b'\xff'), (r'\\', b'\\'), (r'\\\101', b'\\A'),
                                  ('π' + r'\123' + 'é', 'πSé'.encode()), (r'\40z', None)]:
                before = length * boundary // 8 + distance
                after = length - before - len(text.encode())
                commands.append(f"SET @doc=JSON_OBJECT('v',CONCAT(REPEAT('z',{before}),CONVERT(0x{text.encode().hex()} "
                                f"USING utf8mb4),REPEAT('q',{after})))")
                commands.append('EXECUTE q USING ' + args)
                wanted = b'\xff\x02' if decoded is None else b'z' * before + decoded + b'q' * after
                expected.append((boundary, distance, text, hashlib.sha256(wanted).hexdigest()))
    for prefix, pair, count, tail, decoded in [
            ('x', 'aB', 29000, '12', b'\xab' * 29000 + b'\x12'),
            ('x', 'aB ', 18500, '12', b'\xab' * 18500 + b'\x12'),
            ('x', 'aB ', 18500, '1 2', None), ('x', 'aB', 26500, '\rZ', None),
            ('X', 'ff', 28000, '', None), ('x', 'aB\t', 12000, '12\r\n', b'\xab' * 12000 + b'\x12'),
            ('x', ' aB', 18000, '3', None)]:
        unit = "CONVERT(X'" + pair.encode().hex() + "' USING utf8mb4)"
        end = "CONVERT(X'" + tail.encode().hex() + "' USING utf8mb4)"
        commands.append(f"SET @doc=JSON_OBJECT('v',CONCAT(CHAR(92),'{prefix}',REPEAT({unit},{count}),{end}))")
        commands.append('EXECUTE q USING ' + args)
        expected.append((prefix, count, tail, hashlib.sha256(b'\xff\x02' if decoded is None else decoded).hexdigest()))
    result = subprocess.run([*client, '--batch', '--raw', '--skip-column-names'], env=env, text=True, capture_output=True,
                            input=';\n'.join(commands) + ';\n')
    assert result.returncode == 0, (family, result.stderr[-1300:])
    limit, *hashes = result.stdout.splitlines()
    assert limit == '65536', (family, limit)
    for row, actual in zip(expected, hashes, strict=True):
        assert row[-1] == actual, (family, row, actual)
    return len(expected)
