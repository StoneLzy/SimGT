"""Small CC0 reflectance sets for the barriers, runoff, walls and cockpit.
The artist-facing base colour is in sRGB, ARM and normal channels are linear."""
from radiance import acquire,ref,base,out
import json
def capture(key,colour=True):
    file=ref/(key+'.json')
    acquire('https://api.polyhaven.com/files/'+key,file)
    meta=json.loads(file.read_text())
    for kind in (['Diffuse','nor_gl','arm'] if colour else ['nor_gl','arm']):
        item=meta[kind]['1k']['jpg']
        target=base/'Assets/Resources/Surface'/(key+'.jpg') if kind=='Diffuse' else out/(key+'_'+kind+'.jpg')
        acquire(item['url'],target)
        if target.stat().st_size!=item['size']:raise RuntimeError(f'{target.name} truncated')
        print(target.name,flush=True)
if __name__=='__main__':
    for name in ['concrete_wall_004','chipped_concrete','fabric_leather_01']:capture(name)
    for name in ['grass_ground','withered_grass','sandy_gravel']:capture(name,False)
