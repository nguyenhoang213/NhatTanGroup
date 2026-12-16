"""Offline, reproducible extraction of public administrative data; never accesses business data.

Inputs: downloaded official workbook and pinned MIT address-kit JSON under artifacts.
No remote code is executed. Updating inputs requires human source review.
"""
import collections
import json
import pathlib
import re
import unicodedata
import xml.etree.ElementTree as ET
import zipfile

ROOT = pathlib.Path(__file__).resolve().parents[2]
SOURCES = ROOT / 'artifacts/administrative-address/sources'
OUTPUT = ROOT / 'src/NhatTanHRM.Web/Data/AdministrativeAddress'
OUTPUT.mkdir(parents=True, exist_ok=True)
NS = {'s': 'http://schemas.openxmlformats.org/spreadsheetml/2006/main'}
with zipfile.ZipFile(SOURCES / 'official-conversion.xlsx') as archive:
    strings = [''.join(x.itertext()) for x in ET.fromstring(archive.read('xl/sharedStrings.xml')).findall('s:si', NS)]
    rows = []
    for row in ET.fromstring(archive.read('xl/worksheets/sheet2.xml')).findall('s:sheetData/s:row', NS)[3:]:
        values = {}
        for cell in row:
            v = cell.find('s:v', NS)
            values[re.sub(r'\d', '', cell.attrib['r'])] = strings[int(v.text)] if cell.attrib.get('t') == 's' else v.text if v is not None else ''
        if re.fullmatch(r'\d{1,5}', values.get('C', '')):
            values['C'] = values['C'].zfill(5)
            values['E'] = values.get('E', '').zfill(5) if values.get('E', '').isdigit() else ''
            rows.append(values)

def clean(text):
    return unicodedata.normalize('NFC', ' '.join(text.split()))

def unit(code, full, **parents):
    full = clean(full)
    kinds = ['Thành phố', 'Thị trấn', 'Thị xã', 'Đặc khu', 'Tỉnh', 'Huyện', 'Quận', 'Phường', 'Xã']
    kind = next((k for k in kinds if full.casefold().startswith(k.casefold() + ' ')), '')
    return dict(code=code, name=full[len(kind):].strip(), fullName=full, administrativeType=kind, **parents)

def named_code(text, width):
    match = re.search(r'\((\d+)\)', text)
    if not match:
        raise ValueError('Missing official code: ' + text)
    return match[1].zfill(width), re.sub(r'\s*\(\d+\).*', '', text).strip()

# Explicitly corroborated code/name pairs. Do not fix the disputed mapping edges by name guessing.
# 00553: https://portal.thongke.gov.vn/khontnn/DanhMucHC.aspx?H=018&T=01
# 01615/02485: official 454/QĐ-BTNMT code list, pages 174/181 (also independent MIT v2.4.1).
canonical_old_names = {'00553': 'Xã Cổ Bi', '01615': 'Xã Hồng Quang', '02485': 'Xã Công Đa'}
name_variants = collections.defaultdict(set)
for row in rows:
    if row['E']:
        name_variants[row['E']].add(clean(row['D']).casefold())
name_conflicts = {code: sorted(names) for code, names in name_variants.items() if len(names) > 1}
assert name_conflicts.keys() == canonical_old_names.keys(), 'Unreviewed legacy code/name conflict'
assert all(clean(name).casefold() in name_variants[code] for code, name in canonical_old_names.items())

old_p, old_d, old_w, base_p, base_w = {}, {}, {}, {}, {}
unmapped_rows = []
edges = []
source_conflicts = []
for index, row in enumerate(rows):
    np, npname = named_code(row['A'], 2)
    op, opname = named_code(row['H'], 2)
    od, odname = named_code(row['G'], 3)
    # Quarantine source defects, not a majority-vote inference. District parents corroborated
    # by the ministry's official code list (454/QĐ-BTNMT, 2023). Affected mappings stay incomplete.
    verified_district_parents = {'794': ('80', 'Tỉnh Long An'), '900': ('91', 'Tỉnh Kiên Giang'), '471': ('45', 'Tỉnh Quảng Trị')}
    conflict = od in verified_district_parents and op != verified_district_parents[od][0]
    if conflict:
        source_conflicts.append(row)
        op, opname = verified_district_parents[od]
    # Official table sometimes omits the type on a repeated province label.
    for target, code, name in [(base_p, np, npname), (old_p, op, opname)]:
        value = unit(code, name)
        if code not in target or len(value['administrativeType']) > len(target[code]['administrativeType']):
            target[code] = value
    district = unit(od, odname, provinceCode=op)
    if od in old_d and old_d[od]['provinceCode'] != op:
        raise ValueError('Conflicting district parent: ' + od)
    old_d[od] = district
    base_w[row['C']] = unit(row['C'], row['B'], provinceCode=np)
    if not row['E']:
        unmapped_rows.append(row)
        continue  # Special islands/areas without a legacy commune code: never invent one.
    ward = unit(row['E'], canonical_old_names.get(row['E'], row['D']), provinceCode=op, districtCode=od)
    if row['E'] in old_w and (old_w[row['E']]['districtCode'], old_w[row['E']]['provinceCode']) != (od, op):
        raise ValueError('Conflicting ward parent: ' + row['E'])
    old_w[row['E']] = ward
    edges.append(dict(oldProvinceCode=op, oldDistrictCode=od, oldWardCode=row['E'], newProvinceCode=np,
                      newWardCode=row['C'], note=clean(row.get('F', '')),
                      legalReference='19/2025/QĐ-TTg; bảng chuyển đổi ĐVHC Cục Thống kê, sheet Tổng hợp_không merge',
                      effectiveDate='2025-07-01', sourceConflict=conflict, sourceNameConflict=row['E'] in name_conflicts))

