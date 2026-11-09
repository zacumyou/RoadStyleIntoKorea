using Game.Net;
using Game.Prefabs;
using Unity.Entities;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 int GuideSourceLaneCount(Entity node,Entity lane){
  if(!EntityManager.HasComponent<Lane>(lane)||!EntityManager.HasBuffer<ConnectedEdge>(node))return 0;
  int source=EntityManager.GetComponentData<Lane>(lane).m_StartNode.GetOwnerIndex();
  foreach(var connection in EntityManager.GetBuffer<ConnectedEdge>(node,true)){
   var road=connection.m_Edge;if(road.Index!=source||!IsRoad(road)||!EntityManager.HasComponent<Composition>(road))continue;
   var composition=EntityManager.GetComponentData<Composition>(road).m_Edge;int count=0;
   if(EntityManager.HasBuffer<NetCompositionLane>(composition))foreach(var item in EntityManager.GetBuffer<NetCompositionLane>(composition,true))
    if((item.m_Flags&LaneFlags.Road)!=0&&(item.m_Flags&(LaneFlags.Master|LaneFlags.Secondary|LaneFlags.Parking|LaneFlags.BicyclesOnly|LaneFlags.Virtual))==0)count++;
   return count;
  }
  return 0; // Unknown source must not bypass the small-road restriction.
 }
 bool AutomaticGuideAllowed(GuideCandidate candidate)=>MarkingPolicy.AutomaticGuideSource(candidate.SourceLanes)&&MarkingPolicy.DrawAutomaticGuide(candidate.Flags,Geometry.LeftAngle(candidate.Source),S.TurnAngle);
}}
