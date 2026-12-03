"""Two grouped bar charts: labels beside every bar, a heading above each task."""
from __future__ import annotations
import argparse, json, math
from pathlib import Path
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt

COLORS={('YamlDotNet','.NET 10'):'#9d6928',('YamlDotNet','.NET 11'):'#d5a35b',('YamlLib','.NET 10'):'#1c64b5',('YamlLib','.NET 11'):'#70a1d9',('System.Text.Json','.NET 10'):'#237b62',('System.Text.Json','.NET 11'):'#77ac98'}


def relative_speed(ratio, uncertain, reference):
    if reference: return '1× reference'
    if round(ratio,2)==1: result='same speed'
    elif ratio>1: result=(f'{ratio:.2f}× faster' if ratio<2 else f'{ratio:.1f}× faster')
    else: result=f'{1/ratio:.2f}× slower'
    return ('~' if uncertain else '')+result


def draw(payload, out, metric):
    entries=[]; headings=[]; y=1.5
    for operation,offset in (('Read',0),('Write',2)):
        for group in payload['groups']:
            headings.append((y-1.2, f'{operation} {group["size"]} — {group["size_description"]}'))
            for record in group['rows']:
                entries.append((y,group,record,record['cells'][offset+(metric=='allocation')])); y+=1
            y+=2.2
    plt.rcParams.update({'font.family':'DejaVu Sans','svg.fonttype':'none','svg.hashsalt':'yamllib-summary','font.size':10})
    fig,ax=plt.subplots(figsize=(12,11),dpi=120)
    fig.patch.set_facecolor('white');fig.subplots_adjust(left=.19,right=(.96 if metric=='speed' else .86),top=.995,bottom=.065)
    scale=1 if metric=='speed' else 100
    maximum=max(c['value']*scale for _,_,_,c in entries)
    axis_end=max(1,math.ceil(maximum/5)*5) if metric=='speed' else max(100,math.ceil(maximum/25)*25)
    ax.set_xlim(0,axis_end*(1.15 if metric=='speed' else 1.02));ax.set_ylim(y-.7,-.5)
    step=max(1,math.ceil(axis_end/5)) if metric=='speed' else 25
    ax.set_xticks(range(0,int(axis_end)+1,step))
    ax.xaxis.set_major_formatter(matplotlib.ticker.StrMethodFormatter('{x:,.0f}'))
    ax.set_axisbelow(True);ax.grid(axis='x',color='#dfe5ec',linewidth=.65)
    ax.axvline(1 if metric=='speed' else 100,color='#9d6928',linestyle='--',linewidth=.9)
    for pos,group,record,cell in entries:
        value=cell['value']*scale
        ax.barh(pos,value,height=.72,color=COLORS[(record['library'],record['runtime'])])
        if metric=='speed':
            caption='1' if record['library']=='YamlDotNet' and record['runtime']=='.NET 10' else f'{value:.1f}' if value>=2 else f'{value:.2f}'.rstrip('0').rstrip('.')
            ax.annotate(caption,(value,pos),xytext=(5,0),textcoords='offset points',ha='left',va='center',fontsize=9.4,color='#17243a',annotation_clip=False)
        else:
            amount=cell['actual']
            caption=f'{amount/1048576:,.2f} MB' if amount>=1048576 else f'{amount/1024:,.1f} KB' if amount>=1024 else f'{amount:,.0f} B'
            fy=fig.transFigure.inverted().transform(ax.transData.transform((0,pos)))[1]
            fig.text(.985,fy,caption,ha='right',va='center',fontsize=9.4,color='#17243a')
    # Figure coordinates prevent bars/grid clipping labels; all labels share one left edge.
    def text_y(pos): return fig.transFigure.inverted().transform(ax.transData.transform((0,pos)))[1]
    for pos,caption in headings:
        fig.text(.012,text_y(pos),caption,ha='left',va='center',fontsize=11,fontweight='bold',color='#17243a')
    for pos,_,record,_ in entries:
        caption=('JSON' if record['library']=='System.Text.Json' else record['library'])+' '+record['runtime']
        fig.text(.012,text_y(pos),caption,ha='left',va='center',fontsize=9.4,color='#20314a')
    ax.set_yticks([]);ax.tick_params(axis='x',length=0,labelsize=9,pad=6)
    ax.spines[['left','right','top']].set_visible(False);ax.spines['bottom'].set_color('#becad8')
    ax.set_xlabel(('Speed — YamlDotNet .NET 10 = 1 · higher is better' if metric=='speed' else 'Allocated memory — % of YamlDotNet .NET 10 · lower is better'),loc='left',fontsize=10,labelpad=9)
    target=out/('summary-speed.svg' if metric=='speed' else 'summary-allocation.svg')
    fig.savefig(target,format='svg',facecolor='white',metadata={'Date':None,'Creator':'YamlLib / Matplotlib'})
    target.write_text('\n'.join(line.rstrip() for line in target.read_text(encoding='utf-8').splitlines())+'\n',encoding='utf-8',newline='\n')
    fig.savefig(target.with_suffix('.png'),format='png',facecolor='white',dpi=120);plt.close(fig)


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('input',type=Path);parser.add_argument('output',type=Path)
    args=parser.parse_args();payload=json.loads(args.input.read_text(encoding='utf-8'))
    for metric in ('speed','allocation'):draw(payload,args.output,metric)
