"""Build one deployment archive from the explicit tool publish; never include configuration or business files."""
import json
from pathlib import Path
import subprocess
import tarfile

repo = Path(__file__).resolve().parents[2]
publish = repo / 'artifacts/production-roles-publish'
output = repo / 'artifacts/production-roles'
output.mkdir(parents=True, exist_ok=True)
plan = subprocess.run(['dotnet', str(publish / 'ProductionRoles.dll'), '--plan'], check=True, capture_output=True, text=True, encoding='utf-8')
json.loads(plan.stdout)
(output / 'role-plan.json').write_text(plan.stdout, encoding='utf-8')
archive_path = output / 'nhattangroup-business-roles.tar.gz'
with tarfile.open(archive_path, 'w:gz') as archive:
    for path in sorted(publish.rglob('*')):
        if not path.is_file():
            continue
        # Include only executable dependencies, never appsettings, uploads, sources, PDB or other content.
        if path.suffix.lower() not in ('.dll', '.so') and path.name not in ('ProductionRoles.deps.json', 'ProductionRoles.runtimeconfig.json'):
            continue
        assert not path.is_symlink() and not path.is_junction()
        archive.add(path, arcname='production-roles/' + path.relative_to(publish).as_posix())
    for path in [repo / 'tools/production-roles/run-on-vps.sh', repo / 'tools/production-roles/README.md', output / 'role-plan.json']:
        archive.add(path, arcname='production-roles/' + path.name)
with tarfile.open(archive_path) as archive:
    files = [member.name for member in archive.getmembers()]
    assert not any('appsettings' in name.lower() or '/privateuploads/' in name.lower() or '/uploads/' in name.lower() for name in files)
    for required in ['ProductionRoles.dll', 'ProductionRoles.deps.json', 'ProductionRoles.runtimeconfig.json', 'NhatTanHRM.dll', 'run-on-vps.sh', 'README.md', 'role-plan.json']:
        assert 'production-roles/' + required in files
print(f'{archive_path}: {archive_path.stat().st_size} bytes; {len(files)} tool files; no configuration or business data.')
