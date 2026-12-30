"""Build a portable Windows x64 preview from the repository root with .NET SDK 10."""
import hashlib
import json
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory
from zipfile import ZIP_DEFLATED, ZipFile

root = Path(__file__).resolve().parents[1]
output = root / 'artifacts'
output.mkdir(exist_ok=True)
archive = output / 'ExtendScreen-Win11-x64-desktop-preview.zip'
with TemporaryDirectory() as path:
    subprocess.run(['dotnet', 'publish', 'windows', '--configuration', 'Release',
                    '--runtime', 'win-x64', '--self-contained', 'true', '-o', path,
                    '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true',
                    '-p:DebugType=None', '-warnaserror'], cwd=root, check=True)
    assets = json.loads((root/'windows/obj/project.assets.json').read_text(encoding='utf-8-sig'))
    folders = [Path(p) for p in assets['packageFolders']]
    gui = Path(path)/'ui'
    subprocess.run(['dotnet', 'publish', 'desktop', '--configuration', 'Release',
                    '--runtime', 'win-x64', '--self-contained', 'true', '-o', str(gui),
                    '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true',
                    '-p:DebugType=None', '-warnaserror'], cwd=root, check=True)
    with ZipFile(archive, 'w', compression=ZIP_DEFLATED, compresslevel=5) as z:
        exe = Path(path)/'ExtendScreen.Host.exe'
        z.write(exe, exe.name)
        z.write(gui/'ExtendScreen.exe','ExtendScreen.exe')
        desktop_assets = json.loads((root/'desktop/obj/project.assets.json').read_text(encoding='utf-8-sig'))
        framework = next(iter(desktop_assets['project']['frameworks'].values()))
        runtime = next(d for d in framework['downloadDependencies']
                       if d['name'].lower() == 'microsoft.windowsdesktop.app.runtime.win-x64')
        runtime_path = runtime['name'].lower()+'/'+runtime['version'].strip('[]').split(',')[0]
        license_file = next(f/runtime_path/'LICENSE' for f in folders if (f/runtime_path/'LICENSE').exists())
        z.write(license_file, 'notices/'+runtime_path+'/LICENSE')
        for name, scale in [('Diagnostics', 'original'), ('Experiment-FastScale', 'fast')]:
            command = ('@echo off\r\nsetlocal\r\nset "EXTENDSCREEN_STATS=1"\r\n'
                       f'set "EXTENDSCREEN_SCALE={scale}"\r\n'
                       '"%~dp0ExtendScreen.Host.exe"\r\npause\r\n')
            z.writestr(name+'.cmd', command)
        for name in ['scripts/usb.ps1', 'docs/quickstart.md', 'docs/dependencies.md', 'driver/README.md']:
            z.write(root/name, name)
        z.writestr('START-HERE.txt', b'\xef\xbb\xbf' + (root/'docs/quickstart.md').read_bytes())
        package_names = {'microsoft.netcore.app.runtime.win-x64', 'microsoft.aspnetcore.app.runtime.win-x64',
                         'system.drawing.common', 'microsoft.win32.systemevents'}
        packages = [v['path'] for v in assets['libraries'].values() if v.get('type') == 'package']
        for download in assets['project']['frameworks']['net10.0'].get('downloadDependencies', []):
            packages.append(download['name'].lower()+'/'+download['version'].strip('[]').split(',')[0])
        for name in sorted(package_names):
            package = next(p for p in packages if p.split('/')[0].lower() == name)
            location = next(f/package for f in folders if (f/package).is_dir())
            notices = [item for item in location.iterdir()
                       if item.name.lower() in ('license.txt','third-party-notices.txt')]
            if not notices:
                raise FileNotFoundError('Missing license for '+name)
            for item in notices:
                z.write(item, 'notices/'+package+'/'+item.name)
with ZipFile(archive) as z:
    assert z.testzip() is None
    assert z.read('ExtendScreen.exe')[:2] == b'MZ'
    assert z.read('ExtendScreen.Host.exe')[:2] == b'MZ'
print(archive.name, hashlib.sha256(archive.read_bytes()).hexdigest())
