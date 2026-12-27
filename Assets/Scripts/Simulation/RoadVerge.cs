using static System.MathF;

namespace SimGT
{
    public sealed partial class Road
    {
        // x/y are distances measured out from the asphalt. A single
        // metre of track may contain both turf and a gravel trap behind
        // it, or a paved escape before either. Read the tyre's actual
        // section, including the long lower apron on the superspeedway.
        internal readonly struct VergeBand
        {
            internal readonly float start,end,rockFrom,rockTo;
            internal VergeBand(float start,float end,float rockFrom,float rockTo){
                this.start=start;this.end=end;this.rockFrom=rockFrom;this.rockTo=rockTo;
            }
            internal bool Active=>end>start;
            internal bool Stone(float x)=>x>=rockFrom&&x<rockTo;
        }
        static bool Stones(Surface s)=>s==Surface.Sand||s==Surface.Gravel;
        static bool LooseSurface(Surface s)=>s==Surface.Grass||Stones(s);

        internal VergeBand Verge(int i,int dir){
            ref readonly var row=ref strips[Key(i,dir)];
            bool a=LooseSurface(row.first),b=LooseSurface(row.last);
            if(!a&&!b)return default;
            ref readonly var p=ref nodes[Index(i)];
            ref readonly var q=ref nodes[Index(i+1)];
            float space=Min((dir<0?p.left:p.right)-p.width,(dir<0?q.left:q.right)-q.width);
            // Leave room for the tip of a bent blade, even at maximum
            // spread. Only the first few metres of loose ground require
            // geometry; the material continues to the barrier.
            float start=(a?row.start:row.end)+.168f;
            float end=Min(start+6.3f,Min(space,b?space:row.end)-.168f);
            if(end<=start+.083f)return default;
            float from=Stones(row.first)?row.start:row.end;
            float to=Stones(row.last)?end+.01f:row.end;
            return new VergeBand(start,end,from,to);
        }
    }
}
