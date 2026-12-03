"""Validate the three-size BDN run, archive evidence, and write two simple charts."""
from __future__ import annotations
import argparse, hashlib, json, math, re, shutil, subprocess, sys
from pathlib import Path
from matplotlib_summary_charts import draw
from quick_report_tables import compare_runs, tables
from report_assets import image_assets, verify_report

SIZES={'Small':(768,2),'Medium':(4096,16),'Large':(262144,1024)}
LIBRARIES={'YamlDotNet':'YamlDotNet','YamlLib':'YamlLib','Json':'System.Text.Json'}


def digest(path): return hashlib.sha256(path.read_bytes()).hexdigest()
def read(path): return json.loads(path.read_text(encoding='utf-8-sig'))
def write(path, value): path.write_text(json.dumps(value,ensure_ascii=False,allow_nan=False,indent=2)+'\n',encoding='utf-8',newline='\n')
def git(root,*args): return subprocess.check_output(['git','-C',str(root),*args],text=True).strip()
def overlaps(a,b): return not(a['mean']+a['error']<b['mean']-b['error'] or b['mean']+b['error']<a['mean']-a['error'])
def validate_snapshot(path):
    value=read(path);meta=value['meta'];rows=value['rows'];folder=path.parent
    keys={(r['runtime'],r['operation'],r['size'],r['library']) for r in rows}
    expected={(f'.NET {n}',op,size,lib) for n in (10,11) for op in ('Read','Write') for size in SIZES for lib in LIBRARIES.values()}
    if len(rows)!=36 or keys!=expected: raise ValueError('Snapshot does not contain the complete three-size matrix.')
    for r in rows:
        if r['mean']<=0 or not all(math.isfinite(r[k]) and r[k]>=0 for k in ('mean','error','allocated')): raise ValueError('Invalid snapshot measurement.')
    for source in meta['sources']:
        target=folder/source['path']
        if not target.exists(): target=folder/source['path'].replace('/results/','/')
        if digest(target)!=source['sha256']: raise ValueError('Archived BenchmarkDotNet export hash mismatch.')
        exported=read(target)
        runtime='.NET 10' if source['path'].startswith('net10/') else '.NET 11'
        recorded={(r['operation'],r['size'],r['library']):r for r in rows if r['runtime']==runtime}
        if len(exported['Benchmarks'])!=18: raise ValueError('Incomplete archived export.')
        for entry in exported['Benchmarks']:
            match=re.fullmatch(r'(Read|Write)(YamlLib|YamlDotNet|Json)',entry['Method'])
            size=re.fullmatch(r'Size=(Small|Medium|Large)',entry['Parameters'])
            if not match or not size: raise ValueError('Unexpected archived benchmark.')
            r=recorded[(match[1],size[1],LIBRARIES[match[2]])];stats=entry['Statistics']
            if (r['mean'],r['error'],r['allocated'])!=(stats['Mean'],stats['ConfidenceInterval']['Margin'],entry['Memory']['BytesAllocatedPerOperation']):
                raise ValueError('Normalized snapshot disagrees with the original BenchmarkDotNet export.')
    for fixture in meta['fixtures']:
        for ext in ('yaml','json'):
            target=folder/'fixtures'/(fixture['size']+'.'+ext)
            if digest(target)!=fixture[ext+'_sha256'] or target.stat().st_size!=fixture[ext+'_bytes']:
                raise ValueError('Archived payload hash or size mismatch.')
    return value


