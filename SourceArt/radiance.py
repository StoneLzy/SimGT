"""Fetch the CC0 HDR and surface properties listed in Docs/Sources.md."""
import json,pathlib,concurrent.futures,subprocess
base=pathlib.Path(__file__).resolve().parents[1]
ref=base/'.work/ref'
out=base/'Assets/Resources/Radiance'
def acquire(url,dest):
    if dest.exists() and dest.stat().st_size>256:return
    dest.parent.mkdir(parents=True,exist_ok=True)
    subprocess.run(['curl','-fsSL','--retry','3','--max-time','110','-A','MeridianWorks/1.0 (SimGT personal project)',url,'-o',str(dest)],check=True)
def capture(key):
    fn=ref/(key+'.json')
    acquire('https://api.polyhaven.com/files/'+key,fn)
    data=json.loads(fn.read_text())
    if 'hdri' in data:
        files=[(key+'.hdr',data['hdri']['4k']['hdr'])]
    else:
        n='2k' if key=='asphalt_track' else '1k'
        files=[(key+'_'+kind+'.jpg',data[kind][n]['jpg']) for kind in ['nor_gl','arm']]
    for name,src in files:
        path=out/name
        acquire(src['url'],path)
        if src['size']!=path.stat().st_size:raise RuntimeError(name+' incomplete')
        print(name,src['size'],flush=True)
if __name__=='__main__':
    with concurrent.futures.ThreadPoolExecutor(max_workers=4) as pool:
        list(pool.map(capture,['kloofendal_48d_partly_cloudy_puresky','kloofendal_overcast_puresky','syferfontein_6d_clear_puresky','asphalt_track','concrete_floor_02','asphalt_pit_lane']))
