"""Generate two compact, self-contained performance SVGs from the recorded CSV."""
from __future__ import annotations
import argparse,csv,hashlib,math
from pathlib import Path
from xml.sax.saxutils import escape

SIZES=('Small','Medium','Large')
OPERATIONS=('Read','Write')
LIBRARIES=('YamlDotNet','YamlLib','System.Text.Json')
RUNTIMES=('.NET 10','.NET 11')
COLORS={('YamlDotNet','.NET 10'):'#9d6928',('YamlDotNet','.NET 11'):'#d5a35b',('YamlLib','.NET 10'):'#1c64b5',('YamlLib','.NET 11'):'#70a1d9',('System.Text.Json','.NET 10'):'#237b62',('System.Text.Json','.NET 11'):'#77ac98'}
WIDTH,HEIGHT=1440,1450
PLOT_LEFT,PLOT_RIGHT=560,1110
VALUE_X=1418
TOP=39
GROUP_STEP=216
ROW_START=47
ROW_STEP=19


def load(path):
    with path.open(newline='',encoding='utf-8-sig') as f:raw=list(csv.DictReader(f))
    result={}
    for r in raw:
        k=(r['Operation'],r['InputSize'],r['Library'],r['Runtime'])
        if k in result:raise ValueError(f'duplicate measurement {k}')
        for field in ('MeanNanosecondsPerOperation','ErrorNanoseconds99_9','AllocatedBytesPerOperation','SpeedIndex','AllocationPercentOfYamlDotNetNet10'):
            r[field]=float(r[field])
        for field in ('InputYamlBytes','InputJsonBytes','RecordCount'):
            r[field]=int(r[field])
        if r['MeanNanosecondsPerOperation']<=0:raise ValueError(f'invalid mean for {k}')
        result[k]=r
    expected={(o,s,l,r) for o in OPERATIONS for s in SIZES for l in LIBRARIES for r in RUNTIMES}
    if set(result)!=expected or len(raw)!=36:raise ValueError('CSV must contain exactly 36 measurements for the six read/write groups.')
    for op in OPERATIONS:
        for size in SIZES:
            ref=result[(op,size,'YamlDotNet','.NET 10')]
            if not math.isclose(ref['SpeedIndex'],1,abs_tol=1e-8) or not math.isclose(ref['AllocationPercentOfYamlDotNetNet10'],100,abs_tol=1e-6):raise ValueError(f'bad reference for {op} {size}')
    return raw,result


def time_label(ns):
    if ns>=1_000_000:return f'{ns/1_000_000:,.2f} ms'
    if ns>=1_000:return f'{ns/1_000:,.2f} µs'
    return f'{ns:,.1f} ns'


def memory_label(n):
    if n>=1024*1024:return f'{n/(1024*1024):,.2f} MiB'
    if n>=1024:return f'{n/1024:,.1f} KiB'
    return f'{n:,.0f} B'


