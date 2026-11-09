using System;
using System.Collections.Generic;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 bool loadRestorePending;
 float nextLoadAssetCheck;
 FrameSteps loadPreparation;
 void CancelLoadRestore(){loadPreparation?.Dispose();loadPreparation=null;loadRestorePending=false;CancelProgressiveLoad();}

 void RestoreBeforeWorldReady(){using(TestTrace.Measure("LoadRestore.RestoreBeforeWorldReady")){
  ResetLoadProgress();loadRestorePending=true;nextLoadAssetCheck=0;
 }}
 // Query only saved selections; untouched roads need no restore work.
 HashSet<Entity> SavedLoadRoads(){
  var result=new HashSet<Entity>();
  using(var selected=EntityManager.CreateEntityQuery(new EntityQueryDesc{
   All=new[]{ComponentType.ReadOnly<Edge>(),ComponentType.ReadOnly<Game.Net.Road>(),ComponentType.ReadOnly<PrefabRef>()},
   Any=new[]{ComponentType.ReadOnly<CurbChoice>(),ComponentType.ReadOnly<GutterChoice>(),ComponentType.ReadOnly<ManualDecalChoice>(),ComponentType.ReadOnly<ApproachChoice>(),ComponentType.ReadOnly<CenterChoice>(),ComponentType.ReadOnly<UTurnChoice>(),ComponentType.ReadOnly<EdgeChoice>(),ComponentType.ReadOnly<CrosswalkChoice>(),ComponentType.ReadOnly<PavingChoice>(),ComponentType.ReadOnly<SideRoadChoice>()},
   None=new[]{ComponentType.ReadOnly<Deleted>(),ComponentType.ReadOnly<Temp>()}}))
  using(var list=selected.ToEntityArray(Allocator.Temp))foreach(var edge in list)result.Add(edge);
  // A crossing-distance choice lives on the junction, not its adjacent edges.
  using(var nodes=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CrossingDistanceChoice>(),ComponentType.ReadOnly<ConnectedEdge>()))
  using(var list=nodes.ToEntityArray(Allocator.Temp))foreach(var node in list)if(Live(node))foreach(var edge in EntityManager.GetBuffer<ConnectedEdge>(node,true))result.Add(edge.m_Edge);
  return result;
 }
 void BeginScheduledRestore(){using(TestTrace.Measure("LoadRestore.BeginScheduledRestore")){
  if(!loadRestorePending||restoreRequested||!S.Enabled)return;
  try{
   if(loadPreparation==null)loadPreparation=new FrameSteps(PrepareLoadSteps().GetEnumerator());
   var watch=System.Diagnostics.Stopwatch.StartNew();
   bool more=loadPreparation.Advance(()=>watch.Elapsed.TotalMilliseconds<2,steps=>{
    using(TestTrace.Measure("LoadRestore.PreparationStep"))return steps.MoveNext();
   },64);
   if(!more){loadPreparation=null;loadRestorePending=false;TestTrace.Event("LOAD_PREPARE","complete");}
  }catch(Exception error){TestTrace.Event("ERROR","LoadRestore.cs "+error);CancelLoadRestore();}
 }}
 IEnumerable<int> PrepareLoadSteps(){
  TestTrace.Event("LOAD_PREPARE","start");
  if(assets.Named.Count==0){
   using(var catalog=assets.RefreshSteps(EntityManager,World.GetExistingSystemManaged<PrefabSystem>()).GetEnumerator()){
    while(true){bool more;using(TestTrace.Measure("LoadRestore.AssetCatalogStep"))more=catalog.MoveNext();if(!more)break;yield return 0;}
   }
  }
  while(true){
   if(UnityEngine.Time.realtimeSinceStartup<nextLoadAssetCheck){yield return -1;continue;}
   bool available;using(TestTrace.Measure("LoadRestore.AssetReady"))available=assets.Named.Count>0&&assets.Missing(EntityManager,S).Count==0;
   if(available)break;
   nextLoadAssetCheck=UnityEngine.Time.realtimeSinceStartup+2;
   while(UnityEngine.Time.realtimeSinceStartup<nextLoadAssetCheck)yield return -1;
   using(var catalog=assets.RefreshSteps(EntityManager,World.GetExistingSystemManaged<PrefabSystem>()).GetEnumerator()){
    while(true){bool more;using(TestTrace.Measure("LoadRestore.AssetCatalogStep"))more=catalog.MoveNext();if(!more)break;yield return 0;}
   }
  }
  // Start content hashing before selection restoration; do not block Unity on IO.
  if(S.Paving)for(int style=1;style<=PavingPolicy.StyleCount;style++){PreparePavingFingerprint(style);yield return 0;}
  using(TestTrace.Measure("LoadRestore.SyncWait"))EntityManager.CompleteAllTrackedJobs();
  active=false;completed=failed=unsupportedArrows=0;
  yield return 0;
   using(TestTrace.Measure("LoadRestore.GuideSelections"))RestoreGuideSelections();yield return 0;
   using(TestTrace.Measure("LoadRestore.DrawnSelections"))RestoreDrawnLines();yield return 0;
   using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Node>(),ComponentType.ReadOnly<ManualDecalChoice>()))using(var nodes=q.ToEntityArray(Allocator.Temp))foreach(var node in nodes)if(Live(node))DeferLoad(node,64);
   // Persisted choices only; every visual is rebuilt by the distance-priority queue.
   HashSet<Entity> saved;using(TestTrace.Measure("LoadRestore.SavedRoadQuery"))saved=SavedLoadRoads();yield return 0;
   int visited=0;foreach(var edge in saved){
    if((++visited&15)==0)yield return 0;
    if(!IsRoad(edge))continue;
    var ends=EntityManager.GetComponentData<Game.Net.Edge>(edge);
    // Node gutters/curbs are derived from adjacent saved edge choices.
    // Restore the same owner set as EnqueueCurb; the bitmask queue deduplicates shared nodes.
    if((EntityManager.HasBuffer<CurbChoice>(edge)||EntityManager.HasBuffer<GutterChoice>(edge))){DeferLoad(edge,128);DeferLoad(ends.m_Start,128);DeferLoad(ends.m_End,128);}
    if(EntityManager.HasBuffer<ManualDecalChoice>(edge))DeferLoad(edge,64);
    if(EntityManager.HasComponent<ApproachChoice>(edge)&&EntityManager.GetComponentData<ApproachChoice>(edge).Enabled)DeferLoad(edge,16);
    if(EntityManager.HasComponent<CenterChoice>(edge)||EntityManager.HasComponent<UTurnChoice>(edge)){DeferLoad(edge,1);DeferLoad(ends.m_Start,1);DeferLoad(ends.m_End,1);}
    if(EntityManager.HasComponent<EdgeChoice>(edge)){DeferLoad(edge,2);DeferLoad(ends.m_Start,2);DeferLoad(ends.m_End,2);}
    if(EntityManager.HasComponent<CrosswalkChoice>(edge)||EntityManager.HasComponent<CrossingDistanceChoice>(ends.m_Start)||EntityManager.HasComponent<CrossingDistanceChoice>(ends.m_End)){DeferLoad(edge,4);DeferLoad(ends.m_Start,4);DeferLoad(ends.m_End,4);}
    if(EntityManager.HasBuffer<PavingChoice>(edge)||EntityManager.HasBuffer<SideRoadChoice>(edge)){DeferLoad(edge,8);DeferLoad(ends.m_Start,8);DeferLoad(ends.m_End,8);}
    if(EntityManager.HasBuffer<SideRoadChoice>(edge)){DeferLoad(edge,2);DeferLoad(edge,128);}
   }
   yield return 0;
   var fingerprintWait=System.Diagnostics.Stopwatch.StartNew();
   while(PavingFingerprintsPending()&&fingerprintWait.Elapsed.TotalSeconds<2)yield return -1;
   TestTrace.Event("PAVING_CACHE",$"fingerprint preparation waitMs={fingerprintWait.Elapsed.TotalMilliseconds:F3} pending={PavingFingerprintsPending()}");
   using(TestTrace.Measure("LoadRestore.StageOwners")){total=deferredLoad.Count;StageLoadWork();}
 }
 bool PaintStillCreated(Entity owner){
  foreach(var map in new[]{records,approachRecords,approachStopRecords})if(map.TryGetValue(owner,out var record))
   foreach(var entity in record.Paint)if(EntityManager.Exists(entity)&&EntityManager.HasComponent<Game.Common.Created>(entity))return true;
  return false;
 }
}}
