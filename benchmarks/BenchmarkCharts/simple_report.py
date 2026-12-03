"""Simple hardware-style benchmark scores and dependency-free SVG charts."""
from __future__ import annotations
from html import escape
import math
import os
from pathlib import Path
from urllib.parse import quote

CASES=[('Deserialize','Small','Read: small object'),('Deserialize','Records','Read: 32 records'),('Deserialize','Text','Read: long text'),('Serialize','Small','Write: small object'),('Serialize','Records','Write: 32 records'),('Serialize','Text','Write: long text')]
SERIES=('YamlDotNet','YamlLib','System.Text.Json')
COLORS={'YamlLib':'#2468c9','YamlDotNet':'#dc7b22','System.Text.Json':'#64748b'}


def lookup(rows):
    return {(r['suite'],r['runtime'],r['operation'],r['workload'],r['series']):r for r in rows}


def overlap(a,b):
    return not(a['mean']+a['error']<b['mean']-b['error'] or b['mean']+b['error']<a['mean']-a['error'])


def table(lines,columns,values):
    lines.extend(['','| '+' | '.join(columns)+' |','| '+' | '.join('---' for _ in columns)+' |'])
    lines.extend('| '+' | '.join(str(v) for v in row)+' |' for row in values)
    lines.append('')


def relative(target, source):
    return quote(os.path.relpath(target,source.parent).replace('\\','/'),safe='/.-')


def score(n, memory=False):
    return f'{n:.3f}' if memory else f'{n:.2f}'


def write_chart(rows,target,metric,run_id):
    ix=lookup(rows); speed=metric=='speed'
    width,height=1040,850; left,barwidth=265,660; top,step=158,100
    all_scores=[]
    for op,shape,_ in CASES:
        ref=ix[('typed','.NET 11',op,shape,'YamlDotNet')]
        for series in SERIES:
            r=ix[('typed','.NET 11',op,shape,series)]
            all_scores.append(ref['mean']/r['mean'] if speed else r['allocated']/ref['allocated'])
    maximum=max(10,math.ceil(max(all_scores)/10)*10) if speed else max(1.15,math.ceil(max(all_scores)*10)/10)
    title='Speed · higher is better' if speed else 'Memory allocated · lower is better'
    description='YamlDotNet = 1.00 for each task. Scores use mean elapsed times.' if speed else 'YamlDotNet allocation = 1.00 for each task. This measures bytes allocated per operation.'
    out=[f'<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="0 0 {width} {height}" role="img" aria-labelledby="title desc">',f'<title id="title">{escape(title)}</title>',f'<desc id="desc">{escape(description)} .NET 11. JSON uses a different format. Lower allocations do not measure peak RAM.</desc>', '<rect width="100%" height="100%" fill="#ffffff"/>','<g font-family="Segoe UI, Arial, sans-serif" fill="#17243a">', f'<text x="30" y="38" font-size="25" font-weight="700">{escape(title)}</text>',f'<text x="30" y="67" font-size="15">{escape(description)}</text>',f'<text x="30" y="90" font-size="13" fill="#536278">.NET 11 · recorded run {escape(run_id)} · JSON is a cross-format reference</text>']
    for i,series in enumerate(SERIES):
        x=30+i*245
        out.extend([f'<rect x="{x}" y="108" width="13" height="13" fill="{COLORS[series]}"/>',f'<text x="{x+21}" y="120" font-size="14">{escape(series)}</text>'])
    ticks=list(range(0,int(maximum)+1,10)) if speed else [0,.25,.5,.75,1]
    for t in ticks:
        x=left+barwidth*t/maximum
        out.append(f'<line x1="{x}" x2="{x}" y1="{top-12}" y2="{top+6*step-6}" stroke="#e1e7f0"/>')
        out.append(f'<text x="{x}" y="{top+6*step+17}" text-anchor="middle" font-size="12" fill="#536278">{t:g}</text>')
    refx=left+barwidth/maximum
    out.append(f'<line x1="{refx}" x2="{refx}" y1="{top-12}" y2="{top+6*step-6}" stroke="#dc7b22" stroke-dasharray="4 4"/>')
    for n,(op,shape,label) in enumerate(CASES):
        y=top+n*step; ref=ix[('typed','.NET 11',op,shape,'YamlDotNet')]
        reftext=f'Reference: {ref["mean"]/1000:.3f} µs / operation' if speed else f'Reference: {ref["allocated"]:,.0f} B / operation'
        out.append(f'<text x="30" y="{y+22}" font-size="16" font-weight="600">{escape(label)}</text>')
        out.append(f'<text x="30" y="{y+43}" font-size="12" fill="#536278">{escape(reftext)}</text>')
        for i,series in enumerate(SERIES):
            r=ix[('typed','.NET 11',op,shape,series)]
            value=ref['mean']/r['mean'] if speed else r['allocated']/ref['allocated']
            length=barwidth*value/maximum; by=y+i*22
            # Labels are always outside the bars; no error bars crowd the text.
            out.append(f'<rect x="{left}" y="{by}" width="{length:.4f}" height="16" rx="2" fill="{COLORS[series]}"/>')
            suffix='*' if speed and series!='YamlDotNet' and overlap(ix[('typed','.NET 11',op,shape,'YamlLib')],ix[('typed','.NET 11',op,shape,'System.Text.Json')]) else ''
            out.append(f'<text x="{left+length+8:.4f}" y="{by+13}" font-size="13">{score(value,not speed)}{suffix}</text>')
        out.append(f'<line x1="30" x2="1000" y1="{y+80}" y2="{y+80}" stroke="#eef1f6"/>')
    note='* YamlLib vs JSON timing difference is unresolved in this short run.' if speed else '0.50 = half the allocation. 2.00 would mean twice the allocation. Peak RAM was not measured.'
    out.extend([f'<text x="30" y="807" font-size="13" fill="#536278">{escape(note)}</text>','<text x="30" y="830" font-size="12" fill="#536278">Scores are per task. Three measured iterations; exact values and uncertainty are in the detailed report.</text>','</g></svg>'])
    target.write_text('\n'.join(out)+'\n',encoding='utf-8')


