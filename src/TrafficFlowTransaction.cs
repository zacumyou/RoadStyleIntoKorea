using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Common;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 struct FlowNetworkLane {internal Entity Owner,Prefab,OwnerPrefab;internal Lane Link;internal Bezier4x3 Source;}
 struct FlowEdit {internal Entity Lane;internal Curve Original,Target;}
 readonly Dictionary<Entity,Dictionary<Entity,FlowNetworkLane>> flowNetworks=new Dictionary<Entity,Dictionary<Entity,FlowNetworkLane>>();
 FlowNetworkLane ReadFlowLane(Entity lane)=>new FlowNetworkLane{Owner=EntityManager.GetComponentData<Owner>(lane).m_Owner,Prefab=Prefab(lane),OwnerPrefab=Prefab(EntityManager.GetComponentData<Owner>(lane).m_Owner),Link=EntityManager.GetComponentData<Lane>(lane),Source=SourceCurve(lane)};
 void CaptureFlowNetwork(Entity node){
  var snapshot=new Dictionary<Entity,FlowNetworkLane>();
  foreach(var lane in TrafficLanes(node,true))snapshot[lane]=ReadFlowLane(lane);
  flowNetworks[node]=snapshot;
 }
 bool FlowNetworkMatches(Entity node,List<Entity> lanes){
  if(!flowNetworks.TryGetValue(node,out var snapshot)||snapshot.Count!=lanes.Count)return false;
  foreach(var lane in lanes){
   if(!snapshot.TryGetValue(lane,out var old))return false;
   var current=ReadFlowLane(lane);
   if(current.Owner!=old.Owner||current.Prefab!=old.Prefab||current.OwnerPrefab!=old.OwnerPrefab||!current.Link.Equals(old.Link)||!Geometry.SameCurve(current.Source,old.Source))return false;
   if(EntityManager.HasComponent<Updated>(current.Owner))return false;
  }
  return true;
 }
 void DiscardFlowPlan(Entity node){flowPlans.Remove(node);flowNetworks.Remove(node);}
 void ReplanFlowNode(Entity node){
  DiscardFlowPlan(node);
  if(!SafeNode(node))return;
  EnqueueCrossOnly(node);
  foreach(var item in EntityManager.GetBuffer<ConnectedEdge>(node,true)){
   var edge=item.m_Edge;if(!IsRoad(edge))continue;
   EnqueueCrossOnly(edge);RequestApproachStops(edge);
  }
  TestTrace.Event("FLOW_REPLAN",$"node={node}");
 }
 void InvalidateFlowNetwork(Entity owner){
  // Only queued plans at the changed owner and its immediate endpoints.
  if(flowPlans.ContainsKey(owner))ReplanFlowNode(owner);
  foreach(var neighbor in DirectRefreshNeighbors(owner))if(flowPlans.ContainsKey(neighbor))ReplanFlowNode(neighbor);
 }
 bool PrepareFlowEdits(List<Entity> lanes,Dictionary<Game.Pathfind.PathNode,float3> points,List<FlowEdit> edits){
  var uses=new Dictionary<Game.Pathfind.PathNode,int>();
  foreach(var point in points){if(point.Key.Equals(default(Game.Pathfind.PathNode))||!math.all(math.isfinite(point.Value)))return false;uses[point.Key]=0;}
  foreach(var lane in lanes){
   var link=EntityManager.GetComponentData<Lane>(lane);
   // Moving an endpoint that another lane uses as an interior attachment is unsafe.
   if(points.ContainsKey(link.m_MiddleNode))return false;
   bool a=points.TryGetValue(link.m_StartNode,out var first),d=points.TryGetValue(link.m_EndNode,out var last);
   if(!a&&!d)continue;
   if(a)uses[link.m_StartNode]++;if(d)uses[link.m_EndNode]++;
   var original=WalkBase(lane,EntityManager.GetComponentData<Curve>(lane));
   var source=SourceCurve(lane);
   if(a&&EntityManager.HasComponent<Game.Net.CarLane>(lane)&&EntityManager.HasComponent<Edge>(EntityManager.GetComponentData<Owner>(lane).m_Owner)&&TrafficCurvePolicy.ExtendsRoadStart(source,first)){
    TestTrace.Event("FLOW_REJECTED",$"lane={lane} reason=upstream-road-start original={source.a} requested={first}");
    return false;
   }
   var target=Geometry.MoveEndpoints(source,a?first:original.m_Bezier.a,d?last:original.m_Bezier.d);
   bool changed=!Geometry.SameCurve(target,original.m_Bezier);
   float length=changed?new Geometry.Arc(target).Length:original.m_Length;
   if(!TrafficCurvePolicy.Valid(target,length))return false;
   // Shared keys use exactly the same target, rather than independently fitted endpoints.
   if(a&&math.distancesq(target.a,first)>.000001f||d&&math.distancesq(target.d,last)>.000001f)return false;
   if(changed)edits.Add(new FlowEdit{Lane=lane,Original=original,Target=new Curve{m_Bezier=target,m_Length=length}});
  }
  foreach(var count in uses.Values)if(count<2)return false;
  return true;
 }
}}
