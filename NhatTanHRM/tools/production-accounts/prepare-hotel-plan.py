"""Build the explicitly requested account plan; no credentials or database writes."""
import csv
import json
from pathlib import Path

repo = Path(__file__).resolve().parents[2]
rows = list(csv.DictReader((Path(__file__).parent / 'accounts-hotels-20261213.csv').open(encoding='utf-8-sig')))
assert len(rows) == 89
assert len({r['Login'].upper() for r in rows}) == 89
assert [r['EmployeeCode'] for r in rows] == [f'NV{i:06d}' for i in range(31, 120)]
assert [(r['Login'], r['Role']) for r in rows if r['Scope'] != 'Self'] == [
    ('ngocttt', 'Trưởng bộ phận'), ('huyenntn', 'Trưởng bộ phận'),
    ('namnn', 'Quản lý cơ sở'), ('hungnm', 'Quản lý cơ sở')]
assert next(r for r in rows if r['Login'] == 'hiepnq')['Role'] == 'Nhân viên'
plan = [dict(EmployeeId=int(r['EmployeeCode'][2:]) + 1018, EmployeeCode=r['EmployeeCode'],
             Name=r['Name'], Login=r['Login'], Role=r['Role'], Scope={'Self':4,'OwnBranch':2}[r['Scope']]) for r in rows]
out = repo / 'artifacts' / 'production-accounts' / 'hotels'
out.mkdir(parents=True, exist_ok=True)
(out / 'plan.json').write_text(json.dumps(plan, ensure_ascii=False, indent=2), encoding='utf-8')
print(f'Prepared {len(plan)} account mappings; no passwords stored.')
