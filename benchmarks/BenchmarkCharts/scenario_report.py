"""Large-file and sample-file views for the simple saved-results report."""
from __future__ import annotations
from html import escape
import math
from pathlib import Path
from simple_report import lookup, overlap, relative, score, table

SAMPLES=[
 ('k8s-configmap','Kubernetes: ConfigMap','k8s-configmap.yml'),
 ('k8s-deployment','Kubernetes: Deployment','k8s-deployment.yml'),
 ('k8s-deployment-scale','Kubernetes: scaled Deployment','k8s-deployment-scale.yml'),
 ('k8s-service','Kubernetes: Service','k8s-service.yml'),
 ('appveyor-benchmark','AppVeyor','appveyor-benchmark.yml'),
 ('azure(...)otnet [22]','Azure Pipelines: .NET','azure-pipelines-dotnet.yml'),
 ('azure(...)nimal [23]','Azure Pipelines: minimal','azure-pipelines-minimal.yml'),
 ('azure(...)stage [26]','Azure Pipelines: multistage','azure-pipelines-multistage.yml'),
 ('bench(...)ences [26]','Synthetic: nested sequences','benchmark-nested-sequences.yml'),
 ('bench(...)pping [22]','Synthetic: wide mapping','benchmark-wide-mapping.yml'),
]


def marker(a,b):
    if overlap(a,b): return '*'
    return '†' if max(a['error']/a['mean'],b['error']/b['mean'])>=.5 else ''


def chart(pairs,target,metric,title,run_id):
    speed=metric=='speed'; width=1080; top=158; step=86; left=300; barwidth=650
    height=top+len(pairs)*step+85
    vals=[a['mean']/b['mean'] if speed else b['allocated']/a['allocated'] for _,a,b in pairs]
    maximum=max(5,math.ceil(max([1]+vals)/5)*5) if speed else max(1.15,math.ceil(max([1]+vals)*10)/10)
    heading=f'{title} · '+('Speed ↑' if speed else 'Allocation ↓')
    out=[f'<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="0 0 {width} {height}" role="img" aria-labelledby="title desc">',f'<title id="title">{escape(heading)}</title>',f'<desc id="desc">.NET 10. YamlDotNet is 1.00 in each task. Speed is reference time divided by current time; allocation is current bytes divided by reference bytes.</desc>','<rect width="100%" height="100%" fill="white"/>','<g font-family="Segoe UI, Arial, sans-serif" fill="#17243a">',f'<text x="30" y="38" font-size="25" font-weight="700">{escape(heading)}</text>',f'<text x="30" y="67" font-size="15">YamlDotNet = 1.00 per task · {"higher is better" if speed else "lower is better"}</text>',f'<text x="30" y="90" font-size="13" fill="#536278">.NET 10 · recorded run {escape(run_id)} · operations exclude reading/writing files on disk</text>']
    for i,(name,color) in enumerate([('YamlDotNet','#dc7b22'),('YamlLib','#2468c9')]):
        x=30+i*245
        out.extend([f'<rect x="{x}" y="108" width="13" height="13" fill="{color}"/>',f'<text x="{x+21}" y="120" font-size="14">{name}</text>'])
    ticks=[maximum*i/5 for i in range(6)] if speed else [0,.25,.5,.75,1]
    for t in ticks:
        x=left+barwidth*t/maximum
        out.append(f'<line x1="{x}" x2="{x}" y1="{top-12}" y2="{top+len(pairs)*step-7}" stroke="#e1e7f0"/>')
        out.append(f'<text x="{x}" y="{top+len(pairs)*step+15}" text-anchor="middle" font-size="12" fill="#536278">{t:g}</text>')
    refx=left+barwidth/maximum
    out.append(f'<line x1="{refx}" x2="{refx}" y1="{top-12}" y2="{top+len(pairs)*step-7}" stroke="#dc7b22" stroke-dasharray="4 4"/>')
    for n,(label,a,b) in enumerate(pairs):
        y=top+n*step
        if speed:
            time=a['mean']/1e6 if a['mean']>=1e6 else a['mean']/1000
            units='ms' if a['mean']>=1e6 else 'µs'
            reference=f'Reference: {time:,.3f} {units} / operation'
        else:
            reference=f'Reference: {a["allocated"]/1048576:,.2f} MiB / operation' if a['allocated']>=1048576 else f'Reference: {a["allocated"]:,.0f} B / operation'
        out.extend([f'<text x="30" y="{y+18}" font-size="15" font-weight="600">{escape(label)}</text>',f'<text x="30" y="{y+39}" font-size="12" fill="#536278">{escape(reference)}</text>'])
        value=a['mean']/b['mean'] if speed else b['allocated']/a['allocated']
        for i,(value,name,color) in enumerate([(1,'YamlDotNet','#dc7b22'),(value,'YamlLib','#2468c9')]):
            length=barwidth*value/maximum; by=y+i*24
            out.append(f'<rect x="{left}" y="{by}" width="{length:.4f}" height="17" rx="2" fill="{color}"/>')
            suffix=marker(a,b) if speed and name=='YamlLib' else ''
            out.append(f'<text x="{left+length+8:.4f}" y="{by+14}" font-size="13">{score(value,not speed)}{suffix}</text>')
        out.append(f'<line x1="30" x2="1040" y1="{y+64}" y2="{y+64}" stroke="#eef1f6"/>')
    note='* Difference unresolved. † Wide timing uncertainty: ratio is approximate.' if speed else '0.50 = half the allocation. Allocation is not peak RAM; CPU utilization was not measured.'
    out.extend([f'<text x="30" y="{height-32}" font-size="13" fill="#536278">{escape(note)}</text>',f'<text x="30" y="{height-10}" font-size="12" fill="#536278">Saved ShortRun measurements. Actual mean/error values are preserved in the detail report.</text>','</g></svg>'])
    target.write_text('\n'.join(out)+'\n',encoding='utf-8')


