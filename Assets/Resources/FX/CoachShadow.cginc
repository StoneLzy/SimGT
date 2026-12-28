#include "UnityCG.cginc"
#include "CoachPanel.cginc"
struct sgShadowVertex{V2F_SHADOW_CASTER;};
sgShadowVertex sgShadow(appdata_base v){
    sgShadowVertex o;
    sgWings(v.vertex,v.normal);
    TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
    return o;
}
float4 sgDepth(sgShadowVertex i):SV_Target{
    SHADOW_CASTER_FRAGMENT(i)
}
