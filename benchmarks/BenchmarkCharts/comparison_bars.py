"""Cached Matplotlib rendering for the single-column performance chart."""
from __future__ import annotations
import hashlib, json, os, struct, subprocess, sys, tempfile
from pathlib import Path


def write_chart(groups,path,run_id):
    renderer=Path(__file__).with_name('matplotlib_report_chart.py')
    payload={'groups':groups,'run_id':run_id}
    input_hash=hashlib.sha256(json.dumps(payload,sort_keys=True,ensure_ascii=False).encode()+renderer.read_text(encoding='utf-8').encode('utf-8')).hexdigest()
    png=path.with_suffix('.png');stamp=path.with_suffix('.render.json')
    cache=json.loads(stamp.read_text(encoding='utf-8')) if stamp.exists() else {}
    valid=cache.get('input_sha256')==input_hash and path.exists() and png.exists()
    if valid:
        valid=cache.get('svg_sha256')==hashlib.sha256(path.read_bytes()).hexdigest() and cache.get('png_sha256')==hashlib.sha256(png.read_bytes()).hexdigest()
    if not valid:
        with tempfile.TemporaryDirectory(prefix='yaml-plot-') as tmp:
            source=Path(tmp)/'inputs.json';source.write_text(json.dumps(payload,ensure_ascii=False),encoding='utf-8')
            result=subprocess.run([sys.executable,str(renderer),str(source),str(path.resolve())],capture_output=True,text=True)
            if result.returncode: raise ValueError('Matplotlib rendering failed. Install matplotlib or provide its directory with PYTHONPATH. '+result.stderr[-1800:])
        stamp.write_text(json.dumps(dict(input_sha256=input_hash,svg_sha256=hashlib.sha256(path.read_bytes()).hexdigest(),png_sha256=hashlib.sha256(png.read_bytes()).hexdigest()),indent=2)+'\n',encoding='utf-8')
    evidence=[]
    for group in groups:
        for record in group['rows']:
            for i,cell in enumerate(record['cells']):
                evidence.append(dict(suite=group['suite'],scenario=group['key'],library=record['library'],runtime=record['runtime'],operation=group['read'] if i<2 else group['write'],metric=cell['metric'],value=cell['value']*100,ratio=cell['value'],actual=cell['actual'],uncertain=cell['uncertain'],reference_library='YamlDotNet',reference_runtime='.NET 10'))
    width,height=struct.unpack('>II',png.read_bytes()[16:24])
    return width,height,evidence
