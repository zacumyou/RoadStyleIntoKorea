using Unity.Mathematics;
namespace RoadStyleIntoKorea {internal static class CrossingOwnerPolicy {
 internal static float PickDistance(Geometry.Arc arc,float3 hit){
  var p=Geometry.Position(arc.Curve,arc.Nearest(hit));
  return math.abs(p.y-hit.y)>3?float.PositiveInfinity:math.distancesq(p.xz,hit.xz);
 }
 internal static bool MatchesEndpoints(int road,int first,int last)=>road==first&&road==last;
 internal static bool Accept(int connections,bool nodeOwned,float alignment,float approachDistance)
  =>nodeOwned&&connections==2||math.abs(alignment)<=.6f&&(!nodeOwned||approachDistance>.5f);
}}