assert (len(base_p), len(base_w), len(old_p), len(old_d), len(old_w), len(rows)) == (34, 3321, 63, 696, 10033, 10571)
# The two distinct units are absent as codes from the conversion workbook because their names
# were attached to other codes. Official 454/QĐ-BTNMT pp.175/181 and independent MIT v2.4.1
# corroborate these catalogue entries, but do NOT justify manufacturing mapping edges.
supplemental_old_wards = [
    unit('01651', 'Xã Mỹ Hưng', provinceCode='04', districtCode='049'),
    unit('02482', 'Xã Phú Thịnh', provinceCode='08', districtCode='075')]
for ward in supplemental_old_wards:
    assert ward['code'] not in old_w
    old_w[ward['code']] = ward
degree = collections.defaultdict(set)
for edge in edges:
    degree[edge['oldWardCode']].add(edge['newWardCode'])
for edge in edges:
    note = edge['note'].lower()
    parent_conflict = edge.pop('sourceConflict')
    name_conflict = edge.pop('sourceNameConflict')
    if parent_conflict:
        kind = 'Incomplete'
        edge['note'] += '; Nguồn có tỉnh cũ không khớp huyện. Phải xác minh; không tự chuyển đổi.'
    elif name_conflict:
        kind = 'Incomplete'
        edge['note'] += '; Mã xã cũ mang nhiều tên trong bảng nguồn. Các đích cần xác minh, không tự sửa mã theo tên.'
    elif len(degree[edge['oldWardCode']]) > 1:
        kind = 'Split'
    elif 'một' in note or 'còn lại' in note or 'nhâp' in note:
        kind = 'PartialMerger'
    elif note == 'giữ nguyên':
        kind = 'Unchanged'
    elif note.startswith('đổi tên') or note == 'đổi loại hình':
        kind = 'Renamed'
    elif note.startswith('nhập toàn bộ') or note.startswith('sắp xếp toàn bộ'):
        kind = 'FullMerger'
    else:
        kind = 'Incomplete'
    edge['mappingType'] = kind
assert len({(x['oldWardCode'], x['newWardCode']) for x in edges}) == len(edges)

# Current names/types: pinned MIT transcription, checked against official baseline codes/parents.
kit = SOURCES / 'address-kit'
current_p = {x['code']: unit(x['code'], x['nameWithType']) for x in json.loads((kit / 'current-provinces.json').read_text(encoding='utf8'))}
current_w = {x['code']: unit(x['code'], x['nameWithType'], provinceCode=x['provinceCode']) for x in json.loads((kit / 'current-wards.json').read_text(encoding='utf8'))}
assert current_p.keys() == base_p.keys() and current_w.keys() == base_w.keys()
assert all(x['provinceCode'] == base_w[code]['provinceCode'] for code, x in current_w.items())
amendments = json.loads((kit / 'current-amendments-2026.json').read_text(encoding='utf8'))
allowed_types = {x['code'] for x in amendments['wardAmendments']}
assert all(current_w[c]['administrativeType'] == base_w[c]['administrativeType'] or c in allowed_types for c in current_w)

data = {'old-provinces': old_p, 'old-districts': old_d, 'old-wards': old_w, 'new-provinces': current_p, 'new-wards': current_w}
reference = json.loads((SOURCES / 'thang-legacy.json').read_text(encoding='utf8'))
reference_d = {d['Code']:p['Code'] for p in reference for d in (p.get('District') or [])}
reference_w = {w['Code']:(p['Code'],d['Code']) for p in reference for d in (p.get('District') or []) for w in (d.get('Ward') or [])}
assert set(old_p) == {p['Code'] for p in reference} and set(old_d) == set(reference_d) and set(old_w) == set(reference_w)
assert all(d['provinceCode'] == reference_d[c] for c,d in old_d.items())
assert all((w['provinceCode'],w['districtCode']) == reference_w[c] for c,w in old_w.items())
for name, values in data.items():
    (OUTPUT / (name + '.json')).write_text(json.dumps(sorted(values.values(), key=lambda x: x['code']), ensure_ascii=False, indent=2) + '\n', encoding='utf8')
