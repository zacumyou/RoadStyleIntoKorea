using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {internal static class EndpointRefreshPolicy {
 internal static Bezier4x3 Curve(Bezier4x3 c,bool start)=>RenderReusePolicy.Endpoint(c,start);
 internal static List<(Bezier4x3 Curve,Entity Prefab,float Width,bool Pedestrian)> Lanes(
  List<(Bezier4x3 Curve,Entity Prefab,float Width,bool Pedestrian)> lanes,Bezier4x3 road,bool start){
  var result=new List<(Bezier4x3,Entity,float,bool)>();var point=start?road.a:road.d;
  foreach(var lane in lanes){bool first=lane.Pedestrian?math.distancesq(lane.Curve.a.xz,point.xz)<=math.distancesq(lane.Curve.d.xz,point.xz):math.distancesq(lane.Curve.a,point)<=math.distancesq(lane.Curve.d,point);
   result.Add((Curve(lane.Curve,first),lane.Prefab,lane.Width,lane.Pedestrian));}
  return result;
 }
}}
