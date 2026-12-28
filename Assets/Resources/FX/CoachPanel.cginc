#ifndef SIMGT_COACH_PANEL
#define SIMGT_COACH_PANEL
// The object space origin is on the road, halfway between the axles.
// Operate on the original vertices (including the shadow pass) at all
// detail levels. A wheel rotates in hub space, outside this domain.
float4 _Fender; // front/rear extensions, half wheelbase, half body width
float4 _Tub;    // wheel radii, lift at front/rear arch

float2 sgPress(float3 p) {
    bool front=p.z>=0;
    float radius=front?_Tub.x:_Tub.y;
    float dz=(abs(p.z)-_Fender.z)/radius;
    float dy=(p.y-radius)/radius;
    float flank=smoothstep(.56,.945,abs(p.x)/_Fender.w);
    float cut=smoothstep(-.98,-.5,dy)*(1.-smoothstep(1.07,1.96,dy));
    float d=sqrt(dz*dz+max(0.,dy)*max(0.,dy));
    float skirt=smoothstep(-.96,-.51,dy)*(1.-smoothstep(-.41,.09,dy))*
        (1.-smoothstep(1.31,1.82,dz));
    float crown=1.-smoothstep(1.08,1.89,d);
    float shoulder=1.-smoothstep(1.61,2.19,abs(dz));
    float fold=1.-smoothstep(1.075,1.245,d);
    float amount=front?_Fender.x:_Fender.y;
    float body=lerp(.805*crown+.195*shoulder,
        .508*crown+.37*shoulder+.122*fold,saturate(amount*20.));
    float outer=amount*flank*max(cut*body,skirt*.34);
    // Resculpt the upper returns for tucked tyres while preserving the sill,
    // door shut line, windscreen and roof. No wheel or body scale animation.
    float lip=front?_Tub.z:_Tub.w;
    float clearance=lip*flank*max(0.,min(1.,1.5*dy))*(1.-smoothstep(1.09,1.78,d));
    return float2(sign(p.x)*outer,clearance);
}
void sgWings(inout float4 vertex,inout float3 normal){
    UNITY_BRANCH if((_Fender.x+_Tub.z+_Tub.w)>0. && abs(vertex.x)>.55*_Fender.w){
        float3 p=vertex.xyz;
        float2 shift=sgPress(p);
        // Inverse transpose via the cofactor columns of the displacement
        // Jacobian. In particular, don't leave the original highlights
        // floating over a wider fender.
        float2 dx=(sgPress(p+float3(.001,0,0))-shift)*1000.;
        float2 dy=(sgPress(p+float3(0,.001,0))-shift)*1000.;
        float2 dz=(sgPress(p+float3(0,0,.001))-shift)*1000.;
        float3 x=float3(1.+dx.x,dx.y,0);
        float3 y=float3(dy.x,1.+dy.y,0);
        float3 z=float3(dz,1.);
        normal=normalize(cross(y,z)*normal.x+cross(z,x)*normal.y+cross(x,y)*normal.z);
        vertex.xy+=shift;
    }
}
#endif
