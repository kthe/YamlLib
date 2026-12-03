#!/usr/bin/env python3
"""Write an auditable Markdown performance report from existing results; never run benchmarks."""
from __future__ import annotations
import argparse, hashlib, json, os, re, shutil, sys, time, zipfile
from pathlib import Path
from urllib.parse import quote
from xml.etree import ElementTree as ET
from benchmark_results import SUITES, git, load
from simple_report import summary as simple_summary


def digest(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, ensure_ascii=False, allow_nan=False).encode()).hexdigest()


def number(value, places=5):
    return f'{value:,.{places}f}'.rstrip('0').rstrip('.')


def duration(row):
    return f'{number(row["mean"]/1000)} ± {number(row["error"]/1000)}'


def allocation(row):
    raw=row['reported_allocation']
    if raw.endswith(' B'):
        return f'{row["allocated"]:,.0f} B'
    # BDN uses binary multiples despite its KB / MB display labels.
    return raw.replace(' KB', ' KiB').replace(' MB', ' MiB').replace(' GB', ' GiB')


def percent(old, new):
    return f'{(new / old - 1) * 100:+.1f}%'


def evidence(current, other):
    if current['mean'] + current['error'] < other['mean'] - other['error']:
        return 'YamlLib lower; intervals separate'
    if other['mean'] + other['error'] < current['mean'] - current['error']:
        return 'Comparator lower; intervals separate'
    return 'Intervals overlap; ranking unresolved'


def table(lines, columns, rows):
    lines.extend(['', '| ' + ' | '.join(columns) + ' |', '| ' + ' | '.join(['---'] * len(columns)) + ' |'])
    for row in rows:
        lines.append('| ' + ' | '.join(str(v).replace('|', '\\|').replace('\n', ' ') for v in row) + ' |')
    lines.append('')


def index(rows):
    return {(r['suite'], r['runtime'], r['operation'], r['workload'], r['series']): r for r in rows}


def link(target, report):
    return quote(os.path.relpath(target, report.parent).replace('\\', '/'), safe='/.-')


def environment(run_folder):
    headers=[]
    for path in sorted((run_folder/'sources').rglob('*-report-github.md')):
        text=path.read_text(encoding='utf-8-sig')
        parts=text.split('```')
        if len(parts)>1: headers.append(parts[1])
    text='\n'.join(headers)
    cpu=sorted(set(line.strip() for line in text.splitlines() if re.match(r'^(AMD|Intel|Apple|ARM)',line.strip())))
    os_lines=sorted(set(line.strip().split(', ',1)[1] for line in text.splitlines() if line.strip().startswith('BenchmarkDotNet v') and ', ' in line))
    sdks=sorted(set(re.findall(r'\.NET SDK ([^\s]+)',text)))
    runtimes=sorted(set(re.findall(r'\.NET (?:10|11)\.0\.\d+',text)))
    return dict(cpu='; '.join(cpu) or 'not recorded',os='; '.join(os_lines) or 'not recorded',sdk=', '.join(sdks) or 'not recorded',runtimes=', '.join(runtimes) or 'not recorded')


