"""Publish versioned report images and verify that the Markdown uses the selected run."""
from __future__ import annotations
import hashlib,json,math,re
from pathlib import Path
from quick_report_tables import compare_runs


def digest(path): return hashlib.sha256(path.read_bytes()).hexdigest()
def read(path): return json.loads(path.read_text(encoding='utf-8-sig'))


def image_assets(base):
    folder=base/'generated';folder.mkdir(exist_ok=True)
    result={}
    for metric in ('speed','allocation'):
        result[metric]={}
        for extension in ('png','svg'):
            source=base/f'summary-{metric}.{extension}';sha=digest(source)
            target=folder/f'summary-{metric}-{sha[:16]}.{extension}'
            if target.exists() and digest(target)!=sha: raise ValueError('Generated image hash collision or corrupted asset.')
            if not target.exists(): target.write_bytes(source.read_bytes())
            result[metric][extension]={'path':target.relative_to(base).as_posix(),'sha256':sha}
    return result


def verify_report(base):
    base=Path(base).resolve();manifest=read(base/'report-manifest.json')
    if manifest.get('schema_version')!=1: raise ValueError('Unknown report manifest version.')
    def checked(info):
        path=(base/info['path']).resolve()
        if not path.is_relative_to(base): raise ValueError('Report artifact is outside the performance directory.')
        if not path.is_file() or digest(path)!=info['sha256']: raise ValueError('Report artifact hash mismatch: '+info['path'])
        return path
    snapshot_path=checked(manifest['snapshot']);snapshot=read(snapshot_path)
    index_path=(base/read(base/'quick-latest.json')['snapshot']).resolve()
    if index_path!=snapshot_path or snapshot['meta']['run_id']!=manifest['run_id']: raise ValueError('Report does not use the selected latest run.')
    markdown=checked(manifest['markdown']).read_text(encoding='utf-8')
    expected=[]
    for metric in ('speed','allocation'):
        for extension in ('png','svg'):
            info=manifest['images'][metric][extension];path=checked(info)
            if info['sha256'][:16] not in path.name: raise ValueError('Image path lacks its content hash.')
            alias=base/f'summary-{metric}.{extension}'
            if digest(alias)!=info['sha256']: raise ValueError('Latest image alias is stale.')
        expected.append(manifest['images'][metric]['png']['path'])
    if re.findall(r'!\[[^\]]*\]\(([^)]+)\)',markdown)!=expected: raise ValueError('Markdown embeds stale or unexpected images.')
    values=read(checked(manifest['chart_values']))
    rows=snapshot['rows'];ix={(r['operation'],r['size'],r['library'],r['runtime']):r for r in rows}
    if len(values)!=36 or len(ix)!=36: raise ValueError('Incomplete current-value matrix.')
    seen=set()
    for v in values:
        operation,size=v['case'].split();key=(operation,size.title(),v['library'],v['runtime'])
        if key in seen: raise ValueError('Duplicate chart value.')
        seen.add(key);r=ix[key];ref=ix[operation,size.title(),'YamlDotNet','.NET 10']
        if (v['time_ns'],v['error_ns'],v['allocated_bytes'])!=(r['mean'],r['error'],r['allocated']): raise ValueError('Chart values use different measurements.')
        if not math.isclose(v['speed_factor'],ref['mean']/r['mean'],rel_tol=1e-12) or not math.isclose(v['allocation_percent'],100*r['allocated']/ref['allocated'],rel_tol=1e-12): raise ValueError('Chart ratios are incorrect.')
    previous=read(checked(manifest['previous_snapshot'])) if manifest.get('previous_snapshot') else None
    if read(checked(manifest['comparison']))!=compare_runs(snapshot['meta'],rows,previous): raise ValueError('Run comparison disagrees with measured snapshots.')
    return manifest


if __name__=='__main__':
    import argparse,sys
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--directory',type=Path,default=Path(__file__).resolve().parents[2]/'docs/performance')
    args=parser.parse_args()
    try:
        manifest=verify_report(args.directory)
        print(f'Verified {manifest["run_id"]}: two current embedded charts, 36 exact values and run-comparison data.')
    except (OSError,ValueError,KeyError,TypeError) as error:
        print(f'error: {error}',file=sys.stderr);sys.exit(2)
