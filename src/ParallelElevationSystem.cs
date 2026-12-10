using Game;using Game.Tools;using Game.Common;using Game.Net;using Unity.Collections;using Unity.Entities;
namespace RoadStyleIntoKorea {
 // Match native Elevation preservation, before GenerateNodes/GroundHeight modify a new network.
 public partial class ParallelElevationSystem:GameSystemBase {
  EntityQuery query;
  protected override void OnCreate(){base.OnCreate();query=GetEntityQuery(new EntityQueryDesc{All=new[]{ComponentType.ReadOnly<ParallelLaneMember>(),ComponentType.ReadOnly<Edge>(),ComponentType.ReadOnly<Created>()},None=new[]{ComponentType.ReadOnly<Temp>(),ComponentType.ReadOnly<Deleted>(),ComponentType.ReadOnly<Owner>()}});RequireForUpdate(query);}
  protected override void OnUpdate(){Dependency.Complete();using(var entities=query.ToEntityArray(Allocator.Temp))foreach(var entity in entities){var edge=EntityManager.GetComponentData<Edge>(entity);if(!Valid(edge.m_Start)||!Valid(edge.m_End)||!OwnGroup(entity))continue;
   Lock(entity);
   if(Exclusive(edge.m_Start,entity))Lock(edge.m_Start);
   if(Exclusive(edge.m_End,entity))Lock(edge.m_End);
   TestTrace.Event("PARALLEL_HEIGHT_LOCK","edge="+entity);}}
  // A clone can retain a buffer pointing into the original group. Never lock its neighbours.
  bool OwnGroup(Entity e){
   var group=EntityManager.GetBuffer<ParallelLaneMember>(e,true);
   if(group.Length>64)return false;
   foreach(var item in group)if(item.Value==e)return true;
   return false;
  }
  bool Exclusive(Entity node,Entity edge){
   bool own=false,other=false;
   if(EntityManager.HasBuffer<ConnectedEdge>(node))foreach(var item in EntityManager.GetBuffer<ConnectedEdge>(node,true)){
    if(item.m_Edge==edge)own=true;else other=true;
   }
   return ParallelSafety.Exclusive(EntityManager.HasComponent<Created>(node),own,other);
  }
  bool Valid(Entity e)=>EntityManager.Exists(e)&&EntityManager.HasComponent<Node>(e)&&!EntityManager.HasComponent<Temp>(e)&&!EntityManager.HasComponent<Deleted>(e)&&!EntityManager.HasComponent<Owner>(e);
  void Lock(Entity e){if(!EntityManager.HasComponent<Elevation>(e))EntityManager.AddComponentData(e,default(Elevation));}
 }
}
