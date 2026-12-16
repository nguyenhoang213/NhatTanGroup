"""Load the prepared document-feature web build into the existing Development WSL web only."""
import json
import os
from pathlib import Path
import subprocess
import sys
import urllib.error
import urllib.request

repo = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(repo / 'tools/linux-system'))
import manage

if sys.platform != 'linux' or os.geteuid() != 0:
    raise SystemExit('Run inside the existing Ubuntu Development WSL session.')
source = (repo / 'artifacts/linux-production/web').resolve(strict=True)
target = (repo / 'artifacts/isup-linux-probe/linux-web').resolve(strict=True)
if source != repo / 'artifacts/linux-production/web' or target != repo / 'artifacts/isup-linux-probe/linux-web':
    raise SystemExit('Unexpected publish directory.')
storage = repo.parents[2] / 'AppData/Local/NhatTanHRM/DevelopmentData/Documents'
if not storage.is_dir():
    raise SystemExit('The sample document store is missing.')
before = manage.status()
if not before['web']['running']:
    raise SystemExit('Inspect the existing Development session before changing it.')
setting = manage.STATE / 'document-storage-path'
setting.write_text(str(storage), encoding='utf-8')
setting.chmod(0o600)
subprocess.run([sys.executable, str(repo / 'tools/linux-system/manage.py'), 'stop', '--app', 'web'], check=True)
subprocess.run(['rsync', '-a', '--delete', '--exclude=/PrivateUploads', '--exclude=/App_Data', '--exclude=/wwwroot/uploads',
                '--exclude=/appsettings.Production.json', str(source) + '/', str(target) + '/'], check=True)
subprocess.run([sys.executable, str(repo / 'tools/linux-system/manage.py'), 'start', '--app', 'web'], check=True)
after = manage.status()
if before['worker'] != after['worker']:
    raise RuntimeError('Development Worker state unexpectedly changed.')
class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args):
        return None
opener = urllib.request.build_opener(NoRedirect)
routes = {}
for path, expected in [('/Account/Login', 200), ('/Documents', 302)]:
    try:
        response = opener.open('http://127.0.0.1:5086' + path, timeout=15)
    except urllib.error.HTTPError as error:
        response = error
    routes[path] = response.status
    if response.status != expected:
        raise RuntimeError('Unexpected Development HTTP status: ' + path)
report = {'environment': 'Development', 'web': after['web'], 'workerUnchanged': before['worker'] == after['worker'],
          'routes': routes, 'documentStorage': str(storage)}
(repo / 'artifacts/sample-data/dev-web-refresh.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
print(json.dumps(report, indent=2))
