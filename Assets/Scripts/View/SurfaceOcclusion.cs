using UnityEngine;

namespace SimGT
{
    // Only the main race camera has this component. Let Unity finish opaque
    // geometry, shade those surfaces, then allow the atmospheric light, glass
    // and particle passes to composite over them in the normal forward path.
    [RequireComponent(typeof(Camera))]
    public sealed class SurfaceOcclusion : MonoBehaviour
    {
        internal FilmLook owner;

        [ImageEffectOpaque]
        void OnRenderImage(RenderTexture src,RenderTexture dst){
            if(!owner||!owner.isActiveAndEnabled||!owner.PrepareSurface(src,dst))
                Graphics.Blit(src,dst);
        }
    }
}
