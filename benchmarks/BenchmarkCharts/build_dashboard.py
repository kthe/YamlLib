#!/usr/bin/env python3
"""Build an offline visual dashboard from the complete current-* benchmark reports."""
from __future__ import annotations
import argparse, csv, hashlib, html, json, math, os, re, subprocess
from datetime import datetime
from pathlib import Path
from urllib.parse import quote
import plot_benchmarks as charts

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
            mean, error, alloc = charts.to_ns(row['Mean']), charts.to_ns(row['Error']), charts.to_bytes(row['Allocated'])
            if not all(math.isfinite(x) and x >= 0 for x in (mean, error, alloc)) or mean <= 0:
                raise ValueError(f'Invalid measurement: {key}')
            result.append(dict(suite=suite, runtime=runtime, operation=op, workload=workload, series=series, mean=mean, error=error, allocated=alloc, report=source, method=method))
    if len(result) != 306:
        raise ValueError(f'Expected 306 total measurements; found {len(result)}')
    return result, reports

def images(root, output, data):
    # Reuse the repository chart engine/templates. Normalize only Runtime=Default
    # using the generated report's verified .NET 10 host context.
    links = []
    for suite in ('typed', 'large', 'snapshot', 'matched'):
        config = json.loads((Path(__file__).parent / SUITES[suite][1]).read_text(encoding='utf-8'))
        rows = [r for r in data if r['suite'] == suite]
        if suite == 'large':
            config['runtimes'] = ['.NET 10']
            config['allocation_unit'] = 'MiB'
            config['subtitle'] = 'Generated 16, 64 and 128 MiB typed YAML inputs · .NET 10'
            config['run_details'] = 'BenchmarkDotNet ShortRun · 3 warmups + 3 measured iterations · Ryzen 5 5600X / Windows 11'
        config['footer'] = 'Lower is better. Reported 99.9% timing intervals shown; 3-iteration ShortRun estimates. JSON uses a different format.' if suite == 'typed' else 'Lower is better. Reported 99.9% timing intervals shown; 3-iteration ShortRun estimates.'
        # ShortRun intervals can extend below zero; a zero-based axis clips that
        # unphysical end while the full reported Error remains in the dashboard.
        values = {}
        for r in rows:
            if suite in ('typed', 'matched'):
                operation = {'Deserialize': 'Read', 'Serialize': 'Write'}[r['operation']]
                series = {'YamlLib': 'YamlLib', 'YamlDotNet': 'YamlDotNet', 'System.Text.Json': 'Json'}[r['series']] if suite == 'typed' else 'Before' if r['series'] == 'Previous package' else 'After'
                workload = r['workload']
            elif suite == 'large':
                operation, series, workload = r['operation'], 'Lib' if r['series'] == 'YamlLib' else 'DotNet', r['workload'].split()[0]
            else:
                operation, series, workload = 'Parse' if r['operation'] == 'Parse YAML' else 'Write', 'Lib1' if r['series'] == 'YamlLib' else 'DotNet', config['workload_constant']
            values[(r['runtime'], operation, workload, series)] = r['mean'], r['error'], r['allocated']
        charts.plot(values, config, output / f'{suite}.png', 155)
        links.append({'suite': suite, 'time': f'{suite}-time.png', 'allocation': f'{suite}-allocation.png'})
    return links

