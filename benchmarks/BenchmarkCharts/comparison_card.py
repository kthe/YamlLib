"""One audience-facing comparison chart, with SVG source and a cached PNG preview."""
from __future__ import annotations
from html import escape
import hashlib, json, os, shutil, subprocess, tempfile, time
from pathlib import Path
from urllib.parse import quote

COLORS={'YamlLib':'#1f66c2','YamlDotNet':'#cd741f','System.Text.Json':'#277d76'}
LIBRARY_NAMES={'YamlLib':'YamlLib','YamlDotNet':'YamlDotNet','System.Text.Json':'JSON'}
CONFIGURATIONS=[('Small','Configuration · 9 values','5 numbers, 2 on/off values and 2 text values'),('Records','Configuration · 195 values','129 numbers, 33 on/off values and 33 text values'),('Text','Configuration + 3,120 text characters','9 values; one text value contains quotes, Japanese text and line breaks')]
LARGE=[('16','16.1 MiB YAML','4,604 generated records'),('64','64.3 MiB YAML','18,416 generated records'),('128','128.7 MiB YAML','36,832 generated records')]
SAMPLES=[('k8s-configmap','Kubernetes · ConfigMap','184-byte YAML file','k8s-configmap.yml'),('k8s-deployment','Kubernetes · Deployment','398-byte YAML file','k8s-deployment.yml'),('k8s-deployment-scale','Kubernetes · scaled Deployment','381-byte YAML file','k8s-deployment-scale.yml'),('k8s-service','Kubernetes · Service','238-byte YAML file','k8s-service.yml'),('appveyor-benchmark','AppVeyor configuration','1,187-byte YAML file','appveyor-benchmark.yml'),('azure(...)otnet [22]','Azure Pipelines · .NET build','625-byte YAML file','azure-pipelines-dotnet.yml'),('azure(...)nimal [23]','Azure Pipelines · minimal','198-byte YAML file','azure-pipelines-minimal.yml'),('azure(...)stage [26]','Azure Pipelines · multiple stages','999-byte YAML file','azure-pipelines-multistage.yml'),('bench(...)ences [26]','Synthetic · nested lists','903-byte YAML file','benchmark-nested-sequences.yml'),('bench(...)pping [22]','Synthetic · wide settings map','866-byte YAML file','benchmark-wide-mapping.yml')]


def lookup(rows):
    return {(r['suite'],r['runtime'],r['operation'],r['workload'],r['series']):r for r in rows}


def overlap(a,b):
    return not(a['mean']+a['error']<b['mean']-b['error'] or b['mean']+b['error']<a['mean']-a['error'])


def relative(target, source):
    return quote(os.path.relpath(target,source.parent).replace('\\','/'),safe='/.-')


def table(lines,columns,values):
    lines.extend(['','| '+' | '.join(columns)+' |','| '+' | '.join('---' for _ in columns)+' |'])
    lines.extend('| '+' | '.join(str(v) for v in row)+' |' for row in values)
    lines.append('')


def chart_data(rows):
    ix=lookup(rows); groups=[]
    for key,label,description in CONFIGURATIONS:
        group=dict(suite='typed',key=key,label=label,description=description,libraries=('YamlDotNet','YamlLib','System.Text.Json'),read='Deserialize',write='Serialize',rows=[])
        groups.append(group)
    for key,label,description in LARGE:
        groups.append(dict(suite='large',key=key+' MiB target',label=label,description=description,libraries=('YamlDotNet','YamlLib'),read='Deserialize',write='Serialize',rows=[]))
    for key,label,description,_ in SAMPLES:
        groups.append(dict(suite='realworld',key=key,label=label,description=description,libraries=('YamlDotNet','YamlLib'),read='Parse YAML',write='Emit YAML',rows=[]))
    for g in groups:
        refs={op:ix[(g['suite'],'.NET 10',g[op],g['key'],'YamlDotNet')] for op in ('read','write')}
        for library in g['libraries']:
            for runtime in ('.NET 10','.NET 11'):
                if (g['suite'],runtime,g['read'],g['key'],library) not in ix: continue
                record={'library':library,'runtime':runtime,'cells':[]}
                for operation in ('read','write'):
                    r=ix[(g['suite'],runtime,g[operation],g['key'],library)]; ref=refs[operation]
                    uncertain=max(r['error']/r['mean'],ref['error']/ref['mean'])>=.5
                    if library=='YamlDotNet' and runtime=='.NET 10': uncertain=False
                    if g['suite']=='typed' and library!='YamlDotNet':
                        other=ix[(g['suite'],runtime,g[operation],g['key'],'System.Text.Json' if library=='YamlLib' else 'YamlLib')]
                        uncertain=uncertain or overlap(r,other)
                    record['cells'].extend([dict(value=ref['mean']/r['mean'],metric='speed',uncertain=uncertain,actual=r['mean']),dict(value=r['allocated']/ref['allocated'],metric='allocation',uncertain=False,actual=r['allocated'])])
                g['rows'].append(record)

    return groups