def main():
    p=argparse.ArgumentParser(description=__doc__)
    sources=p.add_mutually_exclusive_group(required=True)
    sources.add_argument('--run',type=Path);sources.add_argument('--snapshot',type=Path)
    p.add_argument('--compare',type=Path)
    args=p.parse_args();root=Path(__file__).resolve().parents[2];base=root/'docs/performance'
    if args.snapshot:
        snapshot=validate_snapshot(args.snapshot);meta=snapshot['meta'];rows=snapshot['rows']
        destination=args.snapshot.resolve().parent;fixtures=meta['fixtures'];hosts=meta['hosts']
    else:
        run=args.run.resolve();meta=read(run/'manifest.json');destination=base/'quick-runs'/meta['run_id']
        if destination.exists(): raise ValueError('Run ID already archived; refusing to overwrite its evidence.')
        rows=[]; hosts=[]; sources=[]
        for major in (10,11):
            folder=run/f'net{major}'
            source=folder/'results/SizeBenchmarks-report-full.json'; data=read(source)
            host=data['HostEnvironmentInfo'];hosts.append(host)
            if not host['RuntimeVersion'].startswith(f'.NET {major}.'): raise ValueError('Unexpected host runtime.')
            if len(data['Benchmarks'])!=18: raise ValueError('Expected exactly 18 completed tasks per runtime.')
            for b in data['Benchmarks']:
                match=re.fullmatch(r'(Read|Write)(YamlLib|YamlDotNet|Json)',b['Method'])
                size=re.fullmatch(r'Size=(Small|Medium|Large)',b['Parameters'])
                if not match or not size: raise ValueError('Unexpected benchmark method or size.')
                stats=b['Statistics']; mean=stats['Mean']; error=stats['ConfidenceInterval']['Margin']; allocation=b['Memory']['BytesAllocatedPerOperation']
                if stats['N']!=5 or not all(isinstance(v,(int,float)) and math.isfinite(v) and v>=0 for v in (mean,error,allocation)) or mean==0:
                    raise ValueError('Incomplete time or allocation measurement.')
                actual=[m for m in b['Measurements'] if m['IterationMode']=='Workload' and m['IterationStage']=='Actual']
                if len(actual)!=5 or any(m['Operations']<8 or m['Operations']%8 for m in actual): raise ValueError('Benchmark configuration changed.')
                rows.append(dict(runtime=f'.NET {major}',operation=match[1],size=size[1],library=LIBRARIES[match[2]],mean=mean,error=error,allocated=allocation,operations_per_iteration=[m['Operations'] for m in actual]))
            sources.append(dict(path=f'net{major}/{source.name}',sha256=digest(source)))
        ix={(r['runtime'],r['operation'],r['size'],r['library']):r for r in rows}
        if len(ix)!=36: raise ValueError('Duplicate or missing comparison rows.')
        fixtures=[]
        for size,(expected,count) in SIZES.items():
            info={'size':size,'records':count}
            for ext in ('yaml','json'):
                source=run/f'net10/fixtures/{size}.{ext}'; other=run/f'net11/fixtures/{size}.{ext}'
                if digest(source)!=digest(other): raise ValueError('Runtime inputs differ.')
                info[ext+'_bytes']=source.stat().st_size;info[ext+'_sha256']=digest(source)
            if info['yaml_bytes']!=expected: raise ValueError('Advertised YAML size is wrong.')
            fixtures.append(info)
        meta.update(commit=git(root,'rev-parse','HEAD'),branch=git(root,'branch','--show-current'),worktree_status=git(root,'status','--porcelain'),hosts=hosts,sources=sources,fixtures=fixtures,
                    configuration={'toolchain':'InProcessNoEmit','strategy':'Throughput','warmup_iterations':2,'measurement_iterations':5,'iteration_target_ms':10,'batch_operations':8,'outliers':'DontRemove','tiered_compilation':False,'memory_diagnoser':True,'forced_gc':False})
        inputs=list((root/'benchmarks/YamlLib.SizeBenchmarks').glob('*.cs'))+list((root/'benchmarks/YamlLib.SizeBenchmarks').glob('*.csproj'))+list((root/'src/YamlLib').rglob('*.cs'))+[root/'Directory.Build.props',root/'global.json',root/'src/YamlLib/YamlLib.csproj']
        meta['renderer_sha256']=digest(Path(__file__).with_name('matplotlib_summary_charts.py'))
        meta['source_sha256']={str(f.relative_to(root)).replace('\\','/'):digest(f) for f in inputs if not {'bin','obj'}.intersection(f.relative_to(root).parts)}
        meta['binaries']={}
        for major in (10,11):
            for name in ('YamlLib.SizeBenchmarks.dll','YamlLib.dll','YamlDotNet.dll','BenchmarkDotNet.dll'):
                f=root/f'benchmarks/YamlLib.SizeBenchmarks/bin/Release/net{major}.0/{name}'
                meta['binaries'][f'net{major}/{name}']=digest(f)
    ix={(r['runtime'],r['operation'],r['size'],r['library']):r for r in rows}
    previous_path=args.compare
    latest=base/'quick-latest.json'
    if previous_path is None:
        if args.snapshot and meta.get('previous_snapshot'): previous_path=base/meta['previous_snapshot']
        elif not args.snapshot and latest.exists(): previous_path=base/read(latest)['snapshot']
    if previous_path and previous_path.resolve()==(destination/'results.json').resolve(): previous_path=None
    if not args.snapshot and previous_path: meta['previous_snapshot']=str(previous_path.resolve().relative_to(base)).replace('\\','/')
    previous=validate_snapshot(previous_path) if previous_path else None
    comparison=compare_runs(meta,rows,previous)
    comparable=comparison['comparable']
    payload={'groups':[]}; values=[]
    for size,(n,count) in SIZES.items():
        label={'Small':'768 B of mixed data','Medium':'4 KB of mixed data','Large':'256 KB of mixed data'}[size]
        group=dict(suite='quick',size=size.lower(),size_description=label,rows=[])
        for library in LIBRARIES.values():
            for major in (10,11):
                record=dict(library=library,runtime=f'.NET {major}',cells=[])
                for op in ('Read','Write'):
                    r=ix[(record['runtime'],op,size,library)];ref=ix[('.NET 10',op,size,'YamlDotNet')]
                    uncertain=overlaps(r,ref) or max(r['error']/r['mean'],ref['error']/ref['mean'])>=.5
                    if library!='YamlDotNet':
                        other=ix[(record['runtime'],op,size,'System.Text.Json' if library=='YamlLib' else 'YamlLib')]
                        uncertain=uncertain or overlaps(r,other)
                    record['cells'].extend([dict(value=ref['mean']/r['mean'],actual=r['mean'],uncertain=uncertain),dict(value=r['allocated']/ref['allocated'],actual=r['allocated'],uncertain=False)])
                    values.append(dict(case=op+' '+size.lower(),library=library,runtime=record['runtime'],speed_factor=ref['mean']/r['mean'],time_ns=r['mean'],error_ns=r['error'],allocated_bytes=r['allocated'],allocation_percent=100*r['allocated']/ref['allocated'],uncertain=uncertain))
                group['rows'].append(record)
        payload['groups'].append(group)
    if not args.snapshot:
        destination.mkdir(parents=True)
        for major in (10,11):
            folder=destination/f'net{major}';folder.mkdir()
            for source in (run/f'net{major}/results').glob('SizeBenchmarks-report*'):
                if source.suffix in ('.csv','.md','.json'): shutil.copyfile(source,folder/source.name)
        shutil.copytree(run/'net10/fixtures',destination/'fixtures')
        write(destination/'results.json',{'meta':meta,'rows':rows})
        write(destination/'chart-values.json',values)
    chart_output=base if args.snapshot else destination
    for metric in ('speed','allocation'): draw(payload,chart_output,metric)
    lines=['# YamlLib performance','', '**Six tasks. Three libraries. .NET 10 and 11.**','',
           '| Input | YAML size (UTF-8) | Equivalent JSON size | Mixed records |','| --- | ---: | ---: | ---: |']
    for info in fixtures: lines.append(f'| {info["size"]} | {info["yaml_bytes"]:,} B | {info["json_bytes"]:,} B | {info["records"]:,} |')
    lines+=['','Each record contains whole numbers, a large integer, a decimal, a fraction, an on/off value, text and a nullable text value. Every size uses the same structure; extra text is spread across the records. **KB = 1,024 bytes; MB = 1,048,576 bytes.**','',
            '**Speed: higher is better.** YamlDotNet .NET 10 = **1** for each task. A value of **7.7** means 7.7 times its throughput.','',
            '![Read and write speed for small, medium and large mixed data](@@SPEED_IMAGE@@)','',
            '**Allocated memory: lower is better.** Bars show a percentage of the same reference; actual allocated amounts are aligned on the right.','',
            '![Allocated memory for small, medium and large mixed data](@@ALLOCATION_IMAGE@@)','',
            '**Quick comparison, not a precision ranking.** Five short measurements per task. Close or variable timings can change between runs; exact timings and uncertainty are kept in the evidence. Both runtimes use optimized JIT from startup (tiered compilation disabled).','',
            'Read = text to app data. Write = app data to text. File I/O is excluded. Both YAML readers receive identical text; JSON represents the same values. Allocation means managed bytes per operation, not peak RAM. CPU utilization was not measured.','',
            f'Run `{meta["run_id"]}` · [Exact measurements and provenance](quick-runs/{meta["run_id"]}/REPORT.md) · [Earlier broad tests](details.md)','',
            'Run the complete quick comparison: `./tools/Run-QuickPerformance.ps1`. The runner enforces a 30-second budget, including build, both runtimes and report generation. Initial dependency installation may need a separate preparation build.']
    detail=['# Exact quick-run measurements','',f'Run `{meta["run_id"]}` · source `{meta["commit"]}` · branch `{meta["branch"]}`','',
            'The full working-tree status, source/binary/input hashes, runtime environment and unrounded measurements are in [results.json](results.json). A dirty tree is recorded explicitly; the commit alone does not identify every input.','',
            '| Task | Library | Runtime | Mean (µs/op) | 99.9% interval half-width (µs) | Allocated bytes/op |','| --- | --- | --- | ---: | ---: | ---: |']
    for v in values: detail.append(f'| {v["case"]} | {v["library"]} | {v["runtime"]} | {v["time_ns"]/1000:,.3f} | {v["error_ns"]/1000:,.3f} | {v["allocated_bytes"]:,} |')
    if previous:
        lines+=['',f'Previous quick run: `{previous["meta"]["run_id"]}`. '+('Matching inputs and settings; YamlLib changes are in the evidence.' if comparable else 'Inputs, runtime or settings differ; performance changes are not ranked.')]
        detail+=['','## Previous run','',f'Previous source: `{previous["meta"]["commit"]}`. Current source: `{meta["commit"]}`.']
        if comparable:
            old={(r['runtime'],r['operation'],r['size'],r['library']):r for r in previous['rows']}
            detail+=['','Negative changes mean less time or allocation. Overlapping intervals do not establish an improvement.','', '| YamlLib task | Runtime | Time change | Allocation change | Timing evidence |','| --- | --- | ---: | ---: | --- |']
            for r in rows:
                if r['library']!='YamlLib': continue
                a=old[(r['runtime'],r['operation'],r['size'],r['library'])]
                detail.append(f'| {r["operation"]} {r["size"]} | {r["runtime"]} | {(r["mean"]/a["mean"]-1)*100:+.1f}% | {(r["allocated"]/a["allocated"]-1)*100:+.1f}% | '+('Intervals overlap' if overlaps(a,r) else 'Intervals separated')+' |')
        else: detail+=['','Inputs, runtime or configuration differ. No change ranking is presented.']
    if not args.snapshot: (destination/'REPORT.md').write_text('\n'.join(detail)+'\n',encoding='utf-8')
    # Publish only a fully validated matrix and both fully rendered images.
    for name in ('summary-speed.svg','summary-speed.png','summary-allocation.svg','summary-allocation.png'):
        if not args.snapshot: shutil.copyfile(destination/name,base/name)
    write(base/'summary-values.json',values)
    write(base/'run-comparison.json',comparison)
    snapshot_path=(destination/'results.json').relative_to(base).as_posix()
    lines+=tables(meta,rows,comparison,snapshot_path)
    images=image_assets(base)
    markdown=('\n'.join(lines)+'\n').replace('@@SPEED_IMAGE@@',images['speed']['png']['path']).replace('@@ALLOCATION_IMAGE@@',images['allocation']['png']['path'])
    (base/'latest.md').write_text(markdown,encoding='utf-8',newline='\n')
    artifact=lambda path:{'path':path.relative_to(base).as_posix(),'sha256':digest(path)}
    manifest={'schema_version':1,'run_id':meta['run_id'],'snapshot':artifact(destination/'results.json'),
              'previous_snapshot':artifact(previous_path.resolve()) if previous_path else None,
              'chart_values':artifact(base/'summary-values.json'),'comparison':artifact(base/'run-comparison.json'),
              'markdown':artifact(base/'latest.md'),'images':images,
              'generator_sha256':digest(Path(__file__)),'renderer_sha256':digest(Path(__file__).with_name('matplotlib_summary_charts.py'))}
    write(base/'report-manifest.json',manifest)
    write(latest,{'snapshot':snapshot_path})
    verify_report(base)
    print(f'{base/"latest.md"}\n36 validated measurements; three exact-value/comparison tables; both embedded charts verified against the selected run.')


if __name__=='__main__':
    try: main()
    except (OSError,ValueError,KeyError,TypeError) as error:
        print(f'error: {error}',file=sys.stderr);sys.exit(2)
