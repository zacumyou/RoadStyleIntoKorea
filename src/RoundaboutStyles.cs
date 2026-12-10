using System.Collections.Generic;
using Game.Net;
using Game.Prefabs;
using CarLane=Game.Net.CarLane;
using PedestrianLane=Game.Net.PedestrianLane;
using Unity.Entities;
using Unity.Mathematics;
using Colossal.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 bool RoundaboutNode(Entity node){
  if(!SafeNode(node))return false;
  foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true)){
   var road=link.m_Edge;if(!IsRoad(road))continue;var ends=EntityManager.GetComponentData<Edge>(road);
   if(ends.m_Start==node&&EntityManager.HasComponent<StartNodeGeometry>(road)&&EntityManager.GetComponentData<StartNodeGeometry>(road).m_Geometry.m_MiddleRadius>0)return true;
   if(ends.m_End==node&&EntityManager.HasComponent<EndNodeGeometry>(road)&&EntityManager.GetComponentData<EndNodeGeometry>(road).m_Geometry.m_MiddleRadius>0)return true;
  }return false;
 }
 Entity RoundaboutNearestRoad(List<Entity> roads,float3 point){
  Entity result=Entity.Null;float best=float.MaxValue;
  foreach(var road in roads){var arc=new Geometry.Arc(CurveOf(road));float distance=math.distancesq(point.xz,Geometry.Position(arc.Curve,arc.Nearest(point)).xz);if(distance<best){best=distance;result=road;}}
  return result;
 }
 IEnumerable<int> RoundaboutEdgeSteps(Entity node,Record record,List<Entity> roads,bool inspect,JunctionObstacleIndex traffic){
  var lanes=Lanes(node);var ribbons=new List<RoadRibbon>(EdgeRoadRibbons(node));var sidewalks=RoundaboutWalkMask(lanes);var painted=new List<Bezier4x3>();
  foreach(var lane in lanes){
   if(!EntityManager.HasComponent<CarLane>(lane)||EntityManager.HasComponent<MasterLane>(lane))continue;
   var flags=EntityManager.GetComponentData<CarLane>(lane).m_Flags;
   if((flags&CarLaneFlags.Roundabout)==0||(flags&(CarLaneFlags.Forbidden|CarLaneFlags.SideConnection))!=0)continue;
   var curve=CurveOf(lane);
   foreach(bool left in new[]{false,true}){
    if((flags&(left?CarLaneFlags.LeftLimit:CarLaneFlags.RightLimit))==0)continue;
    var road=RoundaboutNearestRoad(roads,Geometry.Position(curve,.5f));if(road==Entity.Null)continue;
    var style=JunctionEdgeStyle(road,Geometry.Position(curve,.5f));if(style==EdgeStyle.None||style==EdgeStyle.Original)continue;
    var boundary=Geometry.Offset(curve,(left?1:-1)*EdgeTaperPolicy.OutsideOffset(Width(lane),EdgePaintHalfWidth(style),S.EdgeLaneGap));
    if(painted.Exists(p=>Geometry.SameCurve(p,boundary)))continue;painted.Add(boundary);
    PaintJoin(node,record,style,boundary,ribbons,inspect:inspect,overrideWalk:sidewalks,traffic:traffic);yield return 0;
   }
  }
  if(inspect)captureText.AppendLine("ROUNDABOUT_EDGES node="+node+" nativeBoundaries="+painted.Count);
 }
 SidewalkFootprint RoundaboutWalkMask(List<Entity> lanes){
  var mask=new SidewalkFootprint();foreach(var lane in lanes){if(!EntityManager.HasComponent<PedestrianLane>(lane)||IsCrosswalk(lane))continue;
   var curve=CurveOf(lane);float half=Width(lane)*.5f;PavingSurfaceGeometry.Build(Geometry.Offset(curve,half),Geometry.Offset(curve,-half),out var vertices,out var indices);mask.Add(vertices,indices);
  }return mask;
 }
 float RoundaboutPavingLift(Entity road,PavingRegion region){
  var cp=EntityManager.GetComponentData<Composition>(road).m_Edge;
  if(EntityManager.HasBuffer<NetCompositionLane>(cp))foreach(var lane in EntityManager.GetBuffer<NetCompositionLane>(cp,true))
   if((lane.m_Flags&LaneFlags.Pedestrian)!=0&&lane.m_Position.x>=region.Min-.1f&&lane.m_Position.x<=region.Max+.1f)return region.Height-lane.m_Position.y;
  return 0;
 }
 IEnumerable<int> RoundaboutPavingSteps(Entity node,Record record,List<Entity> roads){
  var lanes=Lanes(node);int count=0;
  foreach(var lane in lanes){
   if(!EntityManager.HasComponent<PedestrianLane>(lane)||IsCrosswalk(lane))continue;
   var curve=CurveOf(lane);var mid=Geometry.Position(curve,.5f);var road=RoundaboutNearestRoad(roads,mid);
   var preview=record.HoverPreview;
   if(road==Entity.Null||(preview==null?!EntityManager.HasBuffer<PavingChoice>(road):preview.Edge!=road))continue;
   var choices=new List<PavingChoice>();if(preview==null)foreach(var saved in EntityManager.GetBuffer<PavingChoice>(road,true))choices.Add(saved);
   PavingRegion nearest=null;float best=float.MaxValue;
   foreach(var region in PavingRegions(road)){
    if(region.Kind==3)continue;
    foreach(var arc in new[]{region.FirstArc,region.SecondArc}){float d=math.distancesq(mid.xz,Geometry.Position(arc.Curve,arc.Nearest(mid)).xz);if(d<best){best=d;nearest=region;}}
   }
   if(nearest==null||preview!=null&&!preview.Contains(nearest))continue;var choice=preview!=null?new PavingChoice{Style=1}:SelectedPaving(road,nearest,choices);if(!ResolveFinish(choice,out int style,out float scale,out _,node))continue;
   // Native pedestrian width bounds the strip; reserve a curb margin on both sides.
   float half=math.min(Width(lane),nearest.PaintMax-nearest.PaintMin)*.5f-.15f;if(half<.25f)continue;
   float lift=RoundaboutPavingLift(road,nearest);var rise=new float3(0,lift,0);curve=new Bezier4x3(curve.a+rise,curve.b+rise,curve.c+rise,curve.d+rise);
   PaintPavingSurface(record,style,Geometry.Offset(curve,half),Geometry.Offset(curve,-half),owner:node,scale:scale,world:choice.WorldLocked,reverse:math.dot(Geometry.Left(Geometry.Tangent(curve,.5f)),mid-EntityManager.GetComponentData<Node>(node).m_Position)<0);count++;yield return 0;
  }
  TestTrace.Event("ROUNDABOUT_PAVING","node="+node+" nativeWalkStrips="+count);
 }
}}
