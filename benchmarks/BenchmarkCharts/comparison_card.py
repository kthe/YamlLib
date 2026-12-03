"""One audience-facing comparison chart, with SVG source and a cached PNG preview."""
from __future__ import annotations
import json, os
from pathlib import Path
from urllib.parse import quote

COLORS={'YamlLib':'#1f66c2','YamlDotNet':'#cd741f','System.Text.Json':'#277d76'}
LIBRARY_NAMES={'YamlLib':'YamlLib','YamlDotNet':'YamlDotNet','System.Text.Json':'JSON'}
CONFIGURATIONS=[('Small','Configuration · 9 values','5 numbers, 2 on/off values and 2 text values'),('Records','Configuration · 195 values','129 numbers, 33 on/off values and 33 text values'),('Text','9-value config + one 3,120-character string','One string field is 3,120 characters; the other 8 values are unchanged')]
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
                    uncertain=max(r['error']/r['mean'],ref['error']/ref['mean'])>=.5 or overlap(r,ref)
                    if library=='YamlDotNet' and runtime=='.NET 10': uncertain=False
                    if g['suite']=='typed' and library!='YamlDotNet':
                        other=ix[(g['suite'],runtime,g[operation],g['key'],'System.Text.Json' if library=='YamlLib' else 'YamlLib')]
                        uncertain=uncertain or overlap(r,other)
                    record['cells'].extend([dict(value=ref['mean']/r['mean'],metric='speed',uncertain=uncertain,actual=r['mean']),dict(value=r['allocated']/ref['allocated'],metric='allocation',uncertain=False,actual=r['allocated'])])
                g['rows'].append(record)

    return groups


from comparison_bars import write_chart


