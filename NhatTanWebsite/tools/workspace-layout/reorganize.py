"""One-time, workspace-local layout change requested by the owner. No SQL or Git operations."""
from pathlib import Path
import shutil

ROOT = Path(__file__).resolve().parents[2]
WEB = ROOT / 'src' / 'NhatTanWebsite.Web'


def inside(path):
    resolved = path.resolve()
    if not resolved.is_relative_to(ROOT.resolve()):
        raise RuntimeError(f'Path outside website workspace: {resolved}')
    return resolved


def move(source, target):
    source, target = inside(source), inside(target)
    if not source.exists():
        return
    if target.exists():
        raise RuntimeError(f'Refusing to overwrite {target}')
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.move(str(source), str(target))


WEB.mkdir(parents=True, exist_ok=True)
for name in ['Areas', 'Controllers', 'Data', 'Domain', 'Migrations', 'Models', 'Properties', 'Services', 'Views', 'wwwroot', 'App_Data',
             'Program.cs', 'appsettings.json', 'appsettings.Development.json']:
    move(ROOT / name, WEB / name)
move(ROOT / 'NhatTanWebsite.csproj', WEB / 'NhatTanWebsite.Web.csproj')
for name in ['bin', 'obj']:
    move(ROOT / name, ROOT / 'artifacts' / 'workspace-layout' / ('legacy-root-' + name))

project = WEB / 'NhatTanWebsite.Web.csproj'
text = project.read_text(encoding='utf-8-sig')
text = text.replace('<TargetFramework>net10.0</TargetFramework>', '<TargetFramework>net10.0</TargetFramework>\n    <AssemblyName>NhatTanWebsite</AssemblyName>\n    <RootNamespace>NhatTanWebsite</RootNamespace>')
project.write_text(text, encoding='utf-8')
(ROOT / 'NhatTanWebsite.slnx').write_text('<Solution>\n  <Folder Name="/src/"><Project Path="src/NhatTanWebsite.Web/NhatTanWebsite.Web.csproj" /></Folder>\n  <Folder Name="/tests/"><Project Path="tests/NhatTanWebsite.Tests.csproj" /></Folder>\n</Solution>\n', encoding='utf-8')
tests = ROOT / 'tests/NhatTanWebsite.Tests.csproj'
text = tests.read_text(encoding='utf-8-sig').replace('../NhatTanWebsite.csproj', '../src/NhatTanWebsite.Web/NhatTanWebsite.Web.csproj')
tests.write_text(text, encoding='utf-8')

for relative in ['tests/browser_acceptance.py', 'tests/CmsLocal/browser_acceptance.py']:
    path = ROOT / relative
    text = path.read_text(encoding='utf-8-sig')
    marker = "OUT = ROOT / 'artifacts'"
    position = text.index(marker)
    text = text[:position] + "WEB = ROOT / 'src' / 'NhatTanWebsite.Web'\nASSEMBLY = Path(os.environ.get('WEBSITE_TEST_ASSEMBLY', str(WEB / 'bin' / 'Release' / 'net10.0' / 'NhatTanWebsite.dll')))\n" + text[position:]
    text = text.replace("str(ROOT/'bin'/'Release'/'net10.0'/'NhatTanWebsite.dll')", 'str(ASSEMBLY)')
    text = text.replace("str(ROOT / 'bin' / 'Release' / 'net10.0' / 'NhatTanWebsite.dll')", 'str(ASSEMBLY)')
    text = text.replace('cwd=ROOT', 'cwd=WEB')
    path.write_text(text, encoding='utf-8')

path = ROOT / 'tests/Database/LocalWebsiteDatabase.cs'
text = path.read_text(encoding='utf-8-sig').replace('SetBasePath(Directory.GetCurrentDirectory())', 'SetBasePath(NhatTanWebsite.Tests.TestPaths.WebRoot)')
path.write_text(text, encoding='utf-8')
path = ROOT / 'tests/CmsLocal/CmsLocalTests.cs'
text = path.read_text(encoding='utf-8-sig').replace('var root = Directory.GetCurrentDirectory();', 'var root = NhatTanWebsite.Tests.TestPaths.WorkspaceRoot;')
text = text.replace('Path.Combine(root, "bin", "Release", "net10.0", "NhatTanWebsite.dll")', 'NhatTanWebsite.Tests.TestPaths.WebAssembly')
text = text.replace('start.ArgumentList.Add(script);', 'start.ArgumentList.Add(script);\n        start.Environment["WEBSITE_TEST_ASSEMBLY"] = NhatTanWebsite.Tests.TestPaths.WebAssembly;')
path.write_text(text, encoding='utf-8')

for path in [ROOT / 'README.md', ROOT / 'docs/UBUNTU_DEPLOYMENT.md']:
    text = path.read_text(encoding='utf-8-sig').replace('NhatTanWebsite.csproj', 'src/NhatTanWebsite.Web/NhatTanWebsite.Web.csproj')
    text = text.replace('`wwwroot/images/nhat-tan-logo.png`', '`src/NhatTanWebsite.Web/wwwroot/images/nhat-tan-logo.png`')
    path.write_text(text, encoding='utf-8')

for name in ['scripts', 'logs']:
    (ROOT / name).mkdir(exist_ok=True)
(ROOT / 'logs/.gitkeep').touch()
(ROOT / '.gitattributes').write_text('* text=auto\n*.cs text eol=lf\n*.cshtml text eol=lf\n*.css text eol=lf\n*.js text eol=lf\n*.json text eol=lf\n*.md text eol=lf\n*.py text eol=lf\n*.ps1 text eol=crlf\n*.sh text eol=lf\n*.png binary\n*.webp binary\n*.jpg binary\n', encoding='utf-8')
with (ROOT / '.gitignore').open('a', encoding='utf-8') as out:
    out.write('\n/logs/*\n!/logs/.gitkeep\n')
print('Moved web application and its App_Data into src/NhatTanWebsite.Web; SQL data was not accessed.')
