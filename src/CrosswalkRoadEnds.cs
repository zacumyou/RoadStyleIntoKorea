using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
public partial class StyleSystem {
 // Only known road surfaces without either sidewalk qualify. Lane count is not a sidewalk test.
 bool FullRoadCrosswalk(Entity lane,ref Bezier4x3 curve,ref List<Bounds1> cuts){
  if(TransitionCrossing(lane))return false; // retain the native bend crossing span on either road type
  var road=CrossingRoad(lane,out bool start);if(road==Entity.Null)return false;
  if(HighwayCrosswalkSpan(road,ref curve,ref cuts))return true;
  var ribbons=EdgeRoadRibbons(road);if(ribbons.Count==0)return false;
  var mid=Geometry.Position(curve,.5f);var axis=Geometry.Tangent(curve,.5f);
  var intersections=new CrosswalkIntersections(mid,axis);
  bool hasCurb=false;
  foreach(var ribbon in ribbons){
   hasCurb|=ribbon.HasLeftCurb||ribbon.HasRightCurb;
   intersections.Include(ribbon.Left);intersections.Include(ribbon.Right);
  }
  // Crossings can lie inside the node, beyond the edge segment's end.
  if(EntityManager.HasComponent<Composition>(road)&&
     (start?EntityManager.HasComponent<StartNodeGeometry>(road):EntityManager.HasComponent<EndNodeGeometry>(road))){
   var cp=EntityManager.GetComponentData<Composition>(road);var composition=start?cp.m_StartNode:cp.m_EndNode;
   if(EntityManager.HasComponent<NetCompositionData>(composition)){
    var data=EntityManager.GetComponentData<NetCompositionData>(composition);
    var shape=start?EntityManager.GetComponentData<StartNodeGeometry>(road).m_Geometry:EntityManager.GetComponentData<EndNodeGeometry>(road).m_Geometry;
    if(TryRoadRibbonBounds(composition,shape.m_Left,-data.m_Width/2,data.m_Width/2+data.m_MiddleOffset,
       out var left,out var right,out _,out _)){
     intersections.Include(left);intersections.Include(right);
    }
    if(TryRoadRibbonBounds(composition,shape.m_Right,data.m_MiddleOffset,data.m_Width/2-data.m_MiddleOffset,
       out left,out right,out _,out _)){
     intersections.Include(left);intersections.Include(right);
    }
   }
  }
  float lo=intersections.Lo,hi=intersections.Hi;
  if(!math.isfinite(lo)||!math.isfinite(hi)||hi-lo<1)return false;
  // A node can expose only one half of its asphalt ribbons. Expansion must
  // never replace an already full native crossing with that partial interval.
  float originalA=math.dot(curve.a-mid,axis),originalD=math.dot(curve.d-mid,axis);
  var expanded=CrosswalkStripePolicy.ExpandedBounds(lo,hi,originalA,originalD);lo=expanded.x;hi=expanded.y;
  // Paint and preview both own their input cuts. Remapping can only remove entries.
  int kept=0;
  for(int i=0;i<cuts.Count;i++){
   var cut=cuts[i];
   // Native endpoint exclusions describe pedestrian lane ends, not curbs on an alley.
   if(cut.min<=0||cut.max>=1)continue;
   float a=math.saturate((math.dot(Geometry.Position(curve,cut.min)-mid,axis)-lo)/(hi-lo));
   float b=math.saturate((math.dot(Geometry.Position(curve,cut.max)-mid,axis)-lo)/(hi-lo));
   if(b>a)cuts[kept++]=new Bounds1(a,b);
  }
  if(kept<cuts.Count)cuts.RemoveRange(kept,cuts.Count-kept);
  curve=Geometry.Line(mid+axis*lo,mid+axis*hi);return !hasCurb;
 }
}}


