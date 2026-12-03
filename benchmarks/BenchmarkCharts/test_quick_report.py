"""Focused checks for exact tables, compatible comparisons and stale report detection."""
from __future__ import annotations
import copy,hashlib,json,re,shutil,tempfile,unittest
from pathlib import Path
from quick_report_tables import compare_runs,tables
from report_assets import verify_report

ROOT=Path(__file__).resolve().parents[2]
BASE=ROOT/'docs/performance'


def read(path): return json.loads(path.read_text(encoding='utf-8-sig'))


class ComparisonTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.snapshot=read(BASE/read(BASE/'quick-latest.json')['snapshot'])

    def test_exact_changes_keep_all_libraries_and_runtimes(self):
        current=self.snapshot;previous=copy.deepcopy(current);previous['meta']['run_id']='test-before'
        for row in previous['rows']:
            row['mean']*=2;row['allocated']*=2
        result=compare_runs(current['meta'],current['rows'],previous)
        self.assertTrue(result['comparable']);self.assertEqual(len(result['rows']),36)
        for row in result['rows']:
            self.assertAlmostEqual(row['time_change_percent'],-50)
            self.assertAlmostEqual(row['allocation_change_percent'],-50)
        self.assertEqual({r['runtime'] for r in result['rows']},{'.NET 10','.NET 11'})

    def test_incompatible_inputs_settings_and_hosts_are_not_ranked(self):
        current=self.snapshot
        for field in ('fixtures','configuration','hosts'):
            with self.subTest(field=field):
                previous=copy.deepcopy(current)
                if field=='fixtures': previous['meta'][field][0]['yaml_sha256']='different'
                elif field=='configuration': previous['meta'][field]['tiered_compilation']=True
                else: previous['meta'][field][0]['RuntimeVersion']='different patch'
                result=compare_runs(current['meta'],current['rows'],previous)
                self.assertFalse(result['comparable']);self.assertTrue(result['reasons'])
                self.assertTrue(all(r['time_change_percent'] is None and r['allocation_change_percent'] is None and r['timing_evidence']=='Not comparable' for r in result['rows']))

    def test_no_previous_run_does_not_invent_deltas(self):
        current=self.snapshot;comparison=compare_runs(current['meta'],current['rows'],None)
        self.assertFalse(comparison['comparable']);self.assertEqual(comparison['rows'],[])
        output='\n'.join(tables(current['meta'],current['rows'],comparison,'results.json'))
        self.assertIn('No previous run is available.',output)
        self.assertNotIn('Previous ns/op',output)

    def test_markdown_current_values_match_both_snapshots(self):
        current=self.snapshot;comparison=compare_runs(current['meta'],current['rows'],current)
        output='\n'.join(tables(current['meta'],current['rows'],comparison,'results.json'))
        self.assertIn('run-to-run variation, not a code improvement',output)
        self.assertEqual(output.count('### '),3)
        ix={(r['operation'],r['size'],r['library'],r['runtime']):r for r in current['rows']}
        for operation,following in (('Read','### Actual write values'),('Write','### YamlLib changes between runs')):
            section=output.split('### Actual '+operation.lower()+' values',1)[1].split(following,1)[0]
            rows=[line for line in section.splitlines() if line.startswith('| ')][2:]
            self.assertEqual(len(rows),18)
            for line in rows:
                size,runtime,library,mean,error,allocation=[cell.strip() for cell in line.strip('|').split('|')]
                measured=ix[operation,size,library,runtime]
                self.assertAlmostEqual(float(mean),measured['mean'],delta=.00051)
                self.assertAlmostEqual(float(error),measured['error'],delta=.00051)
                self.assertEqual(int(allocation),measured['allocated'])


class ReportAssetTests(unittest.TestCase):
    def setUp(self):
        self.tmp=tempfile.TemporaryDirectory(prefix='yamllib-report-test-');self.base=Path(self.tmp.name)
        manifest=read(BASE/'report-manifest.json');files={'report-manifest.json','quick-latest.json'}
        for name in ('snapshot','previous_snapshot','chart_values','comparison','markdown'):
            if manifest.get(name):files.add(manifest[name]['path'])
        for metric in ('speed','allocation'):
            for ext in ('png','svg'):
                files.add(manifest['images'][metric][ext]['path']);files.add(f'summary-{metric}.{ext}')
        for name in files:
            target=self.base/name;target.parent.mkdir(parents=True,exist_ok=True);shutil.copyfile(BASE/name,target)
        self.manifest=manifest

    def tearDown(self): self.tmp.cleanup()

    def update_manifest_hash(self,name):
        path=self.base/self.manifest[name]['path'];self.manifest[name]['sha256']=hashlib.sha256(path.read_bytes()).hexdigest()
        (self.base/'report-manifest.json').write_text(json.dumps(self.manifest),encoding='utf-8')

    def test_current_report_uses_exact_selected_images(self):
        self.assertEqual(verify_report(self.base)['run_id'],read(self.base/'quick-latest.json')['snapshot'].split('/')[1])

    def test_changed_image_is_rejected(self):
        path=self.base/self.manifest['images']['speed']['png']['path'];path.write_bytes(path.read_bytes()+b'changed')
        with self.assertRaisesRegex(ValueError,'hash mismatch'): verify_report(self.base)

    def test_stale_markdown_reference_is_rejected_even_with_updated_md_hash(self):
        path=self.base/'latest.md';path.write_text(path.read_text(encoding='utf-8').replace(self.manifest['images']['speed']['png']['path'],self.manifest['images']['allocation']['png']['path']),encoding='utf-8')
        self.update_manifest_hash('markdown')
        with self.assertRaisesRegex(ValueError,'embeds stale'): verify_report(self.base)

    def test_changed_chart_values_are_rejected(self):
        path=self.base/'summary-values.json';values=read(path);values[0]['allocated_bytes']+=1;path.write_text(json.dumps(values),encoding='utf-8')
        self.update_manifest_hash('chart_values')
        with self.assertRaisesRegex(ValueError,'different measurements'): verify_report(self.base)

    def test_changed_comparison_is_rejected(self):
        path=self.base/'run-comparison.json';value=read(path);value['rows'][0]['time_change_percent']=123;path.write_text(json.dumps(value),encoding='utf-8')
        self.update_manifest_hash('comparison')
        with self.assertRaisesRegex(ValueError,'comparison disagrees'): verify_report(self.base)


if __name__=='__main__': unittest.main()