(OUTPUT / 'address-mapping.json').write_text(json.dumps(edges, ensure_ascii=False, indent=2) + '\n', encoding='utf8')
(OUTPUT / 'LICENSE-address-kit.txt').write_text((kit / 'LICENSE').read_text(encoding='utf8'), encoding='utf8')
(OUTPUT / 'LICENSE-thang-legacy.txt').write_text((SOURCES / 'LICENSE-thang-legacy.txt').read_text(encoding='utf8'), encoding='utf8')
metadata = dict(version='vn-2025-conversion-current-2026-09-25.2', updatedAt='2026-12-06', effectiveDate='2025-07-01',
                currentAsOf='2026-09-25', baselineEffectiveDate='2025-07-01',
                sources=[dict(name='Cục Thống kê: bảng chuyển đổi 2025', url='https://danhmuchanhchinh.nso.gov.vn/TAPTIN/BangChuyendoi%C4%90VHCmoi_cu_final.xlsx', license='Nguồn hành chính công bố công khai; trang nguồn không cung cấp tệp giấy phép phần mềm riêng; giữ nguyên ghi nguồn'),
                         dict(name='vietnam-address-kit, commit f584592cbd8233647affad82e005caece4f6d485', url='https://github.com/zindont/vietnam-address-kit', license='MIT; LICENSE-address-kit.txt'),
                         dict(name='ThangLeQuoc v2.4.1, fc33b7411ec4e3697817fab8118718a8d39ef090; đối chiếu toàn bộ mã/quan hệ cũ', url='https://github.com/ThangLeQuoc/vietnamese-provinces-database/tree/v2.4.1', license='MIT; LICENSE-thang-legacy.txt'),
                         dict(name='Cục Thống kê đối chiếu loại hình hiện tại', url='https://danhmuchanhchinh.nso.gov.vn/Doi_Chieu_Moi.aspx', license='Dữ liệu công khai'),
                         dict(name='Bộ TN&MT: 454/QĐ-BTNMT; huyện 794/900 và xã 01615/01651/02482/02485', url='https://ceid.gov.vn/wp-content/uploads/2023/05/454-qd-btnmt_Signed.pdf', license='Văn bản công bố công khai'),
                         dict(name='Cục Thống kê: mã 00553 Xã Cổ Bi, huyện 018, tỉnh 01', url='https://portal.thongke.gov.vn/khontnn/DanhMucHC.aspx?H=018&T=01', license='Dữ liệu công bố công khai'),
                         dict(name='Cục Thống kê: huyện Cồn Cỏ 471 thuộc tỉnh cũ Quảng Trị 45', url='https://portal.thongke.gov.vn/khontnn/DanhMucHC.aspx?H=471&T=45', license='Dữ liệu công bố công khai')],
                counts={**{name:len(v) for name,v in data.items()}, 'address-mapping':len(edges)},
                completenessNote=f'Danh mục {len(old_w)} xã cũ; 10033 mã có cạnh từ bảng chuyển đổi 2025. Hai mã 01651 Mỹ Hưng và 02482 Phú Thịnh bổ sung theo danh mục chính thức, chưa có cạnh an toàn nên chọn đích mới thủ công. {len(unmapped_rows)} dòng không mã xã cũ không dựng mã giả. Hai dòng 27691/30781 sai tỉnh và 8 cạnh 00553/01615/02485 có tên mâu thuẫn đều Incomplete. Không chữa mã ánh xạ theo suy đoán. Ngoài mốc cũ và mọi chia tách/một phần phải xác minh.',
                mappingTypes=dict(collections.Counter(e['mappingType'] for e in edges)))
(OUTPUT / 'metadata.json').write_text(json.dumps(metadata, ensure_ascii=False, indent=2) + '\n', encoding='utf8')
report = dict(counts=metadata['counts'], mappingTypes=metadata['mappingTypes'], missingOldWardCodeRows=unmapped_rows, sourceConflicts=source_conflicts, oldNameConflicts=name_conflicts, supplementalOldWardsWithoutMapping=supplemental_old_wards,
              multipleSuccessorOldWards=sum(len(v)>1 for v in degree.values()), independentLegacyCodesAndParentsMatch=True)
for name, catalog, code_key, name_key in [('sql-provinces',current_p,'provinceCode','provinceName'),('sql-wards',current_w,'wardCode','wardName')]:
    exported = ROOT / 'artifacts/administrative-address' / (name+'.json')
    if not exported.exists():
        report[name] = dict(status='No prior public SQL export provided; SQL comparison not performed. Runtime catalog remains JSON only.')
        continue
    original=json.loads(exported.read_text(encoding='utf8'))
    report[name] = dict(missingCodes=[x[code_key] for x in original if x[code_key] not in catalog],
                       nameDifferences=[dict(code=x[code_key], sqlName=x[name_key], jsonName=catalog[x[code_key]]['fullName']) for x in original if clean(x[name_key]) != catalog[x[code_key]]['fullName']],
                       parentDifferences=[x[code_key] for x in original if 'provinceCode' in catalog[x[code_key]] and x['provinceCode'] != catalog[x[code_key]]['provinceCode']])
(ROOT / 'artifacts/administrative-address/data-comparison.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf8')
print(json.dumps(dict(counts=metadata['counts'],mappingTypes=metadata['mappingTypes'],multipleSuccessorOldWards=report['multipleSuccessorOldWards']),ensure_ascii=False))
