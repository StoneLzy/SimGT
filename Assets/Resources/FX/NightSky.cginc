#ifndef SG_SIDEREAL
#define SG_SIDEREAL
sampler2D _StarCells;
float4 _EquinoxX,_EquinoxY,_EquinoxZ;
float2 nonzeroSide(float2 a){return step(0.,a)*2.-1.;}
float3 starLight(float3 direction,float width,float town){
    float3 equator=float3(dot(direction,_EquinoxX.xyz),dot(direction,_EquinoxY.xyz),dot(direction,_EquinoxZ.xyz));
    float3 q=equator/max(.001,abs(equator.x)+abs(equator.y)+abs(equator.z));
    float2 uv=q.z<0.?(1.-abs(q.yx))*nonzeroSide(q.xy):q.xy;
    float2 centre=(clamp(floor(uv*256.+256.),0.,511.)+.5)/512.;
    float4 pick=tex2Dlod(_StarCells,float4(centre,0.,0.));
    float3 result=0.;
    [branch]if(pick.b>.001){
        // Reconstruct the direction at sub-pixel precision. Filtering the
        // cell indices themselves creates bright moving lines at seams.
        float2 plane=2.*centre-1.;
        float3 n=float3(plane,1.-dot(abs(plane),float2(1.,1.)));
        n.xy+=nonzeroSide(plane)*min(n.z,0.);
        n=normalize(n);
        float3 basis=abs(n.z)>.9995?float3(0,1,0):float3(0,0,1);
        float3 u=normalize(cross(basis,n)),v=cross(n,u);
        float2 miss=float2(dot(equator,u),dot(equator,v))-(pick.rg*255.-128.)/6400.;
        float mag=5.88-(pick.b*255.-1.)*(7.48/254.);
        float spread=.000181+max(.00005,width)*(.637+.036*saturate(3.-mag));
        float sigma2=spread*spread;
        float theta2=dot(miss,miss);
        float energy=exp2((1.61-mag)*.922);
        float path=exp2(-.114/max(.019,direction.y));
        float psf=exp2(-.697*theta2/sigma2);
        psf+=.032*exp2(-.112*theta2/sigma2);
        float visible=1.-smoothstep(4.2-2.88*town,6.05-2.99*town,mag);
        float3 spectrum=lerp(float3(.73,.856,1.18),float3(1.225,.886,.638),pick.a);
        result=spectrum*psf*(.236*energy/(1.+.102*energy))*min(2.75,.00000054/sigma2)*path*visible;
    }
    return result;
}
#endif
