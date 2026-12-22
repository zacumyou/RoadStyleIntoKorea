using Colossal.Mathematics;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 internal static class ShoulderNodeGeometry {
  internal static bool Clear(Bezier4x3 a,Bezier4x3 b,System.Collections.Generic.List<(Geometry.Arc Arc,float Half)> drives){
   for(int i=0;i<=16;i++){
    float t=i/16f;var p=Geometry.Position(a,t);var q=Geometry.Position(b,t);
    foreach(var lane in drives){
     var mid=(p+q)*.5f;var near=Geometry.Position(lane.Arc.Curve,lane.Arc.Nearest(mid));
     var d=q.xz-p.xz;float u=math.saturate(math.dot(near.xz-p.xz,d)/math.max(.001f,math.lengthsq(d)));
     if(math.abs(mid.y-near.y)<1.25f&&math.distance(near.xz,p.xz+u*d)<lane.Half+.025f)return false;
    }
   }
   return true;
  }
  internal static bool Fit(Bezier4x3 l,Bezier4x3 r,NodeSurfaceSync sync,PavingNodeWarp warp,float inner,float outer,float height,out Bezier4x3 a,out Bezier4x3 b){
   float3 At(float x,float t){
    float f=sync.Map(x,t,l,r);
    if(warp!=null)f=warp.Map(f,t,l,r,sync);
    return math.lerp(Geometry.Position(l,t),Geometry.Position(r,t),f)+new float3(0,height,0);
   }
   Bezier4x3 Rail(float x){
    var p=At(x,0);var u=At(x,1f/3)-p;var v=At(x,2f/3)-p;var w=At(x,1)-p;
    return new Bezier4x3(p,p+(18*u-9*v+2*w)/6,p+(-9*u+18*v-5*w)/6,p+w);
   }
   a=Rail(inner);b=Rail(outer);
   if(inner<0||inner>1||outer<0||outer>1||math.distance(a.a.xz,a.d.xz)<.5f)return false;
   for(int k=0;k<=32;k++){
    float t=k/32f;var p=Geometry.Position(a,t);var q=Geometry.Position(b,t);
    if(math.distance(p,At(inner,t))>.075f||math.distance(q,At(outer,t))>.075f||!(math.distance(p.xz,q.xz)>.2f))return false;
   }
   return true;
  }
 }
}