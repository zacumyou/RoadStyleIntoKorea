using Colossal.Mathematics;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 internal static class BridgeJointGeometry {
  internal const float Depth=.60f;
  // Measure along the road. A fraction of the edge would erase neighbours on long bridges.
  internal static bool Same(float a,float b)=>math.abs(a-b)<Depth-.001f;

  // Cut both halves of each outer rail with the normal plane at the cursor.
  // The rail's parameter is not the centre curve's parameter on bends or flared decks.
  static bool Cut(Bezier4x3 rail,float3 origin,float3 axis,out float3 p){
   p=default;
   float a=math.dot(rail.a-origin,axis),b=math.dot(rail.d-origin,axis);
   if(!math.isfinite(a+b)||math.abs(b-a)<.00001f)return false;
   if(math.abs(a)<.0001f){p=rail.a;return true;}
   if(math.abs(b)<.0001f){p=rail.d;return true;}
   if((a<0)==(b<0))return false;
   float lo=0,hi=1;
   for(int i=0;i<19;i++){
    float t=(lo+hi)*.5f;
    p=Geometry.Position(rail,t);
    if((math.dot(p-origin,axis)<0)==(a<0))lo=t;else hi=t;
   }
   return math.all(math.isfinite(p));
  }
  static bool Side(Bezier4x3 first,Bezier4x3 last,float3 origin,float3 axis,out float3 p){
   bool ok=Cut(first,origin,axis,out p);
   if(Cut(last,origin,axis,out var q)&&(!ok||math.distancesq(q.xz,origin.xz)<math.distancesq(p.xz,origin.xz))){p=q;return true;}
   return ok;
  }
  internal static bool Span(Bezier4x3 center,float t,float width,float height,
   Bezier4x3 leftA,Bezier4x3 leftB,Bezier4x3 rightA,Bezier4x3 rightB,out Bezier4x3 span){
   span=default;
   var o=Geometry.Position(center,t);
   var across=Geometry.Left(Geometry.Tangent(center,t));
   var axis=new float3(across.z,0,-across.x);
   if(!math.all(math.isfinite(o))||math.lengthsq(axis)<.9f||!math.isfinite(height))return false;
   bool haveL=Side(leftA,leftB,o,axis,out var l),haveR=Side(rightA,rightB,o,axis,out var r);
   float x=math.dot(l-o,across),z=math.dot(r-o,across);
   if(!haveL||!haveR||x*z>=0||math.abs(x-z)<.5f){
    // Trimmed nodes can lack a rail intersection. Never fall back to a drive lane.
    if(!math.isfinite(width)||width<.5f)return false;
    l=o+across*(width*.5f);r=o-across*(width*.5f);
   }
   l.y+=height;r.y+=height;
   span=Geometry.Line(l,r);
   return true;
  }
 }
}
