"""Misst die Baseline aus docs/reviews/json-api-pruefung-2026-12-17.md gegen einen lokalen Docker-Stack mit Beispieldaten.

  python -X utf8 benchmarks/scripts/api-baseline.py                 Größe und Latenz
  python -X utf8 benchmarks/scripts/api-baseline.py --ef <container> zusätzlich DB-Abfragen je Request

--ef braucht am API-Container Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command=Information.
Anmeldung über /api/v1/auth/dev/login, also nur gegen eine API in Development. Für Brotli: pip install brotli.
"""
import argparse, gzip, http.client, json, math, statistics, subprocess, time
import brotli

parser = argparse.ArgumentParser()
parser.add_argument('--port', type=int, default=5186)
parser.add_argument('--location', default='Wien Innere Stadt')
parser.add_argument('--ef', metavar='CONTAINER')
args = parser.parse_args()

conn = http.client.HTTPConnection('127.0.0.1', args.port, timeout=60)
conn.request('POST', '/api/v1/auth/dev/login', json.dumps({'email': 'inhaberin@demo.aispa.test'}),
             {'Content-Type': 'application/json', 'Host': 'localhost'})
login = conn.getresponse()
login.read()
assert login.status == 200, f'Anmeldung: {login.status}'
cookie = '; '.join(v.split(';')[0] for k, v in login.getheaders() if k.lower() == 'set-cookie')


def get(path, encoding='identity'):
    conn.request('GET', path, headers={'Cookie': cookie, 'Host': 'localhost', 'Accept-Encoding': encoding})
    response = conn.getresponse()
    body = response.read()
    assert response.status == 200, f'{path}: {response.status}'
    return response, body


def without_nulls(value):
    if isinstance(value, dict):
        return {k: without_nulls(v) for k, v in value.items() if v is not None}
    if isinstance(value, list):
        return [without_nulls(v) for v in value]
    return value


def compact(value):
    return json.dumps(value, separators=(',', ':'), ensure_ascii=False).encode()


def latencies(path, encoding):
    for _ in range(15):
        get(path, encoding)
    times = []
    for _ in range(100):
        start = time.perf_counter()
        get(path, encoding)
        times.append((time.perf_counter() - start) * 1000)
    return sorted(times)


def p95(times):
    return times[math.ceil(0.95 * len(times)) - 1]


def ef_commands(path, runs=5):
    time.sleep(1.5)
    since = f'{time.time():.3f}'
    for _ in range(runs):
        get(path)
    time.sleep(1.2)
    logs = subprocess.run(['docker', 'logs', '--since', since, args.ef], capture_output=True)
    return (logs.stdout + logs.stderr).count(b'Executed DbCommand') / runs


location = next(l['id'] for l in json.loads(get('/api/v1/locations')[1]) if l['name'] == args.location)
endpoints = [
    ('Kalendertag', f'/api/v1/locations/{location}/calendar?date=2026-12-10'),
    ('Kundenliste (100)', '/api/v1/customers?take=100'),
    ('Behandlungen', '/api/v1/treatments'),
    ('Lagerartikel', '/api/v1/stock/items'),
    ('Kassa-Artikel', '/api/v1/pos/articles'),
    ('Managementbericht Nov.', f'/api/v1/reports/locations/{location}/management?from=2026-11-01&until=2026-11-30'),
]
for name, path in endpoints:
    _, raw = get(path)
    response, offered = get(path, 'br, gzip')
    stripped = compact(without_nulls(json.loads(raw)))
    times = latencies(path, 'identity')
    encoding = response.getheader('Content-Encoding')
    decoded = {'br': brotli.decompress, 'gzip': gzip.decompress}.get(encoding, bytes)(offered)
    assert json.loads(decoded) == json.loads(raw), f'{path}: entpackte Antwort weicht ab'
    offered_times = latencies(path, 'br, gzip')
    line = (f'{name} | roh {len(raw)} B | Antwort auf br,gzip {len(offered)} B ({response.getheader("Content-Encoding") or "keine Kompression"})'
            f' | gzip6 {len(gzip.compress(raw, 6))} B | br4 {len(brotli.compress(raw, quality=4))} B'
            f' | ohne null {100 - 100 * len(stripped) / len(compact(json.loads(raw))):.1f} % kleiner, br4 {len(brotli.compress(stripped, quality=4))} B'
            f' | p50 {statistics.median(times):.1f} ms | p95 {p95(times):.1f} ms | mit br,gzip p50 {statistics.median(offered_times):.1f} ms, p95 {p95(offered_times):.1f} ms')
    if args.ef:
        line += f' | EF-Abfragen {ef_commands(path):.1f}'
    print(line, flush=True)