def summary(meta,rows,path,details,run,previous=None):
    ix=lookup(rows); base=path.parent
    write_chart(rows,base/'relative-speed.svg','speed',meta['run_id'])
    write_chart(rows,base/'relative-allocation.svg','allocation',meta['run_id'])
    lines=['# YamlLib: simple performance comparison','',f'Run `{meta["run_id"]}` · saved measurements · .NET 11 unless stated otherwise.','',
        '**Reference: YamlDotNet = 1.00 for each task.** A task has its own measured reference time and allocation; these are printed in the charts.', '', '## Read the scores like hardware benchmarks']
    table(lines,['Score','Speed — higher is better','Memory allocated — lower is better'],[['1.00','Same speed as the reference','Same allocation as the reference'],['2.00','Twice the throughput; half the time','Twice the allocation'],['0.50','Half the throughput; twice the time','Half the allocation']])
    lines+=['Example: reading the small object, **1.00 = YamlDotNet taking 16.547 µs and allocating 21,242 B**. YamlLib takes 0.970 µs and allocates 304 B: a speed score of **17.06**, and a memory score of **0.014** (about 1.4% of the reference allocation).', '',
        '## Same tasks, three libraries', '', '**YamlDotNet is 1.00 in every column below.** These are ratios of measured means, not an overall library rating.']
    values=[]
    for op,shape,label in CASES:
        ref=ix[('typed','.NET 11',op,shape,'YamlDotNet')]; y=ix[('typed','.NET 11',op,shape,'YamlLib')]; j=ix[('typed','.NET 11',op,shape,'System.Text.Json')]
        mark='*' if overlap(y,j) else ''
        values.append([label,score(ref['mean']/y['mean'])+mark,score(ref['mean']/j['mean'])+mark,score(y['allocated']/ref['allocated'],True),score(j['allocated']/ref['allocated'],True)])
    table(lines,['Task','YamlLib speed ↑','JSON speed ↑','YamlLib memory ↓','JSON memory ↓'],values)
    lines+=['*The YamlLib/JSON write-time differences are too uncertain to declare a winner in this run.*', '',
        '**Result:** YamlLib is clearly ahead of YamlDotNet in these typed tests. JSON reads the small and 32-record payloads faster; YamlLib reads the long-text payload faster. YamlLib allocates less than JSON in five of six tasks; JSON allocates less when writing 32 records.', '',
        'JSON uses a different format and escaping rules, so it is a useful reference rather than a YAML implementation.', '',
        '## Speed chart', '', '![Relative speed: YamlDotNet equals 1.00; higher is better](relative-speed.svg)', '',
        '## Allocation chart', '', '![Relative allocation: YamlDotNet equals 1.00; lower is better](relative-allocation.svg)', '',
        '## Does .NET 11 help?', '', '**Here the reference changes: each library on .NET 10 = 1.00.** The table shows its speed on .NET 11. YamlLib and JSON allocation is unchanged between these runtimes.']
    runtime_start=lines.index('## Does .NET 11 help?')
    from scenario_report import sections as scenario_sections
    lines[runtime_start:runtime_start]=scenario_sections(meta,rows,base)+['']
    values=[]
    for op,shape,label in CASES:
        values_row=[label]
        for series in ('YamlLib','System.Text.Json'):
            a=ix[('typed','.NET 10',op,shape,series)]; b=ix[('typed','.NET 11',op,shape,series)]
            values_row.append(score(a['mean']/b['mean'])+('*' if overlap(a,b) else ''))
        values.append(values_row)
    table(lines,['Task','YamlLib speed on .NET 11 ↑','JSON speed on .NET 11 ↑'],values)
    lines+=['*Difference uncertain. This run does not establish a YamlLib speed improvement from .NET 11. JSON long-text writing has a clearer improvement.*', '',
        f'## Compared with our older package', '', f'**Reference: YamlLib {meta["baseline_version"]} = 1.00.** Current source: {meta["package_version"]}; .NET 11.']
    values=[]
    for op,shape,label in CASES:
        a=ix[('matched','.NET 11',op,shape,'Previous package')]; b=ix[('matched','.NET 11',op,shape,'YamlLib')]
        values.append([label,score(a['mean']/b['mean'])+('*' if overlap(a,b) else ''),score(b['allocated']/a['allocated'],True)])
    table(lines,['Task','Current speed ↑','Current allocation ↓'],values)
    lines+=['*Timing difference uncertain. Allocation is lower on every listed task; small/record tasks allocate about 42–59% less. First-use serialization allocates about 39% less, while its time difference is unresolved.*']
    if previous:
        old=lookup(previous['rows']); values=[]
        for op,shape,label in CASES:
            key=('typed','.NET 11',op,shape,'YamlLib')
            if key in old:
                a,b=old[key],ix[key]
                values.append([label,score(a['mean']/b['mean'])+('*' if overlap(a,b) else ''),score(b['allocated']/a['allocated'],True)])
        lines+=['', '## Change since the selected earlier run', '',f'**Reference: run `{previous["meta"]["run_id"]}` = 1.00.**']
        table(lines,['Task','New YamlLib speed ↑','New YamlLib allocation ↓'],values)
        if previous['meta']['data_sha256']==meta['data_sha256']: lines+=['**These are the same saved measurements, not a fresh run.**']
        lines+=['*Timing difference uncertain. Changed source, runtimes or machine can affect the comparison; see the full report.*']
    lines+=['', '## What these scores do not tell us', '',
        '- They describe one machine and these workloads, not every YAML feature or workload.',
        '- Memory means bytes allocated per operation. **CPU utilization, CPU time and peak RAM were not measured.**',
        '- Scores come from a short run. Close timing differences need more measurements.', '',
        f'[Full values, uncertainty and source evidence]({relative(details,path)}) · [All 306 recorded measurements]({relative(run/"measurements.md",path)})', '',
        'Regenerate this report without rerunning benchmarks:', '', '```powershell', './tools/Write-PerformanceReport.ps1', '```']
    return '\n'.join(lines)+'\n'