def svg(data,metric):
    max_value=25 if metric=='speed' else 100
    tick_step=5 if metric=='speed' else 25
    header='Mean time per operation' if metric=='speed' else 'Allocated per operation'
    axis=('Relative speed index — YamlDotNet .NET 10 = 1 · higher is better' if metric=='speed'
          else 'Allocated memory — % of YamlDotNet .NET 10 · lower is better')
    out=[f'<svg xmlns="http://www.w3.org/2000/svg" width="{WIDTH}" height="{HEIGHT}" viewBox="0 0 {WIDTH} {HEIGHT}" role="img">',
         '<rect width="100%" height="100%" fill="#ffffff"/>',
         '<style>text{font-family:Arial,Helvetica,sans-serif;fill:#20314a}.group{font-size:17px;font-weight:700}.series{font-size:14px}.value{font-size:14px}.axis{font-size:13px}.grid{stroke:#dfe5ec;stroke-width:1}.reference{stroke:#9d6928;stroke-width:1.5;stroke-dasharray:5 4}.axisline{stroke:#becad8;stroke-width:1}</style>']
    plot_width=PLOT_RIGHT-PLOT_LEFT
    ticks=list(range(0,max_value+1,tick_step))
    if metric=='speed':ticks.insert(1,1)
    for tick in ticks:
        x=PLOT_LEFT+plot_width*tick/max_value
        out.append(f'<line class="grid" x1="{x:.2f}" y1="24" x2="{x:.2f}" y2="1314"/>')
        out.append(f'<text class="axis" x="{x:.2f}" y="1340" text-anchor="middle">{tick}</text>')
    ref_x=PLOT_LEFT+plot_width*(1 if metric=='speed' else 100)/max_value
    out.append(f'<line class="reference" x1="{ref_x:.2f}" y1="24" x2="{ref_x:.2f}" y2="1314"/>')
    out.append(f'<text class="value" x="{VALUE_X}" y="26" text-anchor="end" font-weight="700">{header}</text>')
    for op_i,op in enumerate(OPERATIONS):
        for size_i,size in enumerate(SIZES):
            group_i=op_i*len(SIZES)+size_i
            group_y=TOP+GROUP_STEP*group_i
            sample=data[(op,size,LIBRARIES[0],RUNTIMES[0])]
            yaml_bytes=sample['InputYamlBytes']
            json_bytes=sample['InputJsonBytes']
            records=sample['RecordCount']
            desc=f'{records:,} records; YAML {yaml_bytes:,} B / JSON {json_bytes:,} B'
            out.append(f'<text class="group" x="18" y="{group_y}">{op} {size.lower()} — {desc}</text>')
            for i,lib in enumerate(LIBRARIES):
                for j,rt in enumerate(RUNTIMES):
                    row_i=i*len(RUNTIMES)+j
                    center=group_y+ROW_START+row_i*ROW_STEP
                    r=data[(op,size,lib,rt)]
                    ratio=r['SpeedIndex'] if metric=='speed' else r['AllocationPercentOfYamlDotNetNet10']
                    amount=r['MeanNanosecondsPerOperation'] if metric=='speed' else r['AllocatedBytesPerOperation']
                    name=lib+' '+rt
                    color=COLORS[(lib,rt)]
                    bar_width=plot_width*ratio/max_value
                    out.append(f'<text class="series" x="18" y="{center+5:.2f}">{escape(name)}</text>')
                    out.append(f'<rect x="{PLOT_LEFT}" y="{center-8:.2f}" width="{bar_width:.2f}" height="16" rx="1" fill="{color}"/>')
                    label=time_label(amount) if metric=='speed' else memory_label(amount)
                    out.append(f'<text class="value" x="{VALUE_X}" y="{center+5:.2f}" text-anchor="end">{label}</text>')
    out.append(f'<line class="axisline" x1="{PLOT_LEFT}" y1="1314" x2="{PLOT_RIGHT}" y2="1314"/>')
    out.append(f'<text class="axis" x="{PLOT_LEFT}" y="1414">{escape(axis)}</text>')
    out.append('</svg>')
    return '\n'.join(out)+'\n'


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--input',type=Path,default=Path('artifacts/performance-size-comparison-20261203.csv'))
    p.add_argument('--output',type=Path,default=Path('docs/performance'))
    args=p.parse_args();rows,data=load(args.input);args.output.mkdir(parents=True,exist_ok=True)
    names={}
    for metric in ('speed','allocation'):
        text=svg(data,metric);digest=hashlib.sha256(text.encode()).hexdigest()
        filename=f'serialization-{metric}-{digest[:16]}.svg';(args.output/filename).write_text(text,encoding='utf-8',newline='\n');names[metric]=filename
    manifest={r['RunId'] for r in rows};commits={r['MeasuredSourceCommit'] for r in rows}
    if len(manifest)!=1 or len(commits)!=1:raise ValueError('CSV mixes run IDs or source commits.')
    md=['# YAML read and write performance','',
        'The bars show relative throughput. The right column shows the measured average time for one operation. Read converts YAML/JSON text to objects; write converts objects to text. File I/O is excluded.','',
        '**Reference:** YamlDotNet .NET 10 = 1 for the same operation and input size. A longer bar means more operations per second. The displayed time is the measured mean, not a speed multiplier.','',
        f'![Read/write comparison: relative speed bars and measured time per operation](performance/{names["speed"]})','',
        '**Allocated memory:** bar length is a percentage of the same YamlDotNet .NET 10 reference; the right column is the actual managed allocation per operation. Lower is better.','',
        f'![Read/write memory allocation with actual allocated amounts](performance/{names["allocation"]})','',
        '## Inputs','',
        '| Size | YAML bytes | Equivalent JSON bytes | Mixed records |','| --- | ---: | ---: | ---: |']
    first={s:data[('Read',s,'YamlDotNet','.NET 10')] for s in SIZES}
    for s in SIZES:
        r=first[s];md.append(f'| {s} | {r["InputYamlBytes"]:,} | {r["InputJsonBytes"]:,} | {r["RecordCount"]:,} |')
    md+=['','Each record has integers, decimal and fraction values, a boolean, text and optional text. All three inputs use the same structure; padding text is spread across records. Sizes are exact UTF-8 bytes. JSON encodes the equivalent object; its byte count differs.','',
         '## Exact values for comparing runs','',
         f'Run `{next(iter(manifest))}` · source commit `{next(iter(commits))}`. The table values below and CSV are the values used to draw both charts. Mean/error are in nanoseconds per operation; allocation is exact bytes per operation. The error is the BenchmarkDotNet 99.9% confidence interval half-width.','',
         '| Operation | Size | Library | Runtime | Mean (ns/op) | 99.9% interval ± (ns/op) | Allocated (B/op) |','| --- | --- | --- | --- | ---: | ---: | ---: |']
    for r in rows:
        md.append(f'| {r["Operation"]} | {r["InputSize"]} | {r["Library"]} | {r["Runtime"]} | {r["MeanNanosecondsPerOperation"]:.3f} | {r["ErrorNanoseconds99_9"]:.3f} | {r["AllocatedBytesPerOperation"]:.0f} |')
    md+=['','The saved preview used BenchmarkDotNet 0.16 preview 2, an in-process throughput job, two warmups and five 10 ms measurement iterations, with tiered compilation disabled. Use the 99.9% intervals above when interpreting close results.','',f'Machine-readable values: [CSV](../artifacts/performance-size-comparison-20261203.csv). Join future measurements by operation, size, library and runtime; Compare later runs only when they use the same generated input data and runtime/benchmark setup.','',
         '**Measurement age:** this saved preview run was collected on Dec 3, 2026 from YamlLib source commit `ac76c4e8bbc73c2995dd404887cf0ba9a38c64b7`. The benchmark working tree was dirty. GitHub `main` has changed since then, including serializer/parser updates, so these numbers describe that recorded preview run and are not a fresh measurement of current `main` or the 1.0.0 package.']
    (args.output.parent/'performance.md').write_text('\n'.join(md)+'\n',encoding='utf-8',newline='\n')
    print(f'Generated {names["speed"]} and {names["allocation"]}; {len(rows)} exact records.')

if __name__=='__main__':main()
