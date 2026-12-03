"""One combined horizontal bar chart for the non-technical performance report."""
from __future__ import annotations
from html import escape
import math

COLORS={('YamlDotNet','.NET 10'):'#a76a24',('YamlDotNet','.NET 11'):'#d59a50',('YamlLib','.NET 10'):'#2167bb',('YamlLib','.NET 11'):'#6d9cd6',('System.Text.Json','.NET 10'):'#267c65',('System.Text.Json','.NET 11'):'#70a893'}


def write_chart(groups,path,run_id):
    groups=[dict(g,rows=list(g['rows'])) for g in groups]
    # The generator supplies all six library/runtime combinations for typed
    # inputs and both measured libraries for .NET-10-only file scenarios.
    width=1360; panel=675; top=208; step=24
    height=top+sum(43+step*len(g['rows'])+15 for g in groups)+98
    maxima=[c['value'] for g in groups for r in g['rows'] for c in r['cells'] if c is not None and c['metric']=='speed']
    speed_max=max(500,math.ceil(max(maxima)*100/500)*500)
    mem_max=max(105,max(c['value']*100 for g in groups for r in g['rows'] for c in r['cells'] if c is not None and c['metric']=='allocation')*1.05)
    out=[f'<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="0 0 {width} {height}" role="img" aria-labelledby="title desc">','<title id="title">YamlLib: speed and allocated memory by scenario, library and .NET version</title>','<desc id="desc">Horizontal speed and allocation bars. Reading is on the left and writing on the right. Fixed reference: YamlDotNet on .NET 10 is index 100 for each input. Bars show index and actual time or allocation.</desc>','<rect width="100%" height="100%" fill="white"/>','<g font-family="Segoe UI, Arial, sans-serif" fill="#17243a">']
    def text(x,y,value,size=14,weight='400',color='#17243a',anchor='start'):
        out.append(f'<text x="{x}" y="{y}" font-size="{size}" font-weight="{weight}" fill="{color}" text-anchor="{anchor}">{escape(str(value))}</text>')
    text(22,35,'YamlLib compared with YamlDotNet and JSON',27,'700')
    text(22,63,'Fixed reference per scenario: YamlDotNet on .NET 10 = index 100.',16)
    text(22,88,'Speed 1600 = 16× throughput. Allocation 50 = half the bytes. Labels show index · actual value.',15)
    text(22,111,'Both .NET versions are named on the bars. Large-file and sample-file .NET 11 results were not measured.',13,color='#536278')
    for p,label in ((0,'READ — text to app data'),(1,'WRITE — app data to text')):
        offset=p*panel
        text(offset+22,148,label,18,'700')
        text(offset+187,176,'Speed index ↑ · actual time',14,'650')
        text(offset+477,176,'Allocation index ↓ · bytes',12,'650')
        sx=offset+185; mx=offset+478
        for t in range(0,int(speed_max)+1,1000):
            x=sx+175*t/speed_max
            text(x,196,str(t),11,color='#65748a',anchor='middle')
        for t in (0,50,100):
            x=mx+60*t/mem_max
            text(x,196,str(t),11,color='#65748a',anchor='middle')
    y=top; evidence=[]
    for g in groups:
        out.append(f'<rect x="16" y="{y}" width="1327" height="39" rx="4" fill="#edf2f9"/>')
        text(24,y+17,g['label'],16,'700')
        text(24,y+33,g['description'],12,color='#536278')
        if g['suite']!='typed': text(1324,y+24,'.NET 10 only',13,color='#536278',anchor='end')
        y+=43
        for record in g['rows']:
            runtime=record['runtime']; lib=record['library']; color=COLORS[(lib,runtime)]
            name=('JSON' if lib=='System.Text.Json' else lib)+' '+runtime.replace('.NET ','· .NET ')
            for p,op in ((0,'read'),(1,'write')):
                offset=p*panel; cells=record['cells'][p*2:p*2+2]
                text(offset+25,y+16,name,13,'650',COLORS[(lib,'.NET 10')])
                speed,alloc=cells
                sx=offset+185; mx=offset+478
                # The same linear scales are used for every scenario and runtime.
                for t in range(0,int(speed_max)+1,1000):
                    x=sx+175*t/speed_max
                    out.append(f'<line x1="{x}" x2="{x}" y1="{y}" y2="{y+step}" stroke="#eef1f6"/>')
                xref=sx+175*100/speed_max
                out.append(f'<line x1="{xref}" x2="{xref}" y1="{y}" y2="{y+step}" stroke="#c08135" stroke-dasharray="2 2"/>')
                out.append(f'<rect x="{sx}" y="{y+3}" width="{175*speed["value"]*100/speed_max:.4f}" height="15" rx="2" fill="{color}"/>')
                index=('~' if speed['uncertain'] else '')+f'{speed["value"]*100:,.0f}'
                actual=f'{speed["actual"]/1e6:,.2f} ms' if g['suite']=='large' else f'{speed["actual"]/1000:,.2f} µs'
                label=index+' · '+actual
                text(sx+175*speed['value']*100/speed_max+6,y+16,label,13,'650')
                for t in (0,50,100):
                    x=mx+60*t/mem_max
                    out.append(f'<line x1="{x}" x2="{x}" y1="{y}" y2="{y+step}" stroke="#eef1f6"/>')
                out.append(f'<rect x="{mx}" y="{y+3}" width="{60*alloc["value"]*100/mem_max:.4f}" height="15" rx="2" fill="{color}"/>')
                text(mx+60*alloc['value']*100/mem_max+5,y+16,f'{100*alloc["value"]:.1f} · '+(f'{alloc["actual"]/1048576:,.2f} MiB' if g['suite']=='large' else f'{alloc["actual"]:,.0f} B'),13,'650')
                for cell in cells:
                    evidence.append(dict(suite=g['suite'],scenario=g['key'],library=lib,runtime=runtime,operation=g[op],metric=cell['metric'],value=cell['value']*100,ratio=cell['value'],actual=cell['actual'],uncertain=cell['uncertain'],reference_library='YamlDotNet',reference_runtime='.NET 10'))
            y+=step
        y+=15
    text(22,y+20,'All labels show index · actual measurement. Speed: higher is better. Allocation: lower is better.',14,'650')
    text(22,y+43,'Close YamlLib/JSON write-time results are unresolved. ~ also flags very noisy timings; ratios are estimates.',13,color='#536278')
    text(22,y+65,'Allocation is not peak RAM. CPU utilization and peak RAM were not measured. Disk I/O is excluded.',13,color='#536278')
    text(22,y+86,f'Run {run_id} · one Ryzen 5 5600X / Windows 11 machine · JSON uses different syntax and escaping.',12,color='#536278')
    out.append('</g></svg>');content='\n'.join(out)+'\n'
    if not path.exists() or path.read_text(encoding='utf-8')!=content: path.write_text(content,encoding='utf-8')
    return width,height,evidence
