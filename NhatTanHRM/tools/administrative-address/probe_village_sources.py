"""Bounded public API evaluation. No employee data, credentials, bulk crawl, or runtime import.

Run explicitly during maintenance. Raw samples stay under artifacts, never the published catalog.
An accessible API or robots Allow is not treated as a license for copying the dataset.
"""
import collections
import datetime
import json
import pathlib
import time
import urllib.error
import urllib.request

ROOT = pathlib.Path(__file__).resolve().parents[2]
OUT = ROOT / 'artifacts/administrative-address/village-research'
OUT.mkdir(parents=True, exist_ok=True)


def probe(name, url):
    record = dict(url=url, checkedAt=datetime.datetime.now(datetime.timezone.utc).isoformat())
    try:
        request = urllib.request.Request(url, headers={'User-Agent': 'HN-Nhat-Tan-public-address-data-review'})
        try:
            response = urllib.request.urlopen(request, timeout=20)
        except urllib.error.HTTPError as error:
            response = error
        with response:
            data = response.read()
            record.update(status=response.code, contentType=response.headers.get('Content-Type'), bytes=len(data))
        (OUT / (name + '.txt')).write_bytes(data)
        try:
            record['response'] = json.loads(data)
        except (ValueError, UnicodeDecodeError):
            pass
    except Exception as error:
        record['error'] = str(error)
    time.sleep(.7)  # Sequential limited evaluation; do not turn this into a nationwide crawler.
    return record


results = [probe(name, url) for name, url in [
    ('vuiz-docs', 'https://diachi.vuiz.net/api/docs'),
    ('vuiz-stats', 'https://diachi.vuiz.net/api/stats'),
    ('vuiz-robots', 'https://diachi.vuiz.net/robots.txt'),
    ('tuoitreit-home', 'https://diachi.tuoitreit.vn/'),
    ('tuoitreit-info', 'https://diachi.tuoitreit.vn/api.php'),
    # Public place identifiers only, not a private person's address. No unauthorized API key guessing.
    ('tuoitreit-convert', 'https://diachi.tuoitreit.vn/api.php?action=convert&province_id=01&district_id=007&ward_id=00247&subward=To%201'),
    ('tuoitreit-robots', 'https://diachi.tuoitreit.vn/robots.txt'),
]]
source = ROOT / 'src/NhatTanHRM.Web/Data/AdministrativeAddress'
wards = json.loads((source / 'old-wards.json').read_text(encoding='utf8'))
mapping = collections.defaultdict(list)
for edge in json.loads((source / 'address-mapping.json').read_text(encoding='utf8')):
    mapping[edge['oldWardCode']].append(edge)
samples = []
for province in ['01', '02', '40', '46', '52', '66', '79', '92']:
    candidates = [w for w in wards if w['provinceCode'] == province and any(e['mappingType'] == 'Split' for e in mapping[w['code']])]
    ward = (candidates or [w for w in wards if w['provinceCode'] == province])[0]
    for old, code in [(True, ward['code']), (False, mapping[ward['code']][0]['newWardCode'])]:
        endpoint = 'old-villages' if old else 'villages'
        response = probe(f'sample-{endpoint}-{code}', f'https://diachi.vuiz.net/api/{endpoint}?ward_code={code}')
        rows = response.pop('response', None)
        response.update(old=old, ward=code, oldProvince=province)
        if isinstance(rows, list):
            response.update(count=len(rows), verified=sum(x.get('verified') is True for x in rows),
                            explicitUnverified=sum(x.get('verified') is False for x in rows),
                            duplicateCodes=len(rows)-len({x.get('code') for x in rows}),
                            emptyNames=sum(not x.get('name', '').strip() for x in rows))
        samples.append(response)
conversion_probes = []
first_sample = OUT / 'sample-old-villages-00007.txt'
if first_sample.exists():
    village_rows = json.loads(first_sample.read_text(encoding='utf8'))
    base = 'https://diachi.vuiz.net/api/convert/old-to-new?old_province_code=01&old_district_code=001&old_ward_code=00007'
    # An undocumented parameter experiment, not evidence of a supported contract or trusted mapping.
    for index, suffix in enumerate(['', '&old_village_code=' + village_rows[0]['code'], '&old_village_code=' + village_rows[-1]['code']]):
        conversion_probes.append(probe('conversion-sample-' + str(index), base + suffix))
report = dict(probes=results, samples=samples, importedOldVillages=0, importedNewVillages=0, importedMappings=0,
              conversionProbes=conversion_probes,
              nationalVillageCoverage=None, runtimeWardCoveragePercent=0,
              reason='No explicit internal bulk reuse permission or trustworthy village mapping confirmed. Samples are not national completeness evidence.')
(OUT / 'source-review.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf8')
print(json.dumps(dict(samples=len(samples), oldRows=sum(x.get('count', 0) for x in samples if x['old']),
                      newRows=sum(x.get('count', 0) for x in samples if not x['old']), imported=0)))
