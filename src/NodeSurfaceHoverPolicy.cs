using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 internal static class NodeSurfaceHoverPolicy {
  internal static bool CornerRatio(bool start,float offset,float roadWidth,float nodeWidth,float split,out float ratio){
   float x=start?-offset:offset;
   bool right=x>=0;
   x+=(right?1:-1)*(nodeWidth-roadWidth)*.5f;
   float origin=right?split:-nodeWidth*.5f;
   float width=(right?nodeWidth*.5f:split)-origin;
   ratio=width>.01f?(x-origin)/width:-1;
   return ratio>=0&&ratio<=1;
  }
  internal static bool AlignCorner(float3 seam,ref Colossal.Mathematics.Bezier4x3 curve){
   if(math.distancesq(curve.d,seam)<math.distancesq(curve.a,seam))curve=Geometry.Reverse(curve);
   if(!(math.distance(curve.a,seam)<1.5f&&math.distance(curve.d,seam)>.1f))return false;
   curve.b+=seam-curve.a;curve.a=seam;return true;
  }
  internal static bool Nearer(Geometry.Arc arc,float3 hit,float best,out float3 point,out float distance){
   point=Geometry.Position(arc.Curve,arc.Nearest(hit));distance=math.distancesq(point.xz,hit.xz);
   return math.abs(point.y-hit.y)<=1.5f&&distance<best;
 }
}
}
