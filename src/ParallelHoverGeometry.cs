using Colossal.Mathematics;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 internal static class ParallelHoverGeometry {
  internal static float Radius(float metresPerPixel)=>math.clamp(12f*metresPerPixel,3.25f,5f);
  internal static float Retention(float metresPerPixel)=>math.clamp(2f*metresPerPixel,.08f,.28f);

  internal static bool KeepPrevious(float previous,float best,float scale)=>
   math.isfinite(previous)&&previous<=best+Retention(scale);

  // The native hit can be snapped to a lane. Intersect the pointer with the
  // surface elevation so distances refer to what is under the cursor.
  internal static float3 PointerAtHeight(Line3.Segment ray,float3 fallback){
   float dy=ray.b.y-ray.a.y;
   if(math.abs(dy)<.001f)return fallback;
   float t=(fallback.y-ray.a.y)/dy;
   return t>=0&&t<=1?math.lerp(ray.a,ray.b,t):fallback;
  }

  internal static float Score(float3 point,float3 hit,float radius){
   float dy=math.abs(point.y-hit.y);
   float distance=math.distance(point.xz,hit.xz);
   return dy>2f||distance>radius?float.PositiveInfinity:distance+.35f*dy;
  }

  // A near miss on a thin installed mesh may win only after all direct hits.
  // Find the smallest box padding hit by the visible part of the ray.
  internal static float MeshPadding(Bounds3 bounds,Line3.Segment ray,float limit,out float depth){
   depth=0;
   if(MathUtils.Intersect(bounds,ray,out float2 exact)){depth=math.max(0,exact.x);return 0;}
   float lo=0,hi=limit;
   if(!MathUtils.Intersect(new Bounds3(bounds.min-hi,bounds.max+hi),ray,out float2 entry))return float.PositiveInfinity;
   depth=math.max(0,entry.x);
   for(int n=0;n<4;n++){
    float mid=(lo+hi)*.5f;
    if(MathUtils.Intersect(new Bounds3(bounds.min-mid,bounds.max+mid),ray,out entry)){hi=mid;depth=math.max(0,entry.x);}
    else lo=mid;
   }
   return hi;
  }

  internal static bool PreferMesh(float padding,float depth,float bestPadding,float bestDepth)=>
   math.isfinite(padding)&&(padding<bestPadding||padding==bestPadding&&depth<bestDepth);

  internal static int DotCount(float length,float spacing)=>math.clamp((int)math.round(length/spacing),1,128);
  internal static float DotDistance(int index,int count,float length,float time){
   float step=length/count;
   return (index+math.frac(time*.9f/step))*step;
  }
 }
}
