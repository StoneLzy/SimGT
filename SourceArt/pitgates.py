"""One set of stations for both authored barrier gaps and driving physics."""
from pathlib import Path
GATES={
    'NN':((-167,-117),(194,251)), 'NG':((-511,-371),(395,521)),
    'NE':((-399,-264),(395,520)),
    'DY':((-498,-300),(301,527)),
    'PI':((-769,-686),(26,164)),
    'TK':((-341,-194),(207,378)),
    'TC':((-350,-272),(113,172)), 'LS':((-482,-354),(554,649)),
    'SZ':((-297,-154),(376,552)), 'FJ':((-608,-194),(458,692)),
    'BH':((-402,-301),(51,173)), 'MN':((-253,-105),(340,500)),
    'SP':((-227,-167),(448,565)), 'RB':((-481,-405),(466,608)),
    'IM':((-541,-376),(229,502)), 'YM':((-279,-128),(710,884)),
}
def export():
    path=Path(__file__).resolve().parents[1]/'Assets/Scripts/Simulation/PitGates.cs'
    rows=''.join('                case "%s":return (%d,%d,%d,%d);\n'%(code,*a,*b)for code,(a,b) in GATES.items())
    path.write_text('''// From SourceArt/pitgates.py. Gaps in the Blender crash barrier, in metres.
namespace SimGT
{
    public sealed partial class Road
    {
        static (int,int,int,int) PitOpenings(string code,int entry,int exit){
            switch(code){
'''+rows+'''                default:return (entry,entry+60,exit-60,exit);
            }
        }
    }
}
''')
if __name__=='__main__':export()