def summary(meta,rows,path,details,run,previous=None):
    base=path.parent; groups=chart_data(rows)
    width,height,evidence=write_chart(groups,base/'comparison.svg',meta['run_id'])
    (base/'comparison-values.json').write_text(json.dumps(evidence,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    lines=['# YamlLib: strengths and trade-offs','',
        '**For the YAML workloads we measured, YamlLib takes less time and allocates fewer bytes than YamlDotNet. It does not beat JSON on every task.**','',
        '| What you need | What these tests say |','| --- | --- |',
        '| Read and write YAML efficiently | A strength across the measured settings, large documents and sample YAML files. |',
        '| Fast reads of configuration with 9 or 195 values | JSON was faster on .NET 11. |',
        '| Low allocation | YamlLib allocates less than JSON in 5 of 6 typed tasks; JSON allocates less when writing 195 values. |',
        '| A guaranteed .NET 11 speed improvement | Not established for YamlLib by this short run. |','',
        '## One column of grouped bars','',
        '**The reference is fixed: YamlDotNet on .NET 10 = 100 for each scenario.** Both .NET versions use that same reference. The legend names each library and runtime; bars follow that same order in every group.','',
        '- **Speed index ↑:** 100 = the reference. 1600 = 16× the throughput. Higher is better.',
        '- **Allocation:** the bytes printed at the end of each bar; fewer bytes are better. This is not peak RAM.',
        '- **~** marks a rough timing estimate. Large-file and sample-file results show .NET 10 only because .NET 11 was not measured.','',
        'For the 128.7 MiB read, the bars show approximately **100 · 2,935.59 ms** for YamlDotNet and **765 · 383.70 ms** for YamlLib. The index is about 7.7 times the reference; this read timing was particularly variable.', '',
        'Each bar shows **times faster/slower · allocated memory relative to the reference**. For example, **16× faster · 2% allocated** means 16 times the reference throughput while allocating 2% as many bytes. These are point estimates; ~ flags noisy or unresolved timings. Absolute times and byte counts are in the expandable table below. Both .NET versions are on the same figure; a missing version means it was not measured.','',
        '![One continuous grouped bar chart with left-aligned scenario labels, times faster/slower and allocated-memory percentages on every bar, and a bottom library/runtime legend](comparison.png)','',
        '<details>', '<summary>Show actual times, faster/slower comparisons and memory allocation</summary>', '',
        '| Input / action | Library / runtime | Actual time | Relative to reference | Allocated bytes |',
        '| --- | --- | --- | --- | --- |',
        *[f'| {g["label"]} / {op} | {r["library"].replace("System.Text.Json","JSON")} {r["runtime"]} | '+(f'{r["cells"][n]["actual"]/1e6:,.2f} ms' if g['suite']=='large' else f'{r["cells"][n]["actual"]/1000:,.2f} µs')+' | '+('Reference' if r['library']=='YamlDotNet' and r['runtime']=='.NET 10' else ('~' if r['cells'][n]['uncertain'] else '')+(f'{r["cells"][n]["value"]:.2f}× faster' if r['cells'][n]['value']>=1 else f'{1/r["cells"][n]["value"]:.2f}× slower'))+' | '+(f'{r["cells"][n+1]["actual"]/1048576:,.2f} MiB' if g['suite']=='large' else f'{r["cells"][n+1]["actual"]:,.0f} B')+' |' for g in groups for n,op in ((0,'Read'),(2,'Write')) for r in g['rows']], '', '</details>', '',
        'Read means converting text to app data. Write means producing text from app data. Disk reads and writes are excluded. The chart includes JSON for the three app-data scenarios; JSON uses different syntax and escaping.','',
        '## What was actually tested','',
        '| Chart scenario | Concrete input |','| --- | --- |',
        '| Configuration: 9 values | Five numbers, two on/off values and two text values. Examples include a port number, a price, an active flag and a name. |',
        '| Configuration: 195 values | The larger configuration model: 129 numbers, 33 on/off values and 33 text values. |',
        '| 9-value config + one 3,120-character string | The one-worker settings, with a 39-character sample repeated 80 times in its text field. Includes quotes, accents, Japanese text, tabs and line breaks. This is the message length before YAML/JSON escaping, not the whole file size. |',
        '| 16.1 / 64.3 / 128.7 MiB YAML | Generated documents with 4,604 / 18,416 / 36,832 records, including dates, lists and nested values. MiB means 1,048,576 bytes. |',
        '| Kubernetes samples | Four adapted ConfigMap, Deployment, scaled Deployment and Service files; each is 184–398 bytes. |',
        '| Other file samples | Adapted Azure Pipelines and AppVeyor files, plus two explicitly synthetic stress files. Exact byte sizes are printed in the chart. |','',
        '## Limits that matter','',
        '- These are saved short-run measurements from one machine. Large-file read timings were particularly variable, so exact speed multipliers are rough estimates.',
        '- The large-file and sample-file runs cover .NET 10 only. Their .NET 11 cells are blank because they were not measured.',
        '- CPU utilization, CPU time and peak RAM were not measured. The memory percentages describe allocated bytes per operation, not total RAM.',
        '- A single standalone YAML value and OpenShift-specific Route/BuildConfig files were not measured in these saved results. The chart includes Kubernetes examples; these must not be presented as OpenShift-specific measurements.',
        '- Speed does not establish feature coverage. This preview does not emit comments, tags or anchors and has a smaller customization surface than established YAML libraries. See [compatibility](../compatibility.md).','',
        f'Run `{meta["run_id"]}` · [Exact values and uncertainty]({relative(details,path)}) · [All 306 exported measurements]({relative(run/"measurements.md",path)})','',
        'Regenerate this page and its cached chart without rerunning benchmarks: `./tools/Write-PerformanceReport.ps1`.']
    if previous:
        lines+=['',f'A comparison with run `{previous["meta"]["run_id"]}` is available in [the technical appendix](details.md#comparing-future-runs).']
    # Keep old entry points useful without maintaining competing summaries.
    for filename,title in [('large-files.md','Large YAML files'),('yaml-samples.md','Kubernetes and other YAML samples')]:
        (base/filename).write_text(f'# {title}\n\nThese scenarios are included in [the single comparison report](latest.md), together with speed, allocation and runtime results.\n\n![Embedded performance comparison](comparison.png)\n',encoding='utf-8')
    return '\n'.join(lines)+'\n'
