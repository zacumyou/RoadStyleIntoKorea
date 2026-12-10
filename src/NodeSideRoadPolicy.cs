using System.Collections.Generic;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 internal static class NodeSideRoadPolicy {
  internal static float Margin(float width)=>width*.5f+.35f;
  internal static bool Pick(Geometry.Arc inner,Geometry.Arc outer,float3 hit,float width,out float t,out float score){
   t=0;score=float.MaxValue;
   float margin=Margin(width);
   if(inner.Length<2*margin||outer.Length<width||!outer.MayBeNear(hit,17,2))return false;
   float u=inner.Nearest(hit),v=outer.Nearest(hit);
   float3 a=Geometry.Position(inner.Curve,u),b=Geometry.Position(outer.Curve,v);
   float f=math.saturate(math.dot(hit.xz-a.xz,b.xz-a.xz)/math.max(.0001f,math.distancesq(a.xz,b.xz)));
   float3 q=math.lerp(a,b,f);
   if(math.abs(q.y-hit.y)>2||math.distancesq(q.xz,hit.xz)>2.25f)return false;
   float lo=math.max(inner.T(margin),outer.T(width*.5f)),hi=math.min(inner.T(inner.Length-margin),outer.T(outer.Length-width*.5f));
   if(lo>hi+.00001f)return false;
   t=math.clamp(math.lerp(u,v,f),lo,hi);
   var center=math.lerp(Geometry.Position(inner.Curve,t),Geometry.Position(outer.Curve,t),f);
   score=math.distancesq(center.xz,hit.xz);
   return math.isfinite(score)&&score<=margin*margin+2.25f;
  }
  internal static bool Combine(Geometry.Arc a,Geometry.Arc b,Geometry.Arc outerA,Geometry.Arc outerB,out Geometry.Arc inner,out Geometry.Arc outer){
   inner=outer=null;
   for(int i=0;i<4;i++){
    bool flipA=(i&1)!=0,flipB=(i&2)!=0;
    var x=flipA?Geometry.Reverse(a.Curve):a.Curve;var y=flipB?Geometry.Reverse(b.Curve):b.Curve;
    if(math.distance(x.d,y.a)>.2f)continue;
    var u=flipA?Geometry.Reverse(outerA.Curve):outerA.Curve;var v=flipB?Geometry.Reverse(outerB.Curve):outerB.Curve;
    if(math.distance(u.d,v.a)>.2f||math.dot(Geometry.Tangent(x,1),Geometry.Tangent(y,0))<.965f)continue;
    var line=Geometry.Line(x.a,y.d);var border=Geometry.Line(u.a,v.d);
    var dir=Geometry.Tangent(line,.5f);var normal=Geometry.Left(dir);
    float depth=math.dot(u.a-x.a,normal);
    if(math.abs(depth)<.5f||math.abs(depth)>16||math.dot(dir,Geometry.Tangent(border,.5f))<.99f)continue;
    bool clear=true;
    for(int j=0;j<=12;j++){
     float t=j/12f;
     var p=Geometry.Position(j<=6?x:y,j<=6?t*2:t*2-1);
     var q=Geometry.Position(j<=6?u:v,j<=6?t*2:t*2-1);
     if(math.abs(math.dot(p-line.a,normal))>.16f||math.abs(math.dot(q-line.a,normal)-depth)>.18f||
        math.abs(p.y-math.lerp(line.a.y,line.d.y,math.distance(p.xz,line.a.xz)/math.max(.01f,math.distance(line.a.xz,line.d.xz))))>.2f){clear=false;break;}
    }
    if(!clear)continue;
    inner=new Geometry.Arc(line);outer=new Geometry.Arc(border);return true;
   }
   return false;
  }
  internal static bool Exterior(List<float3> strips,bool right,float outside,out float lo,out float hi,out float top){
   lo=float.MaxValue;hi=float.MinValue;top=float.MinValue;
   // Grow only a contiguous strip from the road exterior, never bridge a car lane.
   strips.Sort((a,b)=>a.x.CompareTo(b.x));

   for(int i=0;i<strips.Count;i++){
    var strip=strips[right?strips.Count-1-i:i];
    if(hi==float.MinValue){if(right?strip.y<outside-.65f:strip.x>outside+.65f)return false;lo=strip.x;hi=strip.y;}
    else {if(right?strip.y<lo-.05f:strip.x>hi+.05f)break;lo=math.min(lo,strip.x);hi=math.max(hi,strip.y);}
    top=math.max(top,strip.z);
   }
   return hi-lo>=.5f;
  }
 }
}
