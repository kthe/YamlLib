"""Read and validate the recorded benchmark matrix with Python standard-library tools."""
from __future__ import annotations
import csv, hashlib, math, os, re, subprocess
from datetime import datetime
from pathlib import Path
from urllib.parse import quote

def number_with_unit(value: str) -> tuple[float, str]:
    if not value or value.strip() in ("-", "NA", "N/A"):
        return math.nan, ""
    match = re.fullmatch(r"\s*([+-]?[\d,]+(?:\.\d+)?)\s*([A-Za-zµμ]+)?\s*", value)
    if not match:
        raise ValueError(f"Cannot parse numeric value: {value!r}")
    return float(match.group(1).replace(",", "")), (match.group(2) or "").replace("μ", "µ")


def to_ns(value: str) -> float:
    number, unit = number_with_unit(value)
    factors = {"ns": 1, "us": 1_000, "µs": 1_000, "ms": 1_000_000, "s": 1_000_000_000}
    if unit not in factors:
        raise ValueError(f"Unsupported time unit {unit!r} in {value!r}")
    return number * factors[unit]


def to_bytes(value: str) -> float:
    number, unit = number_with_unit(value)
    factors = {"B": 1, "KB": 1024, "KiB": 1024, "MB": 1024**2,
               "MiB": 1024**2, "GB": 1024**3, "GiB": 1024**3, "": 1}
    if unit not in factors:
        raise ValueError(f"Unsupported allocation unit {unit!r} in {value!r}")
    return number * factors[unit]


SUITES = {
    'typed': ('Typed objects', 'typed-serialization.json', 36),
    'large': ('Large typed inputs · .NET 10', 'large-typed-yaml.json', 12),
    'realworld': ('Real-world YAML · .NET 10', 'real-world-yaml.json', 40),
    'corpus': ('Parser and emitter · both runtimes', 'public-yaml.json', 120),
    'snapshot': ('Runtime snapshot · AppSettings', 'runtime-snapshot.json', 8),
    'matched': ('Previous package vs current', 'matched-typed-baseline.json', 24),
    'startup': ('First serialization · matched', None, 4),
    'first': ('First serialization · standalone', None, 2),
    'initial': ('Earlier corpus run · .NET 10', 'public-yaml.json', 60),
}

def git(root, *args):
    return subprocess.check_output(['git', '-C', str(root), *args], text=True).strip()

def report_specs():
    yield 'current-public', 'YamlLib.Benchmarks.YamlDocumentBenchmarks', 'initial', 60, '.NET 10'
    yield 'current-realworld-net10', 'RealWorldYamlBenchmarks', 'realworld', 40, '.NET 10'
    yield 'current-large-net10', 'LargeTypedYamlBenchmarks', 'large', 12, '.NET 10'
    for major in (10, 11):
        runtime = f'.NET {major}'
        for name, suite, count in [('TypedThroughputBenchmarks', 'typed', 18), ('MatchedThroughputBenchmarks', 'matched', 12), ('MatchedMetadataBenchmarks', 'startup', 2), ('SerializerMetadataBenchmarks', 'first', 1)]:
            yield f'current-typed-net{major}', name, suite, count, runtime
        for name, suite, count in [('RuntimeSnapshotBenchmarks', 'snapshot', 4), ('YamlDocumentBenchmarks', 'corpus', 60)]:
            yield f'current-runtime-net{major}', f'YamlLib.Benchmarks.{name}', suite, count, runtime

def load(root, output):
    result, reports = [], []
    seen = set()
    for directory, name, suite, expected, fallback in report_specs():
        path = root / 'artifacts' / directory / 'results' / f'{name}-report.csv'
        raw = list(csv.DictReader(path.open(encoding='utf-8-sig', newline='')))
        if len(raw) != expected:
            raise ValueError(f'{path}: expected {expected} cases, found {len(raw)}')
        report_md = path.with_name(f'{name}-report-github.md').read_text(encoding='utf-8-sig')
        bdn = re.search(r'BenchmarkDotNet v([^,\s]+)', report_md)
        source = quote(os.path.relpath(path.with_suffix('.html'), output).replace('\\', '/'), safe='/.-')
        reports.append({'suite': suite, 'path': str(path.relative_to(root)).replace('\\', '/'), 'rows': len(raw), 'sha256': hashlib.sha256(path.read_bytes()).hexdigest(), 'modified': datetime.fromtimestamp(path.stat().st_mtime).astimezone().isoformat(), 'bdn': bdn.group(1) if bdn else 'unknown', 'report': source})
        for row in raw:
            runtime_raw = row['Runtime'].strip()
            runtime = fallback if runtime_raw == 'Default' else re.sub(r'(\.NET (?:10|11))\.0$', r'\1', runtime_raw)
            if runtime != fallback:
                raise ValueError(f'Unexpected runtime {runtime_raw} in {path}')
            method = row['Method']
            if suite in ('startup', 'first'):
                op, workload = 'First serialize', 'Fresh serializer'
                series = {'Before': 'Previous package', 'After': 'YamlLib'}.get(method, 'YamlLib')
            elif suite == 'matched':
                match = re.fullmatch(r'(Before|After)(Read|Write)', method)
                series = 'Previous package' if match[1] == 'Before' else 'YamlLib'
                op = {'Read': 'Deserialize', 'Write': 'Serialize'}[match[2]]
                workload = row['Shape']
            else:
                match = re.fullmatch(r'(Parse|Write|Read|Deserialize|Serialize)(YamlDotNet|YamlLib1|YamlLib|Json)', method)
                if not match:
                    raise ValueError(f'Unrecognized method {method} in {path}')
                series = {'YamlLib1': 'YamlLib', 'YamlLib': 'YamlLib', 'YamlDotNet': 'YamlDotNet', 'Json': 'System.Text.Json'}[match[2]]
                op = {'Read': 'Deserialize', 'Write': 'Serialize' if suite == 'typed' else 'Emit YAML', 'Parse': 'Parse YAML'}.get(match[1], match[1])
                workload = (row['Shape'] if suite == 'typed' else f"{row['TargetMiB']} MiB target" if suite == 'large' else row['Sample'] if suite == 'realworld' else 'AppSettings / Large' if suite == 'snapshot' else f"{row['Scenario']} / {row['Size']}")
            key = suite, runtime, op, workload, series
            if key in seen:
                raise ValueError(f'Duplicate measurement: {key}')
            seen.add(key)
            mean, error, alloc = to_ns(row['Mean']), to_ns(row['Error']), to_bytes(row['Allocated'])
            if not all(math.isfinite(x) and x >= 0 for x in (mean, error, alloc)) or mean <= 0:
                raise ValueError(f'Invalid measurement: {key}')
            result.append(dict(suite=suite, runtime=runtime, operation=op, workload=workload, series=series, mean=mean, error=error, allocated=alloc, report=source, method=method, reported_mean=row['Mean'], reported_error=row['Error'], reported_allocation=row['Allocated']))
    if len(result) != 306:
        raise ValueError(f'Expected 306 total measurements; found {len(result)}')
    return result, reports
