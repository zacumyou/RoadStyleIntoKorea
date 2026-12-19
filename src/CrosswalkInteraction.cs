using Colossal.Mathematics;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 internal Entity CrosswalkJunction(Entity target,float3 hit){
  if(IsRoad(target)){var edge=EntityManager.GetComponentData<Edge>(target);target=math.distancesq(hit,CurveOf(target).a)<=math.distancesq(hit,CurveOf(target).d)?edge.m_Start:edge.m_End;}
  if(!SafeNode(target)||!EntityManager.HasBuffer<ConnectedEdge>(target))return Entity.Null;
  var roads=new System.Collections.Generic.HashSet<Entity>();foreach(var c in EntityManager.GetBuffer<ConnectedEdge>(target,true))if(IsRoad(c.m_Edge))roads.Add(c.m_Edge);
  return roads.Count>=3?target:Entity.Null;
 }
 internal void JunctionCrosswalkTool(Entity node,Game.Rendering.OverlayRenderSystem.Buffer draw,bool apply,bool? pedestrianArrows){
  if(!SafeNode(node))return;
  var roads=new System.Collections.Generic.HashSet<Entity>();foreach(var c in EntityManager.GetBuffer<ConnectedEdge>(node,true))if(IsRoad(c.m_Edge))roads.Add(c.m_Edge);
  foreach(var road in roads){
   bool start=EntityManager.GetComponentData<Edge>(road).m_Start==node;Bezier4x3 curve=default;bool exists=false;
   foreach(var lane in NearbyCrossings(road))if(CrossingRoad(lane,out bool side)==road&&side==start){curve=CrosswalkCurve(lane);exists=true;draw.DrawCurve(new UnityEngine.Color(.1f,.85f,1,.65f),curve,CrosswalkStylePolicy.Width((int)S.CrosswalkBrush),new float2(0));}
   if(!exists){if(!TryNewCrosswalkPreview(road,start,out curve))continue;draw.DrawCurve(new UnityEngine.Color(.1f,.85f,1,.65f),curve,CrosswalkStylePolicy.Width((int)S.CrosswalkBrush),new float2(0));}
   if(apply){var owner=road;var atStart=start;var point=Geometry.Position(curve,.5f);int size=(int)S.CrosswalkBrush;
    localStyleCommands.Enqueue(()=>{if(!IsRoad(owner))return;var ends=EntityManager.GetComponentData<Edge>(owner);if((atStart?ends.m_Start:ends.m_End)!=node)return;var previous=S.CrosswalkBrush;try{S.CrosswalkBrush=(CrosswalkSize)size;PrepareToolTarget(owner);ChooseCrosswalk(owner,point,false,pedestrianArrows,atStart);}finally{S.CrosswalkBrush=previous;}});
   }
  }
  if(apply){targetedActive=true;PrioritizeUserEdit();}
 }
 float CrosswalkRoadWidth(Entity road){
  if(EntityManager.HasComponent<Composition>(road)){
   var composition=EntityManager.GetComponentData<Composition>(road).m_Edge;
   if(EntityManager.HasComponent<NetCompositionData>(composition)){
    float width=EntityManager.GetComponentData<NetCompositionData>(composition).m_Width;
    if(width>0&&math.isfinite(width))return width;
   }
  }
  var prefab=Prefab(road);
  return EntityManager.HasComponent<NetGeometryData>(prefab)?EntityManager.GetComponentData<NetGeometryData>(prefab).m_DefaultWidth:0;
 }
 bool ForceCrosswalkArrows(Entity lane){
  var road=CrossingRoad(lane,out bool start);if(road==Entity.Null)return false;
  if(EntityManager.HasComponent<CrosswalkChoice>(road)){
   var choice=EntityManager.GetComponentData<CrosswalkChoice>(road);
   if(CrosswalkStylePolicy.Valid(start?choice.Start:choice.End))return start?choice.ForceStartArrows:choice.ForceEndArrows;
  }
  return CrosswalkStylePolicy.RoadArrows(RoadLaneCount(road));
 }
 bool TryNewCrosswalkPreview(Entity road,bool start,out Bezier4x3 curve,int requested=0){
  curve=default;if(!NativeCrossingSide(road,start,out _))return false;
  var prefab=Prefab(road);if(!EntityManager.HasComponent<NetData>(prefab)||(EntityManager.GetComponentData<NetData>(prefab).m_SideFlagMask&CompositionFlags.Side.AddCrosswalk)==0)return false;
  var arc=new Geometry.Arc(CurveOf(road));float width=0;
  if(EntityManager.HasComponent<Composition>(road)){var cp=EntityManager.GetComponentData<Composition>(road).m_Edge;
   if(EntityManager.HasBuffer<NetCompositionLane>(cp))foreach(var lane in EntityManager.GetBuffer<NetCompositionLane>(cp,true)){
    if((lane.m_Flags&LaneFlags.Road)==0||(lane.m_Flags&(LaneFlags.Master|LaneFlags.Secondary|LaneFlags.Parking))!=0)continue;
    float half=EntityManager.HasComponent<NetLaneData>(lane.m_Lane)?EntityManager.GetComponentData<NetLaneData>(lane.m_Lane).m_Width*.5f:1.5f;width=math.max(width,math.abs(lane.m_Position.x)+half);
   }
  }
  if(width<1)return false;
  float from=math.min(arc.Length*.4f,width+CrosswalkStylePolicy.Width(requested>0?requested:(int)S.CrosswalkBrush)*.5f);
  float at=start?from:arc.Length-from;var p=arc.At(at);var left=Geometry.Left(Geometry.Tangent(arc.Curve,arc.T(at)));
  curve=Geometry.Line(p-left*width,p+left*width);return true;
 }
}}
