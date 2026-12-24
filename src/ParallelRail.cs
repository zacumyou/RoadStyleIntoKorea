using Colossal.Mathematics;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 internal static class ParallelRail {
  // RoadElevatedSide0.5 and RoadElevatedSideRaised0.5, local mesh X.
  // Positive inset points toward traffic. The lower barrier is wider than the rail.
  internal const float Axis=-.0846f,Outside=-.19951f;
  internal static float Inset(float pieceInset,int mode,float extent){
   float gap=math.max(0,extent)+.03f;
   return pieceInset+(mode==1?gap:mode==3?Outside-gap:Axis);
  }
  internal static float Score(float3 point,float3 hit,float radius){
   float score=ParallelHoverGeometry.Score(point,hit,radius,true);
   float d=math.distance(point.xz,hit.xz);
   if(d>1.35f||math.abs(point.y-hit.y)>1.45f)return float.PositiveInfinity;
   return score-.95f*math.saturate((1.35f-d)/.75f);
  }
  // At transitions the deck can change width. Interpolate in metres from
  // the exterior, not as a fixed percentage of the first road's width.
  internal static Bezier4x3 Path(Bezier4x3 left,Bezier4x3 right,bool onRight,float2 from,float2 to){
   float3 At(float t){
    var a=Geometry.Position(onRight?right:left,t);
    var span=Geometry.Position(onRight?left:right,t)-a;
    var offset=math.lerp(from,to,t);
    return a+span*(offset.x/math.max(.1f,math.length(span.xz)))+new float3(0,offset.y,0);
   }
   var p=At(0);var q=At(1);
   var x=27*(At(1f/3)-p)-(q-p);var y=27*(At(2f/3)-p)-8*(q-p);
   return new Bezier4x3(p,p+(2*x-y)/18,p+(2*y-x)/18,q);
  }
 }
}
