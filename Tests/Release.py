"""Check the actual macOS player, its build log and the selected player runs.

    python3 Tests/Release.py Builds/SimGT.app --log .work/logs/b325.log \
        --qa .work/QA325 --out Docs/Tests/Release.csv --require-core \
        --manifest Docs/Tests/Package.json

Read-only. A local ad-hoc signature check is not a notarization test.
"""
from pathlib import Path
import argparse
import csv
import hashlib
import json
import plistlib
import re
import subprocess


def run(*cmd):
    return subprocess.check_output(cmd,text=True).strip()


def fingerprint(file):
    h=hashlib.sha256()
    with file.open('rb') as f:
        for block in iter(lambda:f.read(2**20),b''):
            h.update(block)
    return {'bytes':file.stat().st_size, 'sha256':h.hexdigest()}


def check_app(app):
    info=plistlib.loads((app/'Contents/Info.plist').read_bytes())
    version=re.search(r'const string Version="([^"]+)"',Path('Assets/Scripts/Game/ClubGame.cs').read_text())[1]
    settings=Path('ProjectSettings/ProjectSettings.asset').read_text()
    build=re.search(r'buildNumber:\s*Standalone:\s*(\d+)',settings)[1]
    assert f'bundleVersion: {version}' in settings
    assert info['CFBundleShortVersionString']==version
    assert info['CFBundleVersion']==build and int(build)>0
    assert info['CFBundleIdentifier']=='com.meridianworks.simgt'
    assert 'Apple Music' in info['NSAppleEventsUsageDescription']
    resources=app/'Contents/Resources'
    data=resources/'Data'
    assert (resources/info['CFBundleIconFile']).is_file()
    assert (data/'Managed/Assembly-CSharp.dll').stat().st_size>100000
    boot=(data/'boot.config').read_text()
    assert 'allowHDRDisplaySupport: 1' in settings and 'useHDRDisplay: 1' in settings
    # Metal needs the runtime API enabled even when the selected output is SDR.
    assert 'hdr-display-enabled=1' in boot and 'wait-for-native-debugger=0' in boot
    assert 'development=1' not in boot
    run('codesign','--verify','--deep','--strict',app)
    native=('MacOS/SimGT','PlugIns/libSimOptics.dylib','Frameworks/UnityPlayer.dylib')
    architecture={s:run('lipo','-archs',app/'Contents'/s).split() for s in native}
    assert all('arm64' in arch for arch in architecture.values())
    source=Path('Assets/StreamingAssets/Notices')
    dest=data/'StreamingAssets/Notices'
    def names(folder):
        return {p.relative_to(folder) for p in folder.rglob('*')
                if p.is_file() and not p.name.startswith('.') and p.suffix!='.meta'}
    assert names(source)==names(dest),names(source)^names(dest)
    for name in names(source):
        assert (dest/name).read_bytes()==(source/name).read_bytes(),name
    assert (dest/'CourseData/Azabu.json').read_bytes()==Path('SourceArt/Survey/Azabu.json').read_bytes()
    assert (dest/'CourseData/azabu_data.py.txt').read_bytes()==Path('SourceArt/azabu_data.py').read_bytes()
    assert 'CourseData/Azabu.json' in (dest/'Sources.txt').read_text()
    assert not any(p.name in {'Driver.json','Player.log','cuts.txt'} or p.suffix in {'.pending','.lap','.pdb'}
                   for p in app.rglob('*'))
    payload=data/'data.unity3d'
    assert payload.stat().st_size>100000000
    partlist=(*native,'Info.plist','Resources/Data/boot.config',
              'Resources/Data/Managed/Assembly-CSharp.dll','Resources/Data/data.unity3d')
    files={s:fingerprint(app/'Contents'/s) for s in partlist}
    print('SimGT',version,'build',build,'minimum macOS',info['LSMinimumSystemVersion'])
    print(len(names(dest)),'notices and data files validated, local signature valid')
    print('data.unity3d',payload.stat().st_size,files['Resources/Data/data.unity3d']['sha256'])
    return dict(product=info['CFBundleName'],version=version,build=int(build),
                identifier=info['CFBundleIdentifier'],minimumMacOS=info['LSMinimumSystemVersion'],
                architecture=architecture,notices=len(names(dest)),contents=files)


