using System;
using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // Oriented boxes supply the separating axes. The contact uses the centre
    // of the overlapping interval on the face, avoiding a spurious yaw kick
    // when two full-width bumpers meet head on.
    public static class Contacts
    {
        static float Span(Vehicle v,V2 axis,V2 heading)
        {
            var m=v.spec.model;
            return Abs(axis.Dot(heading))*(m.length*.482f)+Abs(axis.Dot(heading.Right))*(v.spec.fit.width*.488f);
        }
        public static float Overlap(Vehicle a,Vehicle b) => Intersection(a,b,out _,out _,out _,out _,out _,out _);
        static float Intersection(Vehicle a,Vehicle b,out V2 centerA,out V2 centerB,out V2 ab,out V2 af,out V2 bf,out V2 n)
        {
            centerA=a.Mid+a.Forward*a.spec.model.BumperBias;
            centerB=b.Mid+b.Forward*b.spec.model.BumperBias;
            ab=centerB-centerA;af=bf=n=default;
            if(ab.Sq>26||Abs(a.height-b.height)>1.4f)return 0;
            af=a.Forward;bf=b.Forward;
            float depth=100;
            for(int i=0;i<4;i++){
                V2 ax=i==0?af:i==1?af.Right:i==2?bf:bf.Right;
                float c=ab.Dot(ax);
                float penetration=Span(a,ax,af)+Span(b,ax,bf)-Abs(c);
                if(penetration<=0)return 0;
                if(penetration<depth){depth=penetration;n=c<0?-ax:ax;}
            }
            return depth;
        }
#if SIMGT_ONLINE
        // Test the guest's visible body rather than its simulated centre.
        // Return a visual offset only, never a physics impulse or a penalty.
        internal static V2 DisplaySeparation(Vehicle local,V2 localMid,float heading,Vehicle other){
            if(Abs(local.height-other.height)>1.4f)return default;
            var af=V2.Heading(local.yaw+heading);var bf=other.Forward;
            var ab=other.Mid+bf*other.spec.model.BumperBias-(localMid+af*local.spec.model.BumperBias);
            if(ab.Sq>49)return default;
            float depth=100;
            V2 n=default;
            for(int i=0;i<4;i++){
                var axis=i==0?af:i==1?af.Right:i==2?bf:bf.Right;
                float d=ab.Dot(axis);
                float overlap=Span(local,axis,af)+Span(other,axis,bf)-Abs(d);
                if(overlap<=0)return default;
                if(overlap<depth){depth=overlap;n=d<0?-axis:axis;}
            }
            return n*(depth+.002f);
        }
#endif
        public static float Resolve(Vehicle a,Vehicle b)
        {
            float depth=Intersection(a,b,out var centerA,out _,out var ab,out var af,out var bf,out var n);
            if(depth<=0)return 0;
#if SIMGT_ONLINE
            // A server rollback may never remove a committed interaction.
            a.contactSerial++;b.contactSerial++;
#endif
            V2 tangent=n.Right;
            float aw=Span(a,tangent,af),bw=Span(b,tangent,bf),mid=ab.Dot(tangent);
            float along=.5f*(Max(-aw,mid-bw)+Min(aw,mid+bw));
            V2 p=centerA+tangent*along+n*(Span(a,n,af)-depth*.5f);
            V2 ra=p-a.position,rb=p-b.position;
            float ai=1/a.Mass,bi=1/b.Mass;
            V2 correction=n*(Min(.36f,Max(0,depth-.002f))*.83f/(ai+bi));
            a.position-=correction*ai;b.position+=correction*bi;
            V2 vel=(b.velocity+rb.Right*b.yawRate)-(a.velocity+ra.Right*a.yawRate);
            float vn=vel.Dot(n);
            if(vn>=0)return 0;
            float j=-1.165f*vn/(ai+bi+Sq(ra.Cross(n))/a.spec.iz+Sq(rb.Cross(n))/b.spec.iz);
            float jt=-vel.Dot(tangent)/(ai+bi+Sq(ra.Cross(tangent))/a.spec.iz+Sq(rb.Cross(tangent))/b.spec.iz);
            V2 impulse=n*j+tangent*Clamp(jt,-.36f*j,.36f*j);
            a.velocity-=impulse*ai;b.velocity+=impulse*bi;
            a.yawRate=Clamp(a.yawRate-ra.Cross(impulse)/a.spec.iz,-3.75f,3.75f);
            b.yawRate=Clamp(b.yawRate+rb.Cross(impulse)/b.spec.iz,-3.75f,3.75f);
            a.impact=Max(a.impact,-vn);b.impact=Max(b.impact,-vn);
            return -vn;
        }
    }
}
