"""Package the existing Linux toolkit for the operator's nhattangroup layout. No private data, SQL, keys or services."""
import json
from pathlib import Path
import re
import shutil
import tarfile

repo=Path(__file__).resolve().parents[2]
source=repo/'deployment/ubuntu';build=repo/'artifacts/linux-production'
stage=repo/'artifacts/vps-deployment/quanlynhansu-linux-x64'
if stage.exists():
    if stage.resolve()!=repo/'artifacts/vps-deployment/quanlynhansu-linux-x64':raise SystemExit('Unexpected stage target.')
    shutil.rmtree(stage)
stage.mkdir(parents=True)
for app in ('web','worker'):
    origin=build/app
    assembly='NhatTanHRM' if app=='web' else 'NhatTanHRM.ISUP.Worker'
    runtime=json.loads((origin/(assembly+'.runtimeconfig.json')).read_text())['runtimeOptions']
    if runtime['tfm']!='net10.0':raise SystemExit('Not net10.0: '+app)
    shutil.copytree(origin,stage/app)
    for forbidden in ('PrivateUploads','App_Data','wwwroot/uploads','appsettings.Production.json','appsettings.Development.json'):
        if (stage/app/forbidden).exists():raise SystemExit('Publish contains private or environment material: '+forbidden)
    # Public default settings only. Runtime credentials are supplied by root-owned env files.
    settings=stage/app/'appsettings.json'
    if settings.exists():
        data=json.loads(settings.read_text(encoding='utf-8-sig'))
        if 'ConnectionStrings' in data:data['ConnectionStrings']['DefaultConnection']=''
        settings.write_text(json.dumps(data,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
sdk=repo/'artifacts/isup-linux-probe/package/runtimes/linux-x64/native'
for lib in sdk.rglob('*.so*'):
    if lib.is_file():
        dest=stage/'native-sdk'/lib.relative_to(sdk);dest.parent.mkdir(parents=True,exist_ok=True);shutil.copyfile(lib,dest)
scripts=stage/'deploy';scripts.mkdir()
def profile(text):
    for old,new in [('/opt/quanlynhansu','/opt/nhattangroup/hrm'),('/var/lib/quanlynhansu','/var/lib/nhattangroup/hrm'),('/etc/quanlynhansu','/etc/nhattangroup/hrm'),('quanlynhansu-','nhattangroup-hrm-')]:text=text.replace(old,new)
    return re.sub(r'\bquanlynhansu\b','hrm',text)
for name in ('publish.sh','common.env.example','web.env.example','worker.env.example','nginx.conf','quanlynhansu-web.service','quanlynhansu-worker.service'):
    content=profile((source/name).read_text(encoding='utf-8-sig'))
    if name=='worker.env.example':content=content.replace('Isup__LinuxProductionEnabled=true','Isup__LinuxProductionEnabled=false').replace('Isup__BiometricsEnabled=true','Isup__BiometricsEnabled=false')
    if name=='web.env.example':content+='\n# Keep all background writers off until explicitly commissioned.\nBackgroundJobs__Enabled=false\n'
    destination=name.replace('quanlynhansu-','nhattangroup-hrm-')
    (scripts/destination).write_text(content,encoding='utf-8',newline='\n')
for name in ('install-prepared-vps.sh','check-native.py','export-shared-data.py','import-shared-data.py','configure-production.py','verify-keyring.sh','nginx-http.conf'):
    shutil.copyfile(source/name,scripts/name)
for platform in ('windows','linux'):
    shutil.copytree(build/('portable-keys-'+platform),stage/'tools/portable-keys'/platform)
shutil.copyfile(repo/'docs/DEPLOY_VPS_NHATTANGROUP.md',stage/'DEPLOY.md')
shutil.copyfile(repo/'docs/BAO_CAO_GOI_VPS_20261213.md',stage/'REPORT.md')
archive=stage.parent/'quanlynhansu-linux-x64.tar.gz'
with tarfile.open(archive,'w:gz',compresslevel=3) as tar:
    def modes(info):
        info.uid=info.gid=0;info.uname=info.gname='root';info.mode=0o755 if info.isdir() or info.name.endswith('.sh') else 0o644
        return info
    tar.add(stage,arcname=stage.name,filter=modes)
print('Deployment bundle:',archive)
print('Bytes:',archive.stat().st_size)