def describe(meta, rows, report_path, run_folder, previous=None):
    ix=index(rows)
    env=environment(run_folder)
    get=lambda runtime,op,shape,series: ix[('typed', runtime, op, shape, series)]
    lines=['# YamlLib performance and allocation report', '',
        f'**Recorded run: `{meta["run_id"]}`. This report uses saved measurements; generating it does not rerun benchmarks.**', '',
        '## What the evidence shows', '',
        '- YamlLib has lower mean elapsed time and lower managed allocation than YamlDotNet on all 12 typed workload/runtime pairs measured here. Their reported timing intervals are separate in these typed comparisons.',
        '- Against System.Text.Json on .NET 11, JSON reads the small and 32-record payloads faster; YamlLib reads the text payload faster. All three serialization timing comparisons have overlapping intervals, so this run does not resolve their ranking.',
        '- YamlLib allocates less than JSON on five of six typed operations on each runtime. Record serialization allocates 6,264 B versus JSON\'s 5,664 B, about 10.6% more.',
        '- These results describe the tested models and options on one machine. They do not prove universal YAML superiority, full feature equivalence, or a fresh comparison of the original Lib1 and Lib2 repositories.', '',
        'The overview chart uses a fixed YamlDotNet-on-.NET-10 reference of 100 for both runtimes. Its indices are ratios multiplied by 100; detailed speed ratios below retain the × notation. The tables here compare within each runtime, so their ratios can differ from the chart while using the same absolute measurements.', '', '## What was measured', '',
        'Three warmups and three measured iterations per case (one launch). Times are elapsed wall time per operation, including GC effects. `± Error` is BenchmarkDotNet\'s reported half-width of its 99.9% confidence interval. Large Error values are shown rather than hidden.',
        '', 'The interval check below is a conservative descriptive screen: separate intervals support a direction in this run; overlap is marked unresolved. It is not a formal paired significance test. Ratios and percentage changes are calculated from means and have no separately estimated confidence interval.']
    table(lines,['Metric','Available evidence','Interpretation'],[
        ['Elapsed time','Mean, Error, StdDev in reports','Measured per operation; lower is better.'],
        ['Managed allocation','BenchmarkDotNet MemoryDiagnoser','Bytes allocated per operation, including returned results. Not retained heap or peak memory.'],
        ['CPU model',env['cpu'],'Environment identification, not CPU utilization.'],
        ['CPU utilization / CPU time','Not recorded','No claim about CPU load, CPU-seconds, idle time, energy use or core saturation can be made.'],
        ['Peak process memory / working set','Not recorded','Allocation reductions cannot be interpreted as the same reduction in peak RAM.'],
        ['GC counts','Gen0/Gen1/Gen2 columns where emitted','Available in archived source CSVs; not a measurement of pause time.'],
    ])
    lines += ['## Run identity and environment', '']
    table(lines,['Item','Recorded value'],[
        ['Repository / branch', f'`{meta["repo"]}` / `{meta["branch"]}`'],
        ['Source snapshot associated with the measurements', f'`{meta["measurement_commit"]}`'],
        ['Provenance limit','The earlier dashboard recorded this commit after measurement. No before-run binary manifest was captured; exact binary-to-commit identity is not proven.'],
        ['Configured package version',meta['package_version']+' (source project reference, not a downloaded published package)'],
        ['Baseline package',meta['baseline_version']+'; local package, loaded in an isolated assembly context'],
        ['OS / SDK',env['os']+' / SDK '+env['sdk']],
        ['Measured runtimes',env['runtimes']],
        ['System.Text.Json',meta.get('json_versions','Framework assemblies; exact version not captured in this snapshot')],
        ['YamlDotNet',meta.get('yaml_version','18.1.0')],
        ['BenchmarkDotNet',', '.join(sorted(set(r['bdn'] for r in meta['reports'])))],
        ['Report timestamp range',meta['report_range']],
        ['Measurements','306 rows from 15 complete exports; no missing Mean/Error/allocation values. Includes repeated corpus runs, not 306 unique workloads.'],
        ['Run data SHA-256',f'`{meta["data_sha256"]}`'],
    ])
    lines += ['The generated source reports include GC mode. CPU frequency, temperature and background-system load were not continuously recorded. Modern runtime results do not measure the .NET Standard or .NET Framework package assets.', '',
        '## Typed object comparison', '',
        'Small contains one record in an envelope; Records contains 32; Text contains one record with repeated escaped Unicode text. YAML readers receive the same YAML; JSON receives JSON for equivalent CLR values. Serializers/options are reused and setup is excluded. JSON default escaping and output sizes differ, particularly for Unicode text. Setup checks the full returned model and verifies YAML output with YamlDotNet.', '',
        '**All times in the following tables are µs per operation, shown as mean ± reported Error.**']
    for runtime in ('.NET 10','.NET 11'):
        lines+=['',f'### {runtime}: elapsed time', '']
        values=[]
        for op in ('Deserialize','Serialize'):
            for shape in ('Small','Records','Text'):
                current=get(runtime,op,shape,'YamlLib'); ydn=get(runtime,op,shape,'YamlDotNet'); js=get(runtime,op,shape,'System.Text.Json')
                values.append([f'{op} / {shape}',duration(current),duration(ydn),duration(js),f'{ydn["mean"]/current["mean"]:.2f}×',evidence(current,js).replace('Comparator','JSON')])
        table(lines,['Operation / shape','YamlLib µs','YamlDotNet µs','JSON µs','YDN / YamlLib mean time','Timing vs JSON'],values)
        lines += [f'### {runtime}: managed allocation', '', 'All values are bytes per operation. Percentage changes are YamlLib relative to the named comparator; negative means lower allocation.']
        values=[]
        for op in ('Deserialize','Serialize'):
            for shape in ('Small','Records','Text'):
                c=get(runtime,op,shape,'YamlLib'); y=get(runtime,op,shape,'YamlDotNet'); j=get(runtime,op,shape,'System.Text.Json')
                values.append([f'{op} / {shape}',allocation(c),allocation(y),allocation(j),percent(y['allocated'],c['allocated']),percent(j['allocated'],c['allocated'])])
        table(lines,['Operation / shape','YamlLib','YamlDotNet','JSON','vs YamlDotNet','vs JSON'],values)
    lines+=['## .NET 10 to .NET 11', '', 'This compares separate jobs on the same machine, not a controlled attribution of a JIT/runtime change. Allocation is unchanged for YamlLib and JSON on these typed cases. Percentages describe the measured means; the interval column limits the timing conclusion.']
    for series in ('YamlLib','System.Text.Json'):
        lines += [f'### {series}', '']
        values=[]
        for op in ('Deserialize','Serialize'):
            for shape in ('Small','Records','Text'):
                a=get('.NET 10',op,shape,series); b=get('.NET 11',op,shape,series)
                verdict=evidence(b,a).replace('YamlLib','NET 11').replace('Comparator','NET 10')
                values.append([f'{op} / {shape}',duration(a),duration(b),percent(a['mean'],b['mean']),verdict])
        table(lines,['Operation / shape','.NET 10 µs','.NET 11 µs','Time change','Interval check'],values)
    lines+=['## Large typed YAML: .NET 10', '', 'Generated targets are 16, 64 and 128 MiB (actual UTF-8 input sizes: 16,843,188; 67,461,742; 134,999,224 bytes). The models include nested objects, lists, dictionaries, enums, dates, GUIDs and nullable scalar values. Setup checks cross-library round trips. Input limits are raised explicitly for these cases.', '',
        'Times below are **ms/op**; allocations are **MiB/op**. BenchmarkDotNet labels these allocation values MB but uses 1,048,576 bytes per MB. Allocation values are rounded by the source export; expanded byte counts would imply false precision.']
    values=[]
    for op in ('Deserialize','Serialize'):
        for size in ('16','64','128'):
            c=ix[('large','.NET 10',op,f'{size} MiB target','YamlLib')]; y=ix[('large','.NET 10',op,f'{size} MiB target','YamlDotNet')]
            values.append([f'{op} / {size} MiB',f'{number(c["mean"]/1e6)} ± {number(c["error"]/1e6)}',f'{number(y["mean"]/1e6)} ± {number(y["error"]/1e6)}',allocation(c),allocation(y),f'{y["mean"]/c["mean"]:.2f}×',evidence(c,y).replace('Comparator','YamlDotNet')])
    table(lines,['Operation / target','YamlLib ms','YamlDotNet ms','YamlLib allocation','YamlDotNet allocation','YDN / YamlLib mean time','Interval check'],values)
    lines+=['No .NET 11 large-input measurement is present. In particular, the 128 MiB YamlLib deserialization interval is very wide (383.70 ± 559.778 ms). Its point estimate must not be presented as a precisely established speed ratio.']
    lines+=['', '## Previous local package versus this source version', '', f'The matched cases compare `{meta["baseline_version"]}` with the source build on the same runtime/model/delegate boundary. Setup requires identical emitted YAML and equivalent deserialized values. Negative changes mean lower time or allocation. Error intervals are retained even where they swamp a small mean difference.']
    values=[]
    for runtime in ('.NET 10','.NET 11'):
        for op in ('Deserialize','Serialize'):
            for shape in ('Small','Records','Text'):
                old=ix[('matched',runtime,op,shape,'Previous package')]; new=ix[('matched',runtime,op,shape,'YamlLib')]
                values.append([runtime,f'{op} / {shape}',duration(old),duration(new),percent(old['mean'],new['mean']),f'{allocation(old)} → {allocation(new)}',percent(old['allocated'],new['allocated']),evidence(new,old).replace('Comparator','Previous package')])
    table(lines,['Runtime','Operation / shape','Previous µs','Current µs','Time change','Allocation','Alloc change','Interval check'],values)
    lines+=['### First-use cost', '', 'Each matched operation creates a serializer and performs the first serialization inside an already warmed process. This includes metadata/delegate setup, but does not measure process launch or application startup. Allocations here are KiB/op.']
    values=[]
    for runtime in ('.NET 10','.NET 11'):
        a=ix[('startup',runtime,'First serialize','Fresh serializer','Previous package')]; b=ix[('startup',runtime,'First serialize','Fresh serializer','YamlLib')]
        values.append([runtime,f'{number(a["mean"]/1e6)} ± {number(a["error"]/1e6)}',f'{number(b["mean"]/1e6)} ± {number(b["error"]/1e6)}',percent(a['mean'],b['mean']),f'{allocation(a)} → {allocation(b)}',percent(a['allocated'],b['allocated']),evidence(b,a).replace('Comparator','Previous package')])
    table(lines,['Runtime','Previous ms','Current ms','Time change','Allocation','Alloc change','Interval check'],values)
    lines+=['The current mean first-use time is higher while allocation is about 39% lower. Because the intervals overlap, this run does not precisely establish the size of the startup time penalty. Expression compilation is part of the current implementation; steady-state improvements do not remove its first-use cost.']
    lines+=['', '## Parser, real-world files and runtime snapshot', '', 'These suites use the current YamlLib project reference. `ParseYamlLib1` and `WriteYamlLib1` are historical method names; they do not mean this run loaded the old Lib1 repository. Semantic checks run before timing. Each workload differs in structure and size, so there is no single honest average speedup across them.']
    # Provide an identifiable, paired snapshot instead of an aggregate of unlike inputs.
    values=[]
    for runtime in ('.NET 10','.NET 11'):
        for op in ('Parse YAML','Emit YAML'):
            c=ix[('snapshot',runtime,op,'AppSettings / Large','YamlLib')]; y=ix[('snapshot',runtime,op,'AppSettings / Large','YamlDotNet')]
            values.append([runtime,op,duration(c),duration(y),allocation(c),allocation(y),f'{y["mean"]/c["mean"]:.2f}×'])
    table(lines,['Runtime','4,439-byte AppSettings fixture','YamlLib µs','YamlDotNet µs','YamlLib allocation','YamlDotNet allocation','YDN / YamlLib mean time'],values)
    lines+=[f'All 306 exported measurements, including every individual corpus and real-world sample, are in [the complete readable tables]({link(run_folder/"measurements.md",report_path)}). No CSV reading is required. The earlier corpus run is kept separate from later runtime reruns; repeats are not averaged.']
    lines+=['', '## Comparing future runs', '', 'Run snapshots are immutable. Reusing an ID with different measurement inputs is rejected. Reusing the same saved inputs produces the same data hash; it is not evidence that a fresh benchmark ran.', '', 'For a future completed run, use a new run ID and supply this snapshot to compare matching cases:', '', '```powershell', './tools/Write-PerformanceReport.ps1 -RunId RUN_ID -Compare docs/performance/runs/2026-12-03-short/results.json', '```', '', 'The command only reads saved results and writes Markdown. Comparison keys are suite, runtime, operation, workload and implementation. Added/removed cases are reported separately. The comparison preserves each run’s environment, runtime and source information; a numerical difference alone does not establish that the code change caused it.']
    if previous:
        prior=index(previous['rows']); current=index(rows); common=sorted(prior.keys()&current.keys())
        old_env=environment(Path(previous['_folder']))
        lines+=['',f'### Run change: {previous["meta"]["run_id"]} → {meta["run_id"]}', '', f'Matching cases: {len(common)}. Added: {len(current.keys()-prior.keys())}. Removed: {len(prior.keys()-current.keys())}.', '', f'Old data hash: `{previous["meta"]["data_sha256"]}`. New data hash: `{meta["data_sha256"]}`.']
        table(lines,['Context','Previous','Current'],[[k,str(old_env[k]),str(env[k])] for k in ('cpu','os','sdk','runtimes')])
        if previous['meta']['data_sha256']==meta['data_sha256']:
            lines+=['', '**Identical saved inputs: this is a regeneration, not an independent new measurement.**']
        lines+=['',f'Old source/package: `{previous["meta"]["measurement_commit"]}` / {previous["meta"]["package_version"]}; new: `{meta["measurement_commit"]}` / {meta["package_version"]}.', '', 'The complete delta table follows for matching cases. A different source revision, runtime patch, machine, GC mode or benchmark configuration can affect comparability.']
        values=[]
        for key in common:
            a,b=prior[key],current[key]
            values.append([SUITES[b['suite']][0],b['runtime'],b['operation']+' / '+b['workload'],b['series'],duration(a),duration(b),percent(a['mean'],b['mean']),allocation(a),allocation(b),percent(a['allocated'],b['allocated']),evidence(b,a).replace('YamlLib','New').replace('Comparator','Old')])
        table(lines,['Suite','Runtime','Case','Implementation','Old µs','New µs','Time change','Old alloc','New alloc','Alloc change','Interval check'],values)
        for title,keys,items in [('Added cases',current.keys()-prior.keys(),current),('Removed cases',prior.keys()-current.keys(),prior)]:
            if keys: table(lines,[title], [[' / '.join(k)] for k in sorted(keys)])
    lines+=['', '## Image review', '', 'The previous two chart images contain values consistent with the exports, but logarithmic axes compress the differences and timing bars overlap some labels. They are unsuitable as the sole evidence of a winning implementation. This report uses explicit units and values, computed ratios, visible uncertainty and source fingerprints. No new image generation is necessary.']
    lines+=['', '## Limits of the conclusion', '',
        '- The results do not measure CPU utilization, CPU time, peak/retained memory, power consumption, concurrency scalability or tail latency.',
        '- These reports do not establish full YAML feature parity, a universal fastest-library claim, original Lib1-versus-Lib2 superiority, or performance of the configuration-file provider.',
        '- JSON uses different syntax and escaping. The text-heavy comparison must not be described as a controlled parser-only comparison.',
        '- Setup, fixture generation and most first-use work are excluded from throughput timings. First-use cost is reported separately.',
        '- Three measured iterations and one launch are limited evidence for small percentage changes. A longer targeted run is needed before making precise claims about close results.',
        '- Full performance measurement of this matrix cannot fit a 30-second budget: a single 128 MiB YamlDotNet operation takes about three seconds before warmups, repeated iterations, process builds and other cases. Regenerating this report from saved results takes seconds and runs no benchmarks.', '',
        '## Auditable sources', '', f'[Normalized immutable run snapshot]({link(run_folder/"results.json",report_path)}) contains all values and source hashes. Generated BenchmarkDotNet Markdown reports retain the environment and statistics. The source CSVs are archived for audit, but the complete readable tables above contain their relevant values.']
    values=[]
    for source in meta['reports']:
        md=run_folder/'sources'/source['path'].replace('artifacts/','',1).replace('-report.csv','-report-github.md')
        csv_path=run_folder/'sources'/source['path'].replace('artifacts/','',1)
        values.append([f'[{source["path"]}]({link(md,report_path)})',source['rows'],source['bdn'],f'`{source["sha256"]}`',f'[CSV]({link(csv_path,report_path)})'])
    table(lines,['Report','Cases','BDN','CSV SHA-256','Raw source'],values)
    lines+=['The CSV hashes demonstrate which exported values were used and detect later changes. They are not independent certification of the benchmark implementation or a replacement for run-time binary provenance.']
    return '\n'.join(lines)+'\n'


