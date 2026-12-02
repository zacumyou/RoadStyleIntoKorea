using System.Collections.Generic;
using Game;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Game.Rendering;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
namespace RoadStyleIntoKorea {
 public partial class SideRoadRetirementSystem:GameSystemBase {
  protected override void OnUpdate(){World.GetExistingSystemManaged<StyleSystem>()?.CollectRetiredSideRoadCuts();}
 }
 public partial class StyleSystem {
  readonly List<NativeSideRoadCut> retiredSideRoadCuts=new List<NativeSideRoadCut>();
  readonly HashSet<Entity> unreferencedCutEntities=new HashSet<Entity>();
  EntityQuery cutCompositionReferences;
  float nextCutRetirementCheck;
  internal void CollectRetiredSideRoadCuts(){
   if(saving||retiredSideRoadCuts.Count==0||UnityEngine.Time.realtimeSinceStartup<nextCutRetirementCheck)return;
   nextCutRetirementCheck=UnityEngine.Time.realtimeSinceStartup+.5f;
   var manager=World.GetExistingSystemManaged<BatchManagerSystem>();if(manager==null)return;
   using(TestTrace.Measure("SideRoadCut.Retirement")){
    using(TestTrace.Measure("SideRoadCut.RetirementSync"))EntityManager.CompleteAllTrackedJobs();
    var watch=System.Diagnostics.Stopwatch.StartNew();unreferencedCutEntities.Clear();
    // Candidates are small compared with the city. Erase every live reference in one
    // synchronized census. A partial census cannot prove an alias is safe to free.
    foreach(var cut in retiredSideRoadCuts)foreach(var entity in cut.Owned)unreferencedCutEntities.Add(entity);
    var batches=manager.GetManagedBatches();int count=batches.BatchCount;
    for(int i=0;i<count&&unreferencedCutEntities.Count!=0;i++){
     if(batches.GetBatch(i) is CustomBatch batch){unreferencedCutEntities.Remove(batch.sourceMeshEntity);unreferencedCutEntities.Remove(batch.sharedMeshEntity);}
    }
    if(unreferencedCutEntities.Count!=0){
     if(cutCompositionReferences==default)cutCompositionReferences=GetEntityQuery(ComponentType.ReadOnly<Composition>());
     var type=GetComponentTypeHandle<Composition>(true);
     using(var chunks=cutCompositionReferences.ToArchetypeChunkArray(Allocator.Temp)){
      foreach(var chunk in chunks){
       var compositions=chunk.GetNativeArray(ref type);
       foreach(var c in compositions){unreferencedCutEntities.Remove(c.m_Edge);unreferencedCutEntities.Remove(c.m_StartNode);unreferencedCutEntities.Remove(c.m_EndNode);}
       if(unreferencedCutEntities.Count==0)break;
      }
     }
    }
    double censusMs=watch.Elapsed.TotalMilliseconds;
    int freed=0,held=0;
    for(int i=retiredSideRoadCuts.Count-1;i>=0;i--){
     var cut=retiredSideRoadCuts[i];bool referenced=false;
     foreach(var e in cut.Owned)if(!unreferencedCutEntities.Contains(e)){referenced=true;break;}
     if(referenced){held++;continue;}
     // Only retire after a complete reference census, never after a timeout.
     foreach(var e in cut.Owned)if(EntityManager.Exists(e)){
      EntityManager.RemoveComponent<PrefabData>(e);
      if(!EntityManager.HasComponent<Temp>(e))EntityManager.AddComponent<Temp>(e);
      if(!EntityManager.HasComponent<Deleted>(e))EntityManager.AddComponent<Deleted>(e);
     }
     retiredSideRoadCuts.RemoveAt(i);freed++;
     TestTrace.Event("CUT_RETIRE_RELEASED",$"composition={cut.Composition} mesh={cut.Mesh} entities={cut.Owned.Count} batchesChecked={count}");
     if(freed>=4||watch.Elapsed.TotalMilliseconds-censusMs>2)break;
    }
    if(freed==0)nextCutRetirementCheck=UnityEngine.Time.realtimeSinceStartup+2;
    if(freed>0||held>0)TestTrace.Event("CUT_RETIRE_SCAN",$"freed={freed} held={held} pending={retiredSideRoadCuts.Count} batches={count} ms={watch.Elapsed.TotalMilliseconds:F3}");
   }
  }
 }
}