def check_build(path):
    text=path.read_text(errors='replace')
    assert 'PLAYER Succeeded' in text and 'Exiting batchmode successfully' in text
    issues=re.findall(r'^.*(?:^\[Error\]|Shader (?:error|warning)|(?:error|warning) CS\d+|Unhandled Exception).*$',
                      text,re.M|re.I)
    assert not issues,issues[:5]
    print('Build',path,'passed')


def check_qa(root,require_core=False):
    rows=[]
    for directory in sorted(root.iterdir()):
        if not directory.is_dir():continue
        log=directory/'player.log'
        text=log.read_text(errors='replace')
        title=re.search(r'^CHECK (\S+) (\d+x\d+) (.+)$',text,re.M)
        complete=re.findall(r'^CHECK COMPLETE (\S+) ([\d.]+) seconds +errors=0',text,re.M)
        assert title and len(complete)==1 and complete[0][0]==title[1],log
        assert re.findall(r'^CHECK DRAINED (\d+)',text,re.M)==['0'],log
        assert text.index('CHECK DRAINED')>text.index('CHECK COMPLETE'),log
        assert not re.search(r'^.*(?:CHECK FAIL|Exception:|Shader error|ERROR: Shader|program_source:.*error|'
                             r'error.*compute shader|MTLLibrary.*error|Invalid pass|missing script|'
                             r'CrashReporter|fatal error|Leak Detected|Metal API Validation Error).*$',
                             text,re.M|re.I),log
        if directory.name.startswith('hdr-'):
            assert re.search(r'^SG PANEL .*HDR10 .*target=display',text,re.M),log
        if title[1]=='panel':
            if directory.name.startswith('hdr-'):
                assert re.search(r'^PANEL CHECK True .* HDR10 ',text,re.M),log
            else:
                assert re.search(r'^PANEL CHECK False ',text,re.M),log
        if require_core:
            expected=directory.name.removeprefix('hdr-')
            assert title[1]+title[2].split('x')[0]==expected,(log,title[0])
            assert 'CHECK PASS ' in text or 'SCREEN ' in text,('empty inspection',log)
        rows.append(dict(suite=directory.name,mode=title[1],resolution=title[2],
                         checks=len(re.findall('^CHECK PASS ',text,re.M)),seconds=complete[0][1],
                         errors=0,drained=1))
    assert rows
    if require_core:
        required=set('''profileio1280 pad1600 panel1920 hdr-panel1920 hdr-adjustable1920
            hdr-dash1920 hdr-menus1920 startlens1600 gridpedal1600 gridlights1600
            dash1920 finish1600 team1600 pitaccess1600 dialogs1600 retail1600 atlas1600
            workshop1600 driver1600 cupclub1600 coachmesh1920 coachflow1920 mirrordepth1920
            nightseek1920 footprint1600 bankshade1920 turfseam1600 wheelgrid1280
            aperture1440 sunpath1440 skyhours1440 transport1600 grandlight1600
            nightfall1600 rainlight1600 raintrace1920 lightparts1920 fujiroad1600
            passing1280 eyes1280'''.split())
        missing=required-{r['suite'] for r in rows}
        assert not missing,sorted(missing)
    print(len(rows),'player runs,',sum(r['checks'] for r in rows),'assertions')
    return rows


if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('app',type=Path)
    p.add_argument('--log',type=Path)
    p.add_argument('--qa',type=Path)
    p.add_argument('--out',type=Path)
    p.add_argument('--manifest',type=Path)
    p.add_argument('--require-core',action='store_true')
    args=p.parse_args()
    if not __debug__:p.error('Run without -O to enable checks.')
    if (args.out or args.require_core) and not args.qa:p.error('Missing --qa directory.')
    package=check_app(args.app)
    if args.log:check_build(args.log)
    if args.qa:
        results=check_qa(args.qa,args.require_core)
        if args.out:
            with args.out.open('w',newline='') as f:
                w=csv.DictWriter(f,fieldnames=results[0].keys())
                w.writeheader()
                w.writerows(results)
    if args.manifest:
        args.manifest.write_text(json.dumps(package,indent=2)+'\n')
