"""Render the saved benchmark comparison with Matplotlib; no benchmarks run."""
from __future__ import annotations
import argparse, json, math, textwrap
from pathlib import Path
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import Patch

COLORS={('YamlDotNet','.NET 10'):'#9d6928',('YamlDotNet','.NET 11'):'#d5a35b',('YamlLib','.NET 10'):'#1c64b5',('YamlLib','.NET 11'):'#70a1d9',('System.Text.Json','.NET 10'):'#237b62',('System.Text.Json','.NET 11'):'#77ac98'}


def render(payload,target):
    groups=payload['groups']; run_id=payload['run_id']; entries=[]; headings=[]; boundaries=[]; position=0
    for group in groups:
        for p,operation in enumerate(('Read','Write')):
            start=position
            for record in group['rows']:
                speed,allocation=record['cells'][p*2:p*2+2]
                entries.append((position,record,speed,allocation,group))
                position+=1
            center=(start+position-1)/2
            name='\n'.join(textwrap.wrap(group['label'].replace(' · ',' — '),width=30))
            headings.append((center,name+'\n'+operation))
            position+=1.1
        boundaries.append(position-.55);position+=.5
    height=max(8,position*.14+.9)
    plt.rcParams.update({'font.family':'DejaVu Sans','svg.fonttype':'none','svg.hashsalt':'yamllib-performance','font.size':10})
    fig,ax=plt.subplots(figsize=(12.5,height),dpi=110)
    fig.patch.set_facecolor('white'); ax.set_facecolor('white')
    fig.subplots_adjust(left=.26,right=.985,top=.996,bottom=.95/height)
    legend=[Patch(facecolor=color,label=('JSON' if lib=='System.Text.Json' else lib)+' '+runtime) for (lib,runtime),color in COLORS.items()]
    fig.legend(handles=legend,loc='lower left',bbox_to_anchor=(.012,.003),ncol=6,frameon=False,fontsize=8.3,columnspacing=1,handlelength=1,handletextpad=.45)
    max_index=max(speed['value']*100 for _,_,speed,_,_ in entries)
    axis_end=math.ceil(max_index/500)*500
    # Extra axis space accommodates absolute-value labels without another panel.
    ax.set_xlim(0,axis_end*1.35); ax.set_ylim(position-.1,-1)
    ax.set_xticks(range(0,int(axis_end)+1,1000)); ax.xaxis.set_major_formatter(matplotlib.ticker.StrMethodFormatter('{x:,.0f}'))
    ax.set_axisbelow(True); ax.grid(axis='x',color='#dce2e9',linewidth=.65)
    ax.axvline(100,color='#9d6928',linestyle='--',linewidth=.9,zorder=1)
    for center,name in headings:
        ax.text(-.31,center,name,transform=ax.get_yaxis_transform(),ha='left',va='center',fontsize=9,fontweight='normal',color='#20314a',linespacing=1.35)
    for y,record,speed,allocation,group in entries:
        color=COLORS[(record['library'],record['runtime'])]
        ax.barh(y,speed['value']*100,height=.72,color=color,edgecolor='none')
        ratio=speed['value']
        if record['library']=='YamlDotNet' and record['runtime']=='.NET 10':
            multiplier='1× reference'
        elif round(ratio,2)==1:
            multiplier='about the same'
        elif ratio>1:
            multiplier=(f'{ratio:.2f}× faster' if ratio<2 else f'{ratio:.1f}× faster')
        else:
            multiplier=f'{1/ratio:.2f}× slower'
        if speed['uncertain']: multiplier='~'+multiplier
        annotation=f'{multiplier} · {allocation["value"]*100:.1f}% allocated'
        ax.annotate(annotation,(speed['value']*100,y),xytext=(5,0),textcoords='offset points',ha='left',va='center',fontsize=8.5,color='#17243a',annotation_clip=False)
    ax.set_yticks([]);ax.tick_params(axis='x',labelsize=9,length=0,pad=7)
    ax.spines[['left','right','top']].set_visible(False);ax.spines['bottom'].set_color('#becad8')
    ax.set_xlabel('Relative speed · YamlDotNet .NET 10 = 100 · higher is better',fontsize=9.5,loc='left',labelpad=10)
    fig.savefig(target,format='svg',facecolor='white',metadata={'Date':None,'Creator':'YamlLib performance report / Matplotlib'})
    target.write_text('\n'.join(line.rstrip() for line in target.read_text(encoding='utf-8').splitlines())+'\n',encoding='utf-8')
    fig.savefig(target.with_suffix('.png'),format='png',facecolor='white',dpi=110)
    plt.close(fig)


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('input',type=Path);parser.add_argument('svg',type=Path)
    args=parser.parse_args();render(json.loads(args.input.read_text(encoding='utf-8')),args.svg)
