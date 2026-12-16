"""Receive the approved SQL trial connection over stdin, never a command argument."""
import os
from pathlib import Path
import sys

if sys.platform != 'linux':
    sys.exit('Requires Linux.')
directory = Path('/opt/quanlynhansu-test/system')
if not directory.is_dir() or directory.is_symlink():
    sys.exit('Private trial directory is unavailable.')
directory.chmod(0o700)
secret = sys.stdin.read().strip()
if not secret or len(secret) > 8192 or '\n' in secret or '\r' in secret:
    sys.exit('Invalid connection configuration input.')
path = directory / 'connection-string'
with os.fdopen(os.open(path, os.O_WRONLY | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW, 0o600), 'w') as stream:
    stream.write(secret)
print('Private SQL configuration stored with mode 0600.')
