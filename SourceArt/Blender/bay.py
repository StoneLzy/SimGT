"""Build the original SimGT coastal park and export the menu backplate.
Run with the SourceArt Blender environment, e.g. python bay.py 2048 18 CPU.
A fixed seed keeps tree positions and street furniture aligned in every light.
"""
from baybase import *
import baylight,bayland
import importlib

def run():
    width=int(sys.argv[1]) if len(sys.argv)>1 else 1472
    samples=int(sys.argv[2]) if len(sys.argv)>2 else 6
    device=sys.argv[3] if len(sys.argv)>3 else 'CPU'
    view=sys.argv[4] if len(sys.argv)>4 else 'Harbour'
    publish='--save' in sys.argv
    root=ROOT/'Assets/Resources/Travel' if publish else ROOT/'.work/Bay'
    root.mkdir(exist_ok=True,parents=True)
    reset()
    baylight.setup('--evening' in sys.argv)
    random.seed(1841);bay=Bay()
    bayland.coast(bay)
    if '--level' not in sys.argv:bayland.hills(bay)
    bayland.network(bay)
    for i,group in enumerate(('structures','bridges','town','boats','forest')):
        if not (SOURCE/('bay'+group+'.py')).exists() or '--no-'+group in sys.argv:continue
        stage=importlib.import_module('bay'+group)
        random.seed(1234+i*1627)
        stage.build(bay)
        print(group,len(bpy.context.scene.objects),flush=True)
    # Existing timing tower at the east end of the grandstand and the
    # paired delivery bays on the museum island, in Blender coordinates.
    bay.pin('School',(-474.49,426.72,52.99))
    bay.pin('Salon',(-9.52,13.88,12.75))
    for name,p in bay.pins.items():
        x,y,d=project(p)
        print('%-13s x=%4d y=%4d depth %5.1fm'%(name,x,y,d),flush=True)
    bay.export(root/'Coast.json')
    baylight.render(root/(view+'.png'),width,samples,device,publish)
if __name__=='__main__':run()