from comparison_bars import write_chart


def png_preview(svg,png,width,height):
    stamp=png.with_suffix('.render.json'); svg_hash=hashlib.sha256(svg.read_bytes()).hexdigest()
    if stamp.exists() and png.exists():
        old=json.loads(stamp.read_text(encoding='utf-8'))
        if old.get('svg_sha256')==svg_hash and old.get('png_sha256')==hashlib.sha256(png.read_bytes()).hexdigest(): return
    candidates=[shutil.which(n) for n in ('chromium','chromium-browser','google-chrome','chrome','msedge')]
    if os.name=='nt': candidates+=['C:/Program Files/Google/Chrome/Application/chrome.exe','C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe']
    browser=next((str(p) for p in candidates if p and Path(p).exists()),None)
    if browser is None: raise ValueError('PNG preview needs Chrome/Edge/Chromium once. The SVG has been written; cached PNGs need no browser.')
    with tempfile.TemporaryDirectory(prefix='yaml-report-',ignore_cleanup_errors=True) as tmp:
        shot=Path(tmp)/'chart.png'
        args=[browser,'--headless=new','--disable-gpu','--no-first-run','--no-default-browser-check','--hide-scrollbars','--force-device-scale-factor=1',f'--user-data-dir={Path(tmp)/"profile"}',f'--window-size={width},{height+20}',f'--screenshot={shot}',svg.resolve().as_uri()]
        p=subprocess.Popen(args,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
        deadline=time.monotonic()+18
        while time.monotonic()<deadline:
            try:
                data=shot.read_bytes()
                if data.startswith(b'\x89PNG') and data[-8:-4]==b'IEND':
                    png.write_bytes(data); break
            except OSError: pass
            time.sleep(.15)
        else:
            p.terminate(); raise ValueError('Timed out rendering PNG; the SVG source is available.')
    stamp.write_text(json.dumps(dict(svg_sha256=svg_hash,png_sha256=hashlib.sha256(png.read_bytes()).hexdigest()),indent=2)+'\n',encoding='utf-8')


def summary(meta,rows,path,details,run,previous=None):
    base=path.parent; groups=chart_data(rows)
    width,height,evidence=write_chart(groups,base/'comparison.svg',meta['run_id'])
    png_preview(base/'comparison.svg',base/'comparison.png',width,height)
    (base/'comparison-values.json').write_text(json.dumps(evidence,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    lines=['# YamlLib: strengths and trade-offs','',
        '**For the YAML workloads we measured, YamlLib takes less time and allocates fewer bytes than YamlDotNet. It does not beat JSON on every task.**','',
        '| What you need | What these tests say |','| --- | --- |',
        '| Read and write YAML efficiently | A strength across the measured settings, large documents and sample YAML files. |',
        '| Fast reads of configuration with 9 or 195 values | JSON was faster on .NET 11. |',
        '| Low allocation | YamlLib allocates less than JSON in 5 of 6 typed tasks; JSON allocates less when writing 195 values. |',
        '| A guaranteed .NET 11 speed improvement | Not established for YamlLib by this short run. |','',
        '## One figure: reading and writing, speed and allocation','',
        '**The reference is fixed: YamlDotNet on .NET 10 = 100 for each scenario.** Both .NET versions use that same reference. Every bar names its library and runtime.','',
        '- **Speed index ↑:** 100 = the reference. 1600 = 16× the throughput. Higher is better.',
        '- **Allocation index ↓:** 100 = the reference allocation. 50 = half as many allocated bytes. Lower is better.',
        '- **~** marks a rough timing estimate. Large-file and sample-file results show .NET 10 only because .NET 11 was not measured.','',
        'For the 128.7 MiB read, the bars show approximately **100 · 2,935.59 ms** for YamlDotNet and **765 · 383.70 ms** for YamlLib. The index is about 7.7 times the reference; this read timing was particularly variable.', '',
        'Every speed bar also shows the **actual time** in µs or ms. Every allocation bar also shows the **actual bytes or MiB**. Both .NET versions are on the same figure; a missing version means it was not measured.','',
        '[![Horizontal bar charts with explicit input descriptions, speed and allocation together, and each library and .NET version named on its bars](comparison.png)](comparison.svg)','',
        '[Open the full-size PNG](comparison.png) · [Open the scalable SVG](comparison.svg)','',
        'Read means converting text to app data. Write means producing text from app data. Disk reads and writes are excluded. The chart includes JSON for the three app-data scenarios; JSON uses different syntax and escaping.','',
        '## What was actually tested','',
        '| Chart scenario | Concrete input |','| --- | --- |',
        '| Configuration: 9 values | Five numbers, two on/off values and two text values. Examples include a port number, a price, an active flag and a name. |',
        '| Configuration: 195 values | The larger configuration model: 129 numbers, 33 on/off values and 33 text values. |',
        '| Configuration + 3,120 text characters | The one-worker settings, with a 39-character sample repeated 80 times in its text field. Includes quotes, accents, Japanese text, tabs and line breaks. This is the message length before YAML/JSON escaping, not the whole file size. |',
        '| 16.1 / 64.3 / 128.7 MiB YAML | Generated documents with 4,604 / 18,416 / 36,832 records, including dates, lists and nested values. MiB means 1,048,576 bytes. |',
        '| Kubernetes samples | Four adapted ConfigMap, Deployment, scaled Deployment and Service files; each is 184–398 bytes. |',
        '| Other file samples | Adapted Azure Pipelines and AppVeyor files, plus two explicitly synthetic stress files. Exact byte sizes are printed in the chart. |','',
        '## Limits that matter','',
        '- These are saved short-run measurements from one machine. Large-file read timings were particularly variable, so exact speed multipliers are rough estimates.',
        '- The large-file and sample-file runs cover .NET 10 only. Their .NET 11 cells are blank because they were not measured.',
        '- CPU utilization, CPU time and peak RAM were not measured. Fewer allocated bytes do not prove an equal reduction in total RAM.',
        '- Speed does not establish feature coverage. This preview does not emit comments, tags or anchors and has a smaller customization surface than established YAML libraries. See [compatibility](../compatibility.md).','',
        f'Run `{meta["run_id"]}` · [Exact values and uncertainty]({relative(details,path)}) · [All 306 exported measurements]({relative(run/"measurements.md",path)})','',
        'Regenerate this page and its cached chart without rerunning benchmarks: `./tools/Write-PerformanceReport.ps1`.']
    if previous:
        lines+=['',f'A comparison with run `{previous["meta"]["run_id"]}` is available in [the technical appendix](details.md#comparing-future-runs).']
    # Keep old entry points useful without maintaining competing summaries.
    for filename,title in [('large-files.md','Large YAML files'),('yaml-samples.md','Kubernetes and other YAML samples')]:
        (base/filename).write_text(f'# {title}\n\nThese scenarios are included in [the single comparison report](latest.md), together with speed, allocation and runtime results.\n\n[Open the chart directly](comparison.png) · [Open the scalable SVG](comparison.svg)\n',encoding='utf-8')
    return '\n'.join(lines)+'\n'
