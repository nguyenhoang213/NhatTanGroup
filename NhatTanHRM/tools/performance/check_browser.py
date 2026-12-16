"""Existing offline browser fixtures; uses the already installed VS Node and Edge. No downloads."""
import os
from pathlib import Path
import runpy
import subprocess
import sys
from contextlib import redirect_stdout, redirect_stderr

root = Path(__file__).resolve().parents[2]
node = Path(os.environ.get("PLAYWRIGHT_NODEJS_PATH", r"C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe"))
if not node.is_file():
    raise RuntimeError("Existing Node runtime not found; do not install tools automatically")
os.environ["PLAYWRIGHT_NODEJS_PATH"] = str(node)
output = root / "artifacts/performance"
output.mkdir(exist_ok=True, parents=True)
for path in sorted((root / "src/NhatTanHRM.Web/wwwroot/js").glob("*.js")):
    subprocess.run([str(node), "--check", str(path)], check=True)
print("PASS syntax checks: all application JS files", flush=True)
failed = []
for name in (sys.argv[1:] or ["task-workflow", "task-editing", "task-create", "customization", "task-metadata", "task-repeating", "collaboration", "performance"]):
    try:
        with (output / ("browser-" + name + ".txt")).open("w", encoding="utf-8") as stream, redirect_stdout(stream), redirect_stderr(stream):
            runpy.run_path(str(root / "tests/NhatTanHRM.Tests/Workspace" / ("browser-" + name + ".py")), run_name="__main__")
        print("PASS browser " + name, flush=True)
    except Exception as error:
        failed.append(name)
        print("FAIL browser " + name + ": " + str(error)[:300], flush=True)
if failed:
    raise RuntimeError("Browser suites failed: " + ", ".join(failed))
