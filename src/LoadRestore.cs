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
  Mod.CurveResults?.BeginRestoreReads();ResetLoadProgress();loadRestorePending=true;nextLoadAssetCheck=0;
 }}
 // Query only saved selections; untouched roads need no restore work.
 Entity[] LoadOwners(EntityQuery query){
  using(query)using(var snapshot=query.ToEntityArray(Allocator.Temp))return snapshot.ToArray();
 }
 IEnumerable<int> CollectSavedRoads(HashSet<Entity> result){
  Entity[] edges;
  using(TestTrace.Measure("LoadRestore.SavedRoadQuery"))edges=LoadOwners(EntityManager.CreateEntityQuery(new EntityQueryDesc{
   All=new[]{ComponentType.ReadOnly<Edge>(),ComponentType.ReadOnly<Game.Net.Road>(),ComponentType.ReadOnly<PrefabRef>()},
   Any=new[]{ComponentType.ReadOnly<CurbChoice>(),ComponentType.ReadOnly<GutterChoice>(),ComponentType.ReadOnly<ManualDecalChoice>(),ComponentType.ReadOnly<ApproachChoice>(),ComponentType.ReadOnly<CenterChoice>(),ComponentType.ReadOnly<UTurnChoice>(),ComponentType.ReadOnly<EdgeChoice>(),ComponentType.ReadOnly<CrosswalkChoice>(),ComponentType.ReadOnly<PavingChoice>(),ComponentType.ReadOnly<SideRoadChoice>(),ComponentType.ReadOnly<NodeSideRoadChoice>()},
   None=new[]{ComponentType.ReadOnly<Deleted>(),ComponentType.ReadOnly<Temp>()}}));
  for(int i=0;i<edges.Length;i++){
   result.Add(edges[i]);
   if((i&63)==63)yield return 0;
  }
  var nodes=LoadOwners(EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CrossingDistanceChoice>(),ComponentType.ReadOnly<ConnectedEdge>()));
  for(int i=0;i<nodes.Length;i++){
   var node=nodes[i];
   if(Live(node)&&EntityManager.HasBuffer<ConnectedEdge>(node))foreach(var edge in EntityManager.GetBuffer<ConnectedEdge>(node,true))result.Add(edge.m_Edge);
   if((i&31)==31)yield return 0;
  }
 }
 void BeginScheduledRestore(){using(TestTrace.Measure("LoadRestore.BeginScheduledRestore")){
  if(!loadRestorePending||restoreRequested||!S.Enabled)return;
  try{
   if(loadPreparation==null)loadPreparation=new FrameSteps(PrepareLoadSteps().GetEnumerator());
   var watch=System.Diagnostics.Stopwatch.StartNew();
   bool loading=LoadingThroughput;
   bool more=loadPreparation.Advance(()=>watch.Elapsed.TotalMilliseconds<LoadBudgetPolicy.PreparationBudget(loading),steps=>{
    using(TestTrace.Measure("LoadRestore.PreparationStep"))return steps.MoveNext();
   },loading?256:64);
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
  // Warm only styles requested by this save. On-demand lookup still handles later edits.
  using(TestTrace.Measure("LoadRestore.SyncWait"))EntityManager.CompleteAllTrackedJobs();
  active=false;completed=failed=unsupportedArrows=0;
  yield return 0;
   foreach(var step in RestoreSelectionSteps())yield return step;
   var saved=new HashSet<Entity>();
   foreach(var step in CollectSavedRoads(saved))yield return step;
   yield return 0;
   var warmed=new HashSet<int>();
   int visited=0;foreach(var edge in saved){
    if((++visited&15)==0)yield return 0;
    if(!IsRoad(edge))continue;
    bool paving=EntityManager.HasBuffer<PavingChoice>(edge);
    if(S.Paving&&paving){
     foreach(var choice in EntityManager.GetBuffer<PavingChoice>(edge,true))
      if(choice.Style>0&&choice.Style<=PavingPolicy.StyleCount&&warmed.Add(choice.Style))PreparePavingFingerprint(choice.Style);
    }
    var ends=EntityManager.GetComponentData<Game.Net.Edge>(edge);
    bool sideRoad=EntityManager.HasBuffer<SideRoadChoice>(edge);
    bool nodeSideRoad=EntityManager.HasBuffer<NodeSideRoadChoice>(edge);
    if(nodeSideRoad)pavingActive=true;
    SavedRoadLoad.Masks(
     EntityManager.HasBuffer<CurbChoice>(edge)||EntityManager.HasBuffer<GutterChoice>(edge),
     EntityManager.HasBuffer<ManualDecalChoice>(edge),
     EntityManager.HasComponent<ApproachChoice>(edge)&&EntityManager.GetComponentData<ApproachChoice>(edge).Enabled,
     EntityManager.HasComponent<CenterChoice>(edge)||EntityManager.HasComponent<UTurnChoice>(edge),
     EntityManager.HasComponent<EdgeChoice>(edge),
     EntityManager.HasComponent<CrosswalkChoice>(edge)||EntityManager.HasComponent<CrossingDistanceChoice>(ends.m_Start)||EntityManager.HasComponent<CrossingDistanceChoice>(ends.m_End),
     paving,sideRoad,sideRoad&&EntityManager.GetBuffer<SideRoadChoice>(edge,true).Length>0,nodeSideRoad,
     out int roadMask,out int nodeMask);
    if(roadMask!=0)DeferLoad(edge,roadMask);
    if(nodeMask!=0){DeferLoad(ends.m_Start,nodeMask);DeferLoad(ends.m_End,nodeMask);}
   }
   yield return 0;
   var fingerprintWait=System.Diagnostics.Stopwatch.StartNew();
   while(PavingFingerprintsPending()&&fingerprintWait.Elapsed.TotalSeconds<2)yield return -1;
   TestTrace.Event("PAVING_CACHE",$"fingerprint preparation waitMs={fingerprintWait.Elapsed.TotalMilliseconds:F3} pending={PavingFingerprintsPending()}");
   using(TestTrace.Measure("LoadRestore.StageOwners")){total=deferredLoad.Count;StageLoadWork();}
 }
 IEnumerable<int> RestoreSelectionSteps(){
  var owners=LoadOwners(EntityManager.CreateEntityQuery(ComponentType.ReadOnly<RemovedPaintChoice>()));
  for(int n=0;n<owners.Length;n++){
   var owner=owners[n];
   for(int start=0;Live(owner)&&EntityManager.HasBuffer<RemovedPaintChoice>(owner);start+=64){
    // Reacquire the buffer after every yield, including legacy migrations.
    var choices=EntityManager.GetBuffer<RemovedPaintChoice>(owner);
    int end=System.Math.Min(start+64,choices.Length);
    for(int i=start;i<end;i++){
     var choice=choices[i];if(choice.NameKey!=0||choice.Prefab==Entity.Null)continue;
     choice.NameKey=RemovedPaintChoice.Key(assets.Name(choice.Prefab));choices[i]=choice;
    }
    if(end==choices.Length)break;
    yield return 0;
   }
   if((n&15)==15)yield return 0;
  }
  using(TestTrace.Measure("LoadRestore.GuideSelections"))owners=LoadOwners(EntityManager.CreateEntityQuery(ComponentType.ReadOnly<GuideChoice>(),ComponentType.ReadOnly<Node>()));
  for(int i=0;i<owners.Length;i++){
   var node=owners[i];
   if(Live(node)&&EntityManager.HasBuffer<GuideChoice>(node)&&EntityManager.GetBuffer<GuideChoice>(node,true).Length>0){guideDirty.Add(node);targetedActive=true;}
   if((i&31)==31)yield return 0;
  }
  using(TestTrace.Measure("LoadRestore.DrawnSelections"))owners=LoadOwners(EntityManager.CreateEntityQuery(ComponentType.ReadOnly<DrawnLineChoice>()));
  for(int i=0;i<owners.Length;i++){
   if(!fillGroupIndexReady)RefreshFillOwner(owners[i]);
   if(LineOwner(owners[i])&&EntityManager.HasBuffer<DrawnLineChoice>(owners[i]))manualDirty.Add(owners[i]);
   if((i&31)==31)yield return 0;
  }
  fillGroupIndexReady=true;
  owners=LoadOwners(EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Node>(),ComponentType.ReadOnly<ManualDecalChoice>()));
  for(int i=0;i<owners.Length;i++){
   if(Live(owners[i])&&EntityManager.HasBuffer<ManualDecalChoice>(owners[i]))DeferLoad(owners[i],64);
   if((i&31)==31)yield return 0;
  }
 }
 bool PaintStillCreated(Entity owner){
  return HasCreatedPaint(records,owner)||HasCreatedPaint(approachRecords,owner)||HasCreatedPaint(approachStopRecords,owner);
 }
 bool HasCreatedPaint(Dictionary<Entity,Record> map,Entity owner){
  if(!map.TryGetValue(owner,out var r))return false;
  bool blocked=PaintReadiness.Pending(EntityManager,r.Paint,ref r.RegistrationHint,false,out int probes);
  CountReadiness(probes,blocked);
  return blocked;
 }
}}
