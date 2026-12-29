using System.Collections.Generic;
using UnityEngine;

namespace SimGT
{
    // Read only the small, full-resolution mirror parts once per model. Keep
    // the apertures in chassis space, independent of LOD and suspension motion.
    internal sealed class MirrorLayout
    {
        static readonly Dictionary<string,MirrorLayout> cache=new();
        static readonly List<Vector3> vertices=new();
        public static MirrorLayout For(ModelAsset model){
            if(!cache.TryGetValue(model.name,out var layout))
                cache.Add(model.name,layout=new MirrorLayout(model));
            return layout;
        }

        Bounds centre,left,right;
        internal bool Centre=>centre.size.x>.04f;
        internal bool Side(int side,out Vector3 anchor){
            var bounds=side<0?left:right;
            anchor=bounds.center;
            return bounds.size.x>.034f;
        }
        static void Include(ref Bounds bounds,Vector3 v){
            if(bounds.size==Vector3.zero)bounds=new Bounds(v,Vector3.one*.0001f);
            else bounds.Encapsulate(v);
        }
        MirrorLayout(ModelAsset model){
            foreach(var part in model.parts){
                bool mid=part.surface=="Mirror";
                if(!mid&&part.surface!="SideMirror")continue;
                part.mesh.GetVertices(vertices);
                if(mid){
                    // Some race cars have a separate dash monitor in addition
                    // to the overhead mirror. Both use the same rear feed.
                    float top=0;
                    foreach(var v in vertices)if(Mathf.Abs(v.x+part.pivot.x)<.58f)
                        top=Mathf.Max(top,v.y+part.pivot.y);
                    foreach(var v in vertices){
                        Vector3 p=v+part.pivot;
                        if(Mathf.Abs(p.x)>.58f)continue;
                        if(p.y<top-.145f)continue;
                        Include(ref centre,p);
                    }
                }else foreach(var v in vertices){
                    Vector3 p=v+part.pivot;
                    if(p.x<0)Include(ref left,p);
                    else Include(ref right,p);
                }
            }
            vertices.Clear();
        }

        // Project the normal seated view, not the live shake, steering look or
        // speed zoom. The leaderboard must never bob as the driver looks around.
        internal Rect Project(Vector3 seat,float nod,float yaw,float fov,float aspect){
            if(!Centre)return default;
            Quaternion view=Quaternion.Inverse(Quaternion.Euler(nod,yaw,0));
            float scale=.5f/Mathf.Tan(.5f*fov*Mathf.Deg2Rad);
            Vector3 offset=centre.center-seat,size=centre.extents;
            Vector2 low=Vector2.one*10,high=-low;
            for(int i=0;i<8;i++){
                Vector3 point=view*(offset+new Vector3((i&1)==0?-size.x:size.x,
                    (i&2)==0?-size.y:size.y,(i&4)==0?-size.z:size.z));
                if(point.z<.023f)continue;
                Vector2 uv=new Vector2(.5f+point.x*scale/(point.z*aspect),.5f-point.y*scale/point.z);
                low=Vector2.Min(low,uv);high=Vector2.Max(high,uv);
            }
            low=Vector2.Max(low,Vector2.zero);
            high=Vector2.Min(high,Vector2.one);
            if(high.x-low.x<.042f||high.y-low.y<.018f)return default;
            return Rect.MinMaxRect(low.x,low.y,high.x,high.y);
        }
    }
}
