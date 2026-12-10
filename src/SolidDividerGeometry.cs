using Colossal.Mathematics;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 internal static class SolidDividerGeometry {
  internal static bool SameLine(float first,bool reverse,float second,bool otherReverse)=>
   reverse==otherReverse&&math.abs(first-second)<.6f;

  internal readonly struct End {
   internal readonly float3 Point,Direction;
   internal readonly bool Outgoing;
   internal End(Bezier4x3 curve,bool outgoing){
    Outgoing=outgoing;
    Point=outgoing?curve.d:curve.a;
    Direction=Geometry.Tangent(curve,outgoing?1:0);
   }
  }

  internal static bool Touches(End incoming,End next)=>
   incoming.Outgoing!=next.Outgoing&&Fits(incoming.Point,incoming.Direction,next.Point,next.Direction);

  static bool Fits(float3 first,float3 heading,float3 second,float3 nextHeading)=>
   math.distancesq(first.xz,second.xz)<=.30f*.30f&&math.abs(first.y-second.y)<=.18f&&
   math.dot(math.normalizesafe(heading.xz),math.normalizesafe(nextHeading.xz))>=.8f;

  internal static bool Joins(End first,End second,Bezier4x3 nodeCurve)=>
   first.Outgoing!=second.Outgoing&&
   (first.Outgoing?Matches(first,second,nodeCurve):Matches(second,first,nodeCurve));

  static bool Matches(End first,End last,Bezier4x3 curve)=>
   Fits(first.Point,first.Direction,curve.a,Geometry.Tangent(curve,0))&&
   Fits(curve.d,Geometry.Tangent(curve,1),last.Point,last.Direction);
 }
}