def main():
    started=time.perf_counter()
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--repo',type=Path,default=Path(__file__).resolve().parents[2])
    parser.add_argument('--run-id',default='2026-12-03-short')
    parser.add_argument('--compare',type=Path)
    parser.add_argument('--appendix-only',action='store_true',help='Keep the current quick-run overview and images unchanged.')
    args=parser.parse_args()
    if not re.fullmatch(r'[A-Za-z0-9][A-Za-z0-9._-]{0,80}',args.run_id): raise ValueError('Run ID must be a short filename-safe identifier.')
    root=args.repo.resolve(); base=root/'docs'/'performance'; run=base/'runs'/args.run_id
    if (base/'quick-latest.json').exists(): args.appendix_only=True
    rows,reports=load(root,run)
    fingerprint=digest({'measurements':[{k:v for k,v in r.items() if k!='report'} for r in rows], 'sources':[(r['path'],r['sha256']) for r in reports]})
    destination=run/'results.json'
    if destination.exists():
        snapshot=json.loads(destination.read_text(encoding='utf-8'))
        if snapshot['meta']['data_sha256']!=fingerprint: raise ValueError(f'Run ID {args.run_id} already identifies different results. Use a new --run-id; old evidence will not be overwritten.')
    else:
        capture=root/'artifacts'/'performance-dashboard'/'data.json'
        captured=json.loads(capture.read_text(encoding='utf-8')) if capture.exists() else {}
        captured_hashes={r['path']:r['sha256'] for r in captured.get('reports',[])}
        source_commit=captured.get('meta',{}).get('commit','not recorded') if captured_hashes=={r['path']:r['sha256'] for r in reports} else 'not recorded'
        props=ET.parse(root/'Directory.Build.props').getroot()
        version=props.findtext('.//VersionPrefix','unknown')+'-'+props.findtext('.//VersionSuffix','unknown')
        baseline=root/'artifacts'/'local-nuget-feed'/'YamlLib.0.1.0-preview.4.nupkg'
        baseline_version='not available'
        if baseline.exists():
            with zipfile.ZipFile(baseline) as archive:
                spec=ET.fromstring(archive.read(next(n for n in archive.namelist() if n.endswith('.nuspec'))))
                baseline_version=next(e.text for e in spec.iter() if e.tag.rsplit('}',1)[-1]=='version')
        meta=dict(run_id=args.run_id,repo=str(root),branch=git(root,'branch','--show-current'),measurement_commit=source_commit,package_version=version,baseline_version=baseline_version,baseline_sha256=hashlib.sha256(baseline.read_bytes()).hexdigest() if baseline.exists() else None,report_range=min(r['modified'] for r in reports)+' through '+max(r['modified'] for r in reports),data_sha256=fingerprint,reports=reports)
        meta['yaml_version']=next(n.get('Version') for n in ET.parse(root/'benchmarks/YamlLib.TypedBenchmarks/YamlLib.TypedBenchmarks.csproj').getroot().iter('PackageReference') if n.get('Include')=='YamlDotNet')
        meta['json_versions']='Not captured in this snapshot; framework assemblies were used.'
        snapshot={'meta':meta,'rows':rows}
        run.mkdir(parents=True,exist_ok=True)
        for report in reports:
            src=root/report['path']; target=run/'sources'/report['path'].replace('artifacts/','',1)
            target.parent.mkdir(parents=True,exist_ok=True); shutil.copyfile(src,target)
            md=src.with_name(src.name.replace('-report.csv','-report-github.md'))
            shutil.copyfile(md,target.with_name(target.name.replace('-report.csv','-report-github.md')))
        destination.write_text(json.dumps(snapshot,ensure_ascii=False,sort_keys=True,allow_nan=False,indent=2)+'\n',encoding='utf-8')
    previous=json.loads(args.compare.read_text(encoding='utf-8')) if args.compare else None
    if previous is not None: previous['_folder']=str(args.compare.resolve().parent)
    measurements=['# Complete recorded measurements','',f'Run `{args.run_id}`. Elapsed time in µs/op; Error is the reported 99.9% interval half-width. Allocation units are shown explicitly. These are all exported measurements, including repetitions, not independent unique workloads.']
    for suite,(title,_,count) in SUITES.items():
        measurements+=['',f'## {title}', '']
        table(measurements,['Runtime','Operation','Workload','Implementation','Mean ± Error (µs/op)','Allocation/op'],[[r['runtime'],r['operation'],r['workload'],r['series'],duration(r),allocation(r)] for r in rows if r['suite']==suite])
    (run/'measurements.md').write_text('\n'.join(measurements).rstrip()+'\n',encoding='utf-8')
    for report_path in (base/'details.md',run/'REPORT.md'):
        report_path.write_text(describe(snapshot['meta'],snapshot['rows'],report_path,run,previous),encoding='utf-8')
    if not args.appendix_only: (base/'latest.md').write_text(simple_summary(snapshot['meta'],snapshot['rows'],base/'latest.md',base/'details.md',run,previous),encoding='utf-8')
    print(f'{base / ("details.md" if args.appendix_only else "latest.md")}\nRun: {args.run_id}; {len(rows)} recorded measurements; no benchmarks executed.\nReport generation: {time.perf_counter()-started:.2f} seconds.')

if __name__=='__main__':
    try: main()
    except (OSError,ValueError,KeyError,StopIteration) as error:
        print(f'error: {error}',file=sys.stderr);sys.exit(2)
