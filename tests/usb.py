"""Unix CI only: exercise PowerShell orchestration using fake local executables."""
from pathlib import Path
import os
import tempfile
import subprocess
import shutil

with tempfile.TemporaryDirectory() as staging:
    base = Path(staging)
    (base/'scripts').mkdir()
    script = base/'scripts'/'usb.ps1'
    shutil.copyfile('scripts/usb.ps1', script)
    for name in ('adb','hdc','ExtendScreen.Host.exe'):
        exe = base/name
        exe.write_text('''#!/bin/sh
echo "$(basename "$0") $*" >> "$TRACE"
case "$*" in
  "-d get-serialno") echo serial ;;
  "list targets") echo tablet ;;
  *"fport ls") echo "$EXISTING" ;;
  *"screen "*) exit "${RC:-0}" ;;
esac
''')
        exe.chmod(0o755)
    trace = base/'trace'
    for platform in ('HarmonyOS','Android'):
        for fail in ('0','1'):
            trace.write_text('')
            env = dict(os.environ, TRACE=str(trace), RC=fail, PATH=str(base)+':'+os.environ['PATH'])
            args = ['pwsh','-NoProfile','-File',str(script),'-Platform',platform,'-Display','extend','-Touch']
            result = subprocess.run(args,env=env,capture_output=True,timeout=30)
            lines = trace.read_text().splitlines()
            assert (result.returncode == 0) == (fail == '0'), result.stderr
            assert lines[-2] == 'ExtendScreen.Host.exe screen 127.0.0.1 extend 47832 --touch', lines
            if platform == 'Android':
                assert lines[-3:] == ['adb -s serial reverse --no-rebind tcp:47832 tcp:47832',
                                      lines[-2], 'adb -s serial reverse --remove tcp:47832']
            else:
                assert lines[-3:] == ['hdc -t tablet rport tcp:47832 tcp:47832', lines[-2],
                                      'hdc -t tablet fport rm tcp:47832 tcp:47832']
                trace.write_text('')
                env['EXISTING'] = 'tcp:47832 tcp:47832 [Reverse]'
                assert subprocess.run(args,env=env,capture_output=True,timeout=30).returncode
                assert trace.read_text().splitlines()[-1].endswith('fport ls')
print('USB command, conflict and cleanup tests passed')