def sections(meta,rows,base):
    ix=lookup(rows); root=base.parents[1]
    intro=['**YamlDotNet = 1.00 for each task.** Speed above 1 is faster; allocation below 1 uses fewer bytes. Read/write excludes disk I/O. Saved results are .NET 10 only.']
    large=['# Large YAML files: 16, 64 and 128 MiB','',*intro]
    values=[]; pairs=[]
    for size in ('16','64','128'):
        row=[size+' MiB target']
        for op in ('Deserialize','Serialize'):
            a=ix[('large','.NET 10',op,f'{size} MiB target','YamlDotNet')]; b=ix[('large','.NET 10',op,f'{size} MiB target','YamlLib')]
            row.append(score(a['mean']/b['mean'])+marker(a,b))
        for op in ('Deserialize','Serialize'):
            a=ix[('large','.NET 10',op,f'{size} MiB target','YamlDotNet')]; b=ix[('large','.NET 10',op,f'{size} MiB target','YamlLib')]
            row.append(score(b['allocated']/a['allocated'],True))
        values.append(row)
    for op in ('Deserialize','Serialize'):
        for size in ('16','64','128'):
            a=ix[('large','.NET 10',op,f'{size} MiB target','YamlDotNet')]; b=ix[('large','.NET 10',op,f'{size} MiB target','YamlLib')]
            pairs.append((('Read' if op=='Deserialize' else 'Write')+f': {size} MiB target',a,b))
    columns=['Input size','YamlLib read speed ↑','YamlLib write speed ↑','Read allocation ↓','Write allocation ↓']
    table(large,columns,values)
    large+=['† The timing range is wide; treat the speed score as a rough estimate. The 128 MiB read mean is 383.70 ms with reported Error ±559.778 ms.', '',
        'The 128 MiB target is actually **134,999,224 bytes (128.7 MiB)** of generated YAML. This is a typed-object serialization test, not disk throughput.', '',
        '## What 1.00 means for the 128 MiB file']
    table(large,['Task','YamlDotNet = 1.00','YamlLib'],[
        ['Read time','2,935.59 ms','383.70 ms'],['Write time','3,331.76 ms','111.77 ms'],
        ['Read allocation','1,769.53 MiB','294.14 MiB'],['Write allocation','1,133.87 MiB','294.32 MiB']])
    for metric in ('speed','allocation'):
        chart(pairs,base/f'large-{metric}.svg',metric,'Large typed YAML',meta['run_id'])
        large += ['',f'![Large typed YAML relative {metric}](large-{metric}.svg)']
    large+=['','[Back to overview](latest.md) · [Full values and uncertainty](details.md)']
    (base/'large-files.md').write_text('\n'.join(large)+'\n',encoding='utf-8')
    overview=['','## Large YAML files — .NET 10','',*intro]
    table(overview,columns,values)
    overview+=['† Especially wide timing uncertainty. [See the large-file charts and actual 128 MiB values](large-files.md).']
    samples=['# YAML file samples: Kubernetes and more','',*intro,'','These benchmarks parse YAML into a document model and emit that model again. They are separate from typed-object serialization. Setup checks semantic round trips.']
    values=[]; kubernetes=[]; sample_pairs=[]
    for key,label,filename in SAMPLES:
        source=root/'benchmarks/YamlLib.ExternalBenchmarks/Samples'/filename
        row=[f'[{label}]({relative(source,base/"yaml-samples.md")})']
        for op in ('Parse YAML','Emit YAML'):
            a=ix[('realworld','.NET 10',op,key,'YamlDotNet')]; b=ix[('realworld','.NET 10',op,key,'YamlLib')]
            row.append(score(a['mean']/b['mean'])+marker(a,b))
            if key.startswith('k8s-'): sample_pairs.append((('Read' if op=='Parse YAML' else 'Write')+': '+label.replace('Kubernetes: ',''),a,b))
        for op in ('Parse YAML','Emit YAML'):
            a=ix[('realworld','.NET 10',op,key,'YamlDotNet')]; b=ix[('realworld','.NET 10',op,key,'YamlLib')]
            row.append(score(b['allocated']/a['allocated'],True))
        values.append(row)
        if key.startswith('k8s-'): kubernetes.append(row)
    columns=['Sample file','YamlLib read speed ↑','YamlLib write speed ↑','Read allocation ↓','Write allocation ↓']
    table(samples,columns,values)
    samples+=['† Wide timing uncertainty; the speed ratio is approximate. Synthetic stress files are labeled separately from adapted Kubernetes/pipeline examples.', '',
        'The file names link to the YAML samples. [Sources and attribution](../../benchmarks/YamlLib.ExternalBenchmarks/Samples/README.md).', '',
        '## Kubernetes charts']
    for metric in ('speed','allocation'):
        chart(sample_pairs,base/f'kubernetes-{metric}.svg',metric,'Kubernetes samples',meta['run_id'])
        samples+=['',f'![Kubernetes samples relative {metric}](kubernetes-{metric}.svg)']
    samples+=['','[Back to overview](latest.md) · [All sample values and timing uncertainty](runs/'+meta['run_id']+'/measurements.md#real-world-yaml--net-10)']
    (base/'yaml-samples.md').write_text('\n'.join(samples)+'\n',encoding='utf-8')
    overview+=['','## Kubernetes YAML files — .NET 10','',*intro]
    table(overview,columns,kubernetes)
    overview+=['† Wide timing uncertainty. [See all 10 sample files and the Kubernetes charts](yaml-samples.md).']
    return overview
