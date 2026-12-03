"""Exact-value tables and fair comparisons for the six-task performance report."""
from __future__ import annotations

SIZES=('Small','Medium','Large')
OPERATIONS=('Read','Write')
LIBRARIES=('YamlDotNet','YamlLib','System.Text.Json')
RUNTIMES=('.NET 10','.NET 11')


def key(row): return row['operation'],row['size'],row['library'],row['runtime']
def interval_overlap(a,b): return not(a['mean']+a['error']<b['mean']-b['error'] or b['mean']+b['error']<a['mean']-a['error'])


def compare_runs(meta, rows, previous):
    result={'schema_version':1,'current_run':meta['run_id'],'previous_run':None,
            'units':{'time':'ns/op','allocation':'B/op','change':'percent'},
            'comparable':False,'reasons':[],'same_measured_binaries':False,'rows':[]}
    if previous is None:
        result['reasons']=['No previous run was selected.'];return result
    prior=previous['meta'];result['previous_run']=prior['run_id']
    for field,label in (('fixtures','Payload sizes or hashes differ.'),('configuration','Benchmark configurations differ.')):
        if meta[field]!=prior[field]: result['reasons'].append(label)
    environment=lambda m:[(h['ProcessorName'],h['OsVersion'],h['RuntimeVersion']) for h in m['hosts']]
    if environment(meta)!=environment(prior): result['reasons'].append('Machine, OS or runtime versions differ.')
    result['comparable']=not result['reasons']
    result['same_measured_binaries']=bool(meta.get('binaries')) and meta['binaries']==prior.get('binaries')
    old={key(r):r for r in previous['rows']}
    for r in rows:
        a=old.get(key(r))
        if a is None: continue
        result['rows'].append({'operation':r['operation'],'size':r['size'],'library':r['library'],'runtime':r['runtime'],
            'previous_mean_ns':a['mean'],'current_mean_ns':r['mean'],
            'previous_error_ns':a['error'],'current_error_ns':r['error'],
            'previous_allocated_bytes':a['allocated'],'current_allocated_bytes':r['allocated'],
            'time_change_percent':(r['mean']/a['mean']-1)*100 if result['comparable'] else None,
            'allocation_change_percent':(r['allocated']/a['allocated']-1)*100 if result['comparable'] and a['allocated'] else None,
            'timing_evidence':('Intervals overlap' if interval_overlap(a,r) else 'Intervals separated') if result['comparable'] else 'Not comparable'})
    return result


def table(lines,columns,rows):
    lines.extend(['','| '+' | '.join(columns)+' |','| '+' | '.join('---' for _ in columns)+' |'])
    lines.extend('| '+' | '.join(str(v) for v in row)+' |' for row in rows)
    lines.append('')


def tables(meta,rows,comparison,snapshot_path):
    ix={key(r):r for r in rows}
    lines=['','<details>','<summary>Exact values and comparison with the previous run</summary>','',
           f'Current measured run: `{meta["run_id"]}`. Measured source: `{meta["commit"]}`. These are saved measurements; regenerating this page does not measure new performance.','',
           '**Units:** time is **ns/op** (1,000 ns = 1 µs); allocation is **B/op**. Error is the 99.9% interval half-width. Values have three decimal places; unrounded numbers are in the snapshot. Each row represents one read or write, not a whole batch.']
    if meta.get('worktree_status'): lines+=['','The measured working tree contained uncommitted changes. Source and binary hashes in the snapshot identify the measured inputs; the commit alone is insufficient.']
    for operation in OPERATIONS:
        lines+=['',f'### Actual {operation.lower()} values']
        values=[]
        for size in SIZES:
            for library in LIBRARIES:
                for runtime in RUNTIMES:
                    r=ix[operation,size,library,runtime]
                    values.append([size,runtime,library,f'{r["mean"]:.3f}',f'{r["error"]:.3f}',str(r['allocated'])])
        table(lines,['Size','Runtime','Library','Mean (ns/op)','Error ± (ns/op)','Allocated (B/op)'],values)
    lines+=['','### YamlLib changes between runs']
    if comparison['previous_run']:
        lines+=['',f'Previous run: `{comparison["previous_run"]}`. Current run: `{comparison["current_run"]}`.']
        if comparison['same_measured_binaries']:
            lines+=['','**The measured library and benchmark binaries are identical. These differences describe run-to-run variation, not a code improvement.**']
        if comparison['comparable']:
            lines+=['','Matching payload hashes, benchmark settings, machine, OS and runtime versions. Negative changes mean less time or allocation. Overlapping intervals do not establish an improvement.']
        else: lines+=['','**Runs are not comparable:** '+' '.join(comparison['reasons'])+' Changes are not ranked.']
        values=[]; ix={key(r):r for r in comparison['rows']}
        for operation in OPERATIONS:
            for size in SIZES:
                for runtime in RUNTIMES:
                    r=ix.get((operation,size,'YamlLib',runtime))
                    if not r: continue
                    time='—' if r['time_change_percent'] is None else f'{r["time_change_percent"]:+.1f}%'
                    allocation='—' if r['allocation_change_percent'] is None else f'{r["allocation_change_percent"]:+.1f}%'
                    values.append([operation+' '+size.lower(),runtime,f'{r["previous_mean_ns"]:.3f}',f'{r["current_mean_ns"]:.3f}',time,
                                   r['previous_allocated_bytes'],r['current_allocated_bytes'],allocation,r['timing_evidence']])
        table(lines,['Task','Runtime','Previous ns/op','Current ns/op','Time change','Previous B/op','Current B/op','Allocation change','Timing evidence'],values)
    else: lines+=['','No previous run is available. The next fresh run will compare with this one.']
    lines+=['',f'For AI analysis: [unrounded measurements and provenance]({snapshot_path}), [all-library run comparison](run-comparison.json), and [report/image hashes](report-manifest.json). Join rows by operation + size + library + runtime; keep the two runtimes separate.','',
            'These quick measurements do not measure CPU utilization or peak RAM, and do not establish feature coverage.','', '</details>']
    return lines
