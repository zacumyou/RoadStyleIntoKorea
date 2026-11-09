using Game;
using Game.Common;
using Game.Areas;
using Unity.Collections;
using Unity.Entities;
namespace RoadStyleIntoKorea {
 // Run before vanilla traverses deleted road sub-elements. This also repairs
 // null/stale area references loaded from a save made by an older version.
 public partial class FillAreaReferenceGuard:GameSystemBase {
  EntityQuery roads,nodes;
  protected override void OnCreate(){base.OnCreate();roads=Query(ComponentType.ReadOnly<Game.Net.Edge>());nodes=Query(ComponentType.ReadOnly<Game.Net.Node>());}
  EntityQuery Query(ComponentType kind)=>GetEntityQuery(new EntityQueryDesc{
   All=new[]{kind,ComponentType.ReadWrite<SubArea>()},
   Any=new[]{ComponentType.ReadOnly<Updated>(),ComponentType.ReadOnly<Deleted>(),ComponentType.ReadOnly<Created>()},
   None=new[]{ComponentType.ReadOnly<Game.Tools.Temp>()}});
  protected override void OnUpdate(){
   if(roads.IsEmptyIgnoreFilter&&nodes.IsEmptyIgnoreFilter)return;
   EntityManager.CompleteAllTrackedJobs();Clean(roads);Clean(nodes);
  }
  void Clean(EntityQuery query){using(var owners=query.ToEntityArray(Allocator.Temp))foreach(var owner in owners){
   var areas=EntityManager.GetBuffer<SubArea>(owner);int removed=0;
   for(int i=areas.Length-1;i>=0;i--){var area=areas[i].m_Area;
    if(!EntityManager.Exists(area)||!EntityManager.HasComponent<Area>(area)||EntityManager.HasComponent<GeneratedPaint>(area)){areas.RemoveAt(i);removed++;}
   }
   if(removed>0)TestTrace.Event("FILL_AREA_REFS_REPAIRED",$"owner={owner} removed={removed} deleting={EntityManager.HasComponent<Deleted>(owner)}");
  }}
 }
}