PAGE = r'''<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>YamlLib performance results</title>
<style>
:root {color-scheme:light; --blue:#2468c9;--orange:#da771e;--ink:#17243a;--muted:#516079;--border:#dce3ed}*{box-sizing:border-box}body{margin:0;background:#f4f6fb;color:var(--ink);font:15px/1.6 system-ui,Segoe UI,sans-serif}main{max-width:1280px;margin:auto;padding:36px 26px}h1{font-size:38px;letter-spacing:-1px;margin:6px 0}h2{font-size:22px;margin:0 0 12px}h3{margin:0;font-size:17px}p{margin:7px 0}.eyebrow{font-size:12px;letter-spacing:1.6px;text-transform:uppercase;color:var(--blue);font-weight:750}.muted{color:var(--muted)}.banner{padding:16px 20px;background:#fff2d6;border-left:4px solid #d48714;border-radius:6px;margin:20px 0}.stats{display:grid;grid-template-columns:repeat(4,1fr);gap:14px;margin:24px 0}.stat,.panel,.card{background:white;border:1px solid var(--border);border-radius:12px;padding:20px}.stat b{display:block;font-size:26px}.stat span{color:var(--muted);font-size:13px}.panel{margin:20px 0}.filters{display:flex;flex-wrap:wrap;gap:14px;align-items:end}label{font-size:12px;font-weight:650;display:grid;gap:6px;min-width:132px}select,input{font:14px system-ui;padding:10px 12px;border:1px solid #b9c5d6;border-radius:6px;background:white;color:var(--ink)}#search{min-width:230px}.legend{display:flex;flex-wrap:wrap;gap:20px;margin-top:18px;font-size:13px}.legend i{width:11px;height:11px;border-radius:3px;display:inline-block;margin-right:6px}#cards{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:16px}.cardhead{margin-bottom:18px}.small{font-size:12px;color:var(--muted)}.barrow{margin:12px 0}.barlabel{display:flex;justify-content:space-between;gap:10px;font-size:13px}.track{height:16px;margin-top:5px;background:#edf1f7;border-radius:3px;position:relative}.fill{height:100%;border-radius:3px;min-width:2px}.err{position:absolute;height:2px;background:#17243a;top:7px;pointer-events:none}.err:before,.err:after{content:'';position:absolute;top:-3px;height:8px;width:1px;background:#17243a}.err:after{right:0}.insight{margin-top:16px;padding-top:10px;border-top:1px solid var(--border);font-size:12px;color:var(--muted)}.tablewrap{overflow:auto;max-height:520px}table{border-collapse:collapse;width:100%;font-size:13px}th,td{text-align:left;padding:10px;border-bottom:1px solid var(--border);white-space:nowrap}th{position:sticky;top:0;background:#edf2f9;z-index:1}.numeric{font-variant-numeric:tabular-nums}a{color:#1556ac;text-underline-offset:3px}.downloads{display:flex;gap:12px;flex-wrap:wrap}.downloads a{display:block;padding:9px 14px;border:1px solid #b9c5d6;border-radius:6px;text-decoration:none}.source{font-family:ui-monospace,Consolas,monospace;font-size:12px;overflow-wrap:anywhere}details{margin:14px 0}summary{cursor:pointer;font-weight:650}.runtimepill{font-size:11px;background:#edf2fa;padding:3px 8px;border-radius:8px;margin-right:7px}.count{margin:18px 0 10px}.noresult{grid-column:1/-1;padding:30px;text-align:center}.printshots img{max-width:100%;border-radius:8px}.printshots{margin-top:20px}@media(max-width:800px){main{padding:22px 14px}h1{font-size:29px}#cards{grid-template-columns:1fr}.stats{grid-template-columns:1fr 1fr}.filters label{flex:1}select,input{max-width:100%}}@media print{.filters,.downloads{display:none}.tablewrap{max-height:none}.card{break-inside:avoid}body{background:white}}
</style></head><body><main>
<div class="eyebrow">YamlLib · Local benchmark evidence</div><h1>Performance you can inspect</h1>
<p class="muted">Time, managed allocation and runtime comparisons. Select a workload to compare measured results side by side.</p>
<div class="stats"><div class="stat"><b>306</b><span>Measurements validated</span></div><div class="stat"><b>15</b><span>Complete reports</span></div><div class="stat"><b>.NET 10 / 11</b><span>Typed and parser comparisons</span></div><div class="stat"><b>16–128 MiB</b><span>Large inputs · .NET 10 only</span></div></div>
<div class="banner"><b>Directional ShortRun results.</b> Three measured iterations per case on one Windows / Ryzen 5 5600X machine. Wide timing intervals mean small differences are uncertain. Allocations are bytes per operation, including the returned result; they are not peak process memory. JSON uses a different format and escaping policy.</div>
<section class="panel"><div class="filters"><label>Benchmark family<select id="suite"></select></label><label>Runtime<select id="runtime"></select></label><label>Operation<select id="operation"></select></label><label>Chart metric<select id="metric"><option value="mean">Elapsed time</option><option value="allocated">Allocated memory</option></select></label><label>Find a workload<input id="search" type="search" placeholder="Small, 128 MiB, Kubernetes…"></label></div>
<div class="legend"><span><i style="background:#2468c9"></i>YamlLib</span><span><i style="background:#da771e"></i>YamlDotNet</span><span><i style="background:#65718a"></i>System.Text.Json</span><span><i style="background:#9360bd"></i>Previous package</span></div><p class="small" id="familyNote"></p></section>
<p class="count muted" id="count" role="status" aria-live="polite"></p><div id="cards"></div>
<section class="panel"><h2>Values behind the charts</h2><p class="small">The same filters apply here. Error is BenchmarkDotNet's reported half-width of its 99.9% confidence interval. Source links open the generated report.</p><div class="tablewrap"><table><thead><tr><th>Runtime</th><th>Operation</th><th>Workload</th><th>Implementation</th><th>Mean</th><th>± Error</th><th>Allocated</th><th>Source</th></tr></thead><tbody id="values"></tbody></table></div></section>
<section class="panel"><h2>Download or share a chart</h2><p>Time and allocation images use the existing repository chart engine. The interactive page includes every completed report.</p><div id="downloads" class="downloads"></div><details class="printshots"><summary>Preview the typed time and allocation charts</summary><img src="typed-time.png" alt="Typed serialization time across .NET 10 and 11"><img src="typed-allocation.png" alt="Typed serialization managed allocations across .NET 10 and 11"></details></section>
<section class="panel"><h2>What this run covers</h2><p>Typed reads/writes compare YamlLib, YamlDotNet 18.1.0 and System.Text.Json. Parser/emitter reports compare the current YamlLib project with YamlDotNet. <b>YamlLib1 is a historical benchmark method label</b>; those methods reference this repo's current YamlLib project. These reports do not rerun both original competition folders.</p><p>Real-world files and large typed inputs have .NET 10 results only. The runtime snapshot and corpus suites compare .NET 10 and 11. First serialization creates a serializer per call inside a warmed process; it is not complete process startup. The standalone first-use result is kept separate from the paired baseline result.</p><p class="small">Parsing/serialization feature coverage differs between libraries. Generated large inputs raise the configured input limit. Configuration-file provider performance, UTF-8 APIs, source-generated JSON, full conformance, peak memory and AOT performance are outside these results.</p><details><summary>Run provenance and all source reports</summary><p id="provenance" class="source"></p><div class="tablewrap"><table><thead><tr><th>Suite / source</th><th>Cases</th><th>Report time</th><th>BenchmarkDotNet</th></tr></thead><tbody id="reports"></tbody></table></div></details><p><a href="summary.md">Written summary</a> · <a href="data.json">Normalized measurements and source hashes</a></p></section>
</main><script id="benchmark-data" type="application/json">__DATA__</script><script>
'use strict';
const payload=JSON.parse(document.getElementById('benchmark-data').textContent),rows=payload.rows;
const $=id=>document.getElementById(id),esc=x=>String(x).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const colors={'YamlLib':'#2468c9','YamlDotNet':'#da771e','System.Text.Json':'#65718a','Previous package':'#9360bd'};
const times=n=>n>=1e9?(n/1e9).toFixed(3)+' s':n>=1e6?(n/1e6).toFixed(3)+' ms':n>=1e3?(n/1e3).toFixed(3)+' µs':n.toFixed(1)+' ns';
const bytes=n=>n>=1048576?(n/1048576).toFixed(2)+' MiB':n>=1024?(n/1024).toFixed(2)+' KiB':n.toFixed(0)+' B';
const notes={typed:'Small = 1 record; Records = 32 records; Text = escaped Unicode text. Serializers and options reused. Setup excluded. JSON default escaping differs from YAML.',large:'Generated complex typed objects, 16 / 64 / 128 MiB targets. .NET 10 only. Source text and expected models are prepared outside timing.',realworld:'Ten Azure Pipelines, Kubernetes, AppVeyor and synthetic stress files. .NET 10 only. Truncated names are preserved exactly from BenchmarkDotNet.',corpus:'15 generated fixtures × parse/emit × two libraries × two runtimes. Select one runtime for a shorter view.',snapshot:'One 4,439-byte AppSettings fixture. Select both runtimes to inspect .NET version differences.',matched:'Previous package is the unchanged baseline.nupkg loaded into an isolated assembly context; current is this repo. Compare within each workload/runtime.',startup:'Fresh serializer per operation, warmed process. Paired baseline/current; runtime compilation cost included.',first:'Standalone first-serialization check. No paired baseline in this suite.',initial:'Earlier .NET 10 run of the same corpus. Kept separate from the later runtime rerun; repetitions are not averaged.'};
$('suite').innerHTML=Object.entries(payload.suites).map(([id,s])=>`<option value="${id}">${esc(s)}</option>`).join('');
function options(el,values){const prev=el.value;el.innerHTML='<option value="all">All</option>'+values.map(v=>`<option>${esc(v)}</option>`).join('');if(values.includes(prev))el.value=prev;}
function refreshControls(){const available=rows.filter(r=>r.suite===$('suite').value);options($('runtime'),[...new Set(available.map(r=>r.runtime))].sort());options($('operation'),[...new Set(available.map(r=>r.operation))]);}
function render(){const suite=$('suite').value,metric=$('metric').value,search=$('search').value.toLowerCase();const selected=rows.filter(r=>r.suite===suite&&($('runtime').value==='all'||r.runtime===$('runtime').value)&&($('operation').value==='all'||r.operation===$('operation').value)&&`${r.workload} ${r.operation} ${r.series}`.toLowerCase().includes(search));
const grouped=new Map;for(const row of selected){const k=[row.runtime,row.operation,row.workload].join('|');if(!grouped.has(k))grouped.set(k,[]);grouped.get(k).push(row);}
$('familyNote').textContent=notes[suite];$('count').textContent=`${grouped.size} comparisons · ${selected.length} measurements · ${metric==='mean'?'Time per operation':'Managed bytes per operation'} · Lower values are better`;
$('cards').innerHTML=[...grouped.values()].map(group=>{group.sort((a,b)=>['YamlLib','YamlDotNet','System.Text.Json','Previous package'].indexOf(a.series)-['YamlLib','YamlDotNet','System.Text.Json','Previous package'].indexOf(b.series));const m=group[0];const max=Math.max(...group.map(r=>r[metric]+(metric==='mean'?r.error:0))),fmt=metric==='mean'?times:bytes;const bars=group.map(r=>{const left=100*Math.max(0,r.mean-r.error)/max,right=100*(r.mean+r.error)/max;return `<div class="barrow"><div class="barlabel"><span>${esc(r.series)}</span><b class="numeric">${fmt(r[metric])}</b></div><div class="track" title="${esc(r.series)}: ${fmt(r[metric])}${metric==='mean'?' ± '+times(r.error):''}"><div class="fill" style="width:${100*r[metric]/max}%;background:${colors[r.series]}"></div>${metric==='mean'?`<div class="err" style="left:${left}%;width:${right-left}%"></div>`:''}</div></div>`;}).join('');let insight='';const current=group.find(r=>r.series==='YamlLib'),base=group.find(r=>r.series==='YamlDotNet')||group.find(r=>r.series==='Previous package');if(current&&base){const ratio=base[metric]/current[metric];insight=metric==='allocated'?`${Math.abs(100*(1-current.allocated/base.allocated)).toFixed(1)}% ${current.allocated<=base.allocated?'less':'more'} allocation vs ${esc(base.series)}.`:`Ratio of means: ${ratio.toFixed(2)}× (${esc(base.series)} time ÷ YamlLib time).`;if(metric==='mean'&&current.mean-current.error<=base.mean+base.error&&base.mean-base.error<=current.mean+current.error)insight+=' Reported timing intervals overlap; no clear ranking.';}return `<article class="card"><div class="cardhead"><span class="runtimepill">${esc(m.runtime)}</span><span class="small">${esc(m.operation)}</span><h3>${esc(m.workload)}</h3></div>${bars}${insight?`<div class="insight">${insight}</div>`:''}</article>`;}).join('')||'<div class="panel noresult">No workloads match these filters.</div>';
$('values').innerHTML=selected.map(r=>`<tr><td>${esc(r.runtime)}</td><td>${esc(r.operation)}</td><td>${esc(r.workload)}</td><td>${esc(r.series)}</td><td class="numeric">${times(r.mean)}</td><td class="numeric">${times(r.error)}</td><td class="numeric">${bytes(r.allocated)}</td><td><a href="${r.report}">Report</a></td></tr>`).join('');}
$('suite').addEventListener('change',()=>{refreshControls();render();});for(const id of ['runtime','operation','metric'])$(id).addEventListener('change',render);$('search').addEventListener('input',render);
$('downloads').innerHTML=payload.charts.map(c=>`<a href="${c.time}">${esc(payload.suites[c.suite])} · time PNG</a><a href="${c.allocation}">${esc(payload.suites[c.suite])} · memory PNG</a>`).join('');
$('reports').innerHTML=payload.reports.map(r=>`<tr><td><a href="${r.report}">${esc(r.path)}</a></td><td>${r.rows}</td><td>${esc(r.modified)}</td><td>${esc(r.bdn)}</td></tr>`).join('');$('provenance').textContent=`Repository: ${payload.meta.repo}\nBranch: ${payload.meta.branch}\nCommit: ${payload.meta.commit}\nDashboard generated: ${payload.meta.generated}\nWorktree status at generation: ${payload.meta.status}\nBaseline: ${payload.meta.baseline}\nReport dates: ${payload.meta.range}`;
const params=new URLSearchParams(location.search);if(payload.suites[params.get('suite')])$('suite').value=params.get('suite');refreshControls();$('runtime').value=params.get('runtime')||($('suite').value==='typed'?'.NET 11':'all');if(!$('runtime').value)$('runtime').value='all';if(['mean','allocated'].includes(params.get('metric')))$('metric').value=params.get('metric');render();
</script></body></html>'''

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--repo', type=Path, default=Path(__file__).resolve().parents[2])
    parser.add_argument('--output', type=Path)
    args=parser.parse_args()
    root=args.repo.resolve(); output=(args.output or root/'artifacts'/'performance-dashboard').resolve()
    output.mkdir(parents=True, exist_ok=True)
    data,reports=load(root, output)
    for suite, (_,_,count) in SUITES.items():
        if sum(r['suite']==suite for r in data)!=count: raise ValueError(f'Invalid suite count for {suite}')
    links=images(root,output,data)
    baseline=root/'artifacts'/'local-nuget-feed'/'YamlLib.0.1.0-preview.4.nupkg'
    baseline_description=baseline.name+' sha256='+hashlib.sha256(baseline.read_bytes()).hexdigest() if baseline.exists() else 'baseline.nupkg; historical path no longer present'
    meta=dict(repo=str(root),branch=git(root,'branch','--show-current'),commit=git(root,'rev-parse','HEAD'),status=git(root,'status','--short'),generated=datetime.now().astimezone().isoformat(),baseline=baseline_description,range=min(r['modified'] for r in reports)+' through '+max(r['modified'] for r in reports))
    payload=dict(meta=meta,rows=data,reports=reports,charts=links,suites={k:v[0] for k,v in SUITES.items()})
    packed=json.dumps(payload,ensure_ascii=False,allow_nan=False)
    (output/'data.json').write_text(packed,encoding='utf-8')
    (output/'index.html').write_text(PAGE.replace('__DATA__',packed.replace('<','\\u003c')),encoding='utf-8')
    summary=['# YamlLib performance dashboard','', '[Open the interactive dashboard](index.html)', '',f'Source worktree: `{meta["repo"]}` · branch `{meta["branch"]}` · commit `{meta["commit"]}`.','', '306 measurements from 15 complete reports. Three measured iterations per case; estimates are directional. Compare workload, runtime and operation separately. Allocations are per operation, not peak resident memory.','', '| Suite | Measurements |','| --- | ---: |']
    summary += [f'| {label} | {count} |' for label,_,count in SUITES.values()]
    summary+=['','## Typed results (.NET 11)','', '| Operation / workload | Implementation | Mean | Error | Allocation |','| --- | --- | ---: | ---: | ---: |']
    for r in data:
        if r['suite']=='typed' and r['runtime']=='.NET 11': summary.append(f'| {r["operation"]} / {r["workload"]} | {r["series"]} | {r["mean"]/1000:.3f} µs | ± {r["error"]/1000:.3f} µs | {r["allocated"]:,.0f} B |')
    summary+=['', 'Real-world and large-input results are .NET 10 only. Parser methods named YamlLib1 use the current project; these are not a new original-Lib1/Lib2 competition. JSON is a cross-format reference; its default escaping differs. Source hashes and generated-report links are in data.json.','', 'The package-provider, full YAML conformance, NativeAOT performance and peak memory are not measured by this run.']
    (output/'summary.md').write_text('\n'.join(summary)+'\n',encoding='utf-8')
    print(f'{output / "index.html"}\nValidated {len(data)} measurements; {len(reports)} reports; {len(links)*2} PNG charts.')

if __name__=='__main__':
    main()