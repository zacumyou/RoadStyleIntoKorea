using Colossal.Mathematics;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 internal readonly struct ParallelSnapArc {
  readonly Geometry.Arc arc;
  readonly float2 normal;
  readonly float min,max;
  internal ParallelSnapArc(Geometry.Arc source){
   arc=source;
   var c=source.Curve;
   var span=math.normalizesafe(c.d.xz-c.a.xz);
   normal=new float2(-span.y,span.x);
   float b=math.dot(c.b.xz-c.a.xz,normal),d=math.dot(c.d.xz-c.a.xz,normal);
   float middle=math.dot(c.c.xz-c.a.xz,normal);
   // A cubic stays between the extrema of its four projected control points.
   // Allow for rounding when position is evaluated in world coordinates.
   float magnitude=math.cmax(math.max(math.max(math.abs(c.a.xz),math.abs(c.b.xz)),math.max(math.abs(c.c.xz),math.abs(c.d.xz))));
   float tolerance=.002f+magnitude*.000002f;
   min=math.min(math.min(0,b),math.min(middle,d))-tolerance;
   max=math.max(math.max(0,b),math.max(middle,d))+tolerance;
  }
  internal bool TryPoint(float3 hit,float radius,out float3 point){
   point=default;
   if(!arc.MayBeNear(hit,radius,2))return false;
   float side=math.dot(hit.xz-arc.Curve.a.xz,normal);
   if(side<min-radius||side>max+radius)return false;
   point=Geometry.Position(arc.Curve,arc.Nearest(hit));return true;
  }
 }
}
