using Game;using Game.Tools;using Game.Common;using Game.Net;using Unity.Collections;using Unity.Entities;
namespace RoadStyleIntoKorea {
 // Match native Elevation preservation, before GenerateNodes/GroundHeight modify a new network.
 public partial class ParallelElevationSystem:GameSystemBase {
  EntityQuery query;
  protected override void OnCreate(){base.OnCreate();query=GetEntityQuery(new EntityQueryDesc{All=new[]{ComponentType.ReadOnly<ParallelLaneMember>(),ComponentType.ReadOnly<Edge>(),ComponentType.ReadOnly<Created>()},None=new[]{ComponentType.ReadOnly<Temp>(),ComponentType.ReadOnly<Deleted>(),ComponentType.ReadOnly<Owner>()}});RequireForUpdate(query);}
  protected override void OnUpdate(){Dependency.Complete();using(var entities=query.ToEntityArray(Allocator.Temp))foreach(var entity in entities){var edge=EntityManager.GetComponentData<Edge>(entity);if(!Valid(edge.m_Start)||!Valid(edge.m_End))continue;Lock(entity);Lock(edge.m_Start);Lock(edge.m_End);TestTrace.Event("PARALLEL_HEIGHT_LOCK","edge="+entity);}}
  bool Valid(Entity e)=>EntityManager.Exists(e)&&EntityManager.HasComponent<Node>(e)&&!EntityManager.HasComponent<Temp>(e)&&!EntityManager.HasComponent<Deleted>(e)&&!EntityManager.HasComponent<Owner>(e);
  void Lock(Entity e){if(!EntityManager.HasComponent<Elevation>(e))EntityManager.AddComponentData(e,default(Elevation));}
 }
}
