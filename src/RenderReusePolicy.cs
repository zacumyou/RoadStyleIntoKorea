using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {internal static class RenderReusePolicy {
 internal static bool WideIndices(int vertexCount)=>vertexCount>ushort.MaxValue;
 internal static Bezier4x3 Raise(Bezier4x3 c,float dy){var d=new float3(0,dy,0);return new Bezier4x3(c.a+d,c.b+d,c.c+d,c.d+d);}
 internal static bool VerticalShift(Bezier4x3 a,Bezier4x3 b,float dy)=>Geometry.SameCurve(Raise(a,dy),b);
 internal static bool SameIndices(List<int> a,List<int> b){if(a==null||a.Count!=b.Count)return false;for(int i=0;i<a.Count;i++)if(a[i]!=b[i])return false;return true;}
 internal static bool Horizontal(Bezier4x3 a,Bezier4x3 b)=>math.distancesq(a.a.xz,b.a.xz)<.000001f&&math.distancesq(a.b.xz,b.b.xz)<.000001f&&math.distancesq(a.c.xz,b.c.xz)<.000001f&&math.distancesq(a.d.xz,b.d.xz)<.000001f;
 // The shared boundary depends on position and tangent direction, not the
 // distance of a Bezier handle. Keep degeneracy and slope changes observable.
 internal static Bezier4x3 Endpoint(Bezier4x3 c,bool start){
  float3 p=start?c.a:c.d,t=start?c.b-c.a:c.c-c.d;
  var q=p+math.normalizesafe(t);return new Bezier4x3(p,q,q,p);
 }
}}
