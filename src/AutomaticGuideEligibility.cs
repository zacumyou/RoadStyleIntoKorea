using Game.Net;
using Game.Prefabs;
using Unity.Entities;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 int GuideSourceLaneCount(Entity road){
   if(!IsRoad(road)||!EntityManager.HasComponent<Composition>(road))return 0;
   var composition=EntityManager.GetComponentData<Composition>(road).m_Edge;int count=0;
   if(EntityManager.HasBuffer<NetCompositionLane>(composition))foreach(var item in EntityManager.GetBuffer<NetCompositionLane>(composition,true))
    if((item.m_Flags&LaneFlags.Road)!=0&&(item.m_Flags&(LaneFlags.Master|LaneFlags.Secondary|LaneFlags.Parking|LaneFlags.BicyclesOnly|LaneFlags.Virtual))==0)count++;
   return count;
 }
 bool AutomaticGuideAllowed(GuideCandidate candidate)=>MarkingPolicy.AutomaticGuideSource(candidate.SourceLanes)&&MarkingPolicy.DrawAutomaticGuide(candidate.Flags,Geometry.LeftAngle(candidate.Source),S.TurnAngle);
}}
