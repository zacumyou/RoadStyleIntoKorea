using System.Collections.Generic;
using Game.Common;
using Game.Net;
using PrefabRef=Game.Prefabs.PrefabRef;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Colossal.Mathematics;
namespace RoadStyleIntoKorea { public partial class StyleSystem {
 struct RoadShape {
  internal Edge Ends;internal Bezier4x3 Curve;internal Entity Prefab;
 }
 bool sizedKnownRoads;
 Dictionary<Entity,RoadShape> knownRoads=new Dictionary<Entity,RoadShape>();
 void ReserveRoadIndex(int count){
  if(count<64||knownRoads.Count!=0||sizedKnownRoads)return;
  sizedKnownRoads=true;
  knownRoads=new Dictionary<Entity,RoadShape>(count+count/2);
 }
 RoadShape ReadShape(Entity road)=>new RoadShape{Ends=EntityManager.GetComponentData<Edge>(road),Curve=CurveOf(road),Prefab=Prefab(road)};
 sealed class ReplacedStyle {
  internal NodeSideRoadChoice[] Corners;internal RemovedPaintChoice[] Removed;
  internal CenterPathChoice[] CenterPaths;internal CenterChoice? Center;internal EdgeChoice? Edge;internal CrosswalkChoice? Crosswalk;
  internal ApproachChoice? Approach;internal UTurnChoice? UTurn;
  internal DrawnLineChoice[] Drawn;internal PavingChoice[] Paving;internal ManualDecalChoice[] Manual;internal CurbChoice[] Curb;internal GutterChoice[] Gutter;internal SideRoadChoice[] SideRoad;
 }
 readonly RoadWaitQueue<KeyValuePair<Entity,float>> newRoadStyles=new RoadWaitQueue<KeyValuePair<Entity,float>>();
 // Keep a single live due time per road. Queue entries invalidated by an
 // edit are discarded lazily without searching the entire FIFO.
 Dictionary<Entity,float> autoDue=new Dictionary<Entity,float>();
 readonly struct LaneRetry {
  internal readonly KeyValuePair<Entity,float> Request;
  internal readonly float After;
  internal LaneRetry(KeyValuePair<Entity,float> request,float after){Request=request;After=after;}
 }
 readonly RoadWaitQueue<LaneRetry> lateLanes=new RoadWaitQueue<LaneRetry>();
 bool autoActive;
 int largestAutoBatch;
 void ReserveAutoRoads(int count){
  if(count<=largestAutoBatch||autoDue.Count!=0)return;
  // Pre-size a cold queue once. Retain it across reloads; avoid repeatedly
  // replacing a dictionary if the number of waiting roads grows slowly.
  if(largestAutoBatch==0&&count>=64)autoDue=new Dictionary<Entity,float>(count);
  newRoadStyles.Reserve(count);largestAutoBatch=count;
 }
 void ClearAutoRoads(){
  newRoadStyles.Clear();lateLanes.Clear();autoDue.Clear();newRoadAssetsAt=0;autoActive=false;
  lostRoads.CancelAuto();
 }
 void QueueAutoRoad(Entity road,float due){
  if(autoDue.ContainsKey(road)||!StyleRoad(road)||HasRoadStyleChoice(road))return;
  autoActive=true;autoDue.Add(road,due);if(autoDue.Count>largestAutoBatch)largestAutoBatch=autoDue.Count;newRoadStyles.Enqueue(new KeyValuePair<Entity,float>(road,due));
 }
 void PrepareRoadsForSave(){
  // Observe a second edit before draining a map whose target it deleted.
  if(ready&&newRoadBaseline&&!cityLoading&&!loadRestorePending&&S!=null&&S.Enabled&&!restoring&&!restoreRequested
     &&(!dirty.IsEmptyIgnoreFilter||!deletedOwners.IsEmptyIgnoreFilter))CollectNewRoadStyles();
  DrainMapped(true);SavePendingRoads();
 }
 EntityQuery createdRoads;bool newRoadBaseline;float newRoadAssetsAt;
 void CreateNewRoadQuery(){createdRoads=GetEntityQuery(new EntityQueryDesc{All=new[]{ComponentType.ReadOnly<Edge>(),ComponentType.ReadOnly<Game.Net.Road>(),ComponentType.ReadOnly<Created>()},None=new[]{ComponentType.ReadOnly<Temp>(),ComponentType.ReadOnly<Deleted>()}});}
 void ClearNewRoadStyles(){mappedFillGroups.Clear();knownRoads.Clear();mapWork.Clear();awaitingMap.Clear();lostRoads.Clear();foundRoads.Clear();ClearAutoRoads();newRoadBaseline=false;}
 T[] ChoiceBuffer<T>(Entity road) where T:unmanaged,IBufferElementData {
  if(!EntityManager.HasBuffer<T>(road))return null;
  var source=EntityManager.GetBuffer<T>(road,true);var result=new T[source.Length];for(int i=0;i<result.Length;i++)result[i]=source[i];return result;
 }
 ReplacedStyle SnapshotRoad(Entity road,Bezier4x3 curve){
  if(!HasRoadStyleChoice(road))return null;
  return new ReplacedStyle{Corners=ChoiceBuffer<NodeSideRoadChoice>(road),Removed=ChoiceBuffer<RemovedPaintChoice>(road),
   CenterPaths=ChoiceBuffer<CenterPathChoice>(road),Center=EntityManager.HasComponent<CenterChoice>(road)?EntityManager.GetComponentData<CenterChoice>(road):(CenterChoice?)null,
   Edge=EntityManager.HasComponent<EdgeChoice>(road)?EntityManager.GetComponentData<EdgeChoice>(road):(EdgeChoice?)null,
   Crosswalk=EntityManager.HasComponent<CrosswalkChoice>(road)?EntityManager.GetComponentData<CrosswalkChoice>(road):(CrosswalkChoice?)null,
   Approach=EntityManager.HasComponent<ApproachChoice>(road)?EntityManager.GetComponentData<ApproachChoice>(road):(ApproachChoice?)null,
   UTurn=EntityManager.HasComponent<UTurnChoice>(road)?EntityManager.GetComponentData<UTurnChoice>(road):(UTurnChoice?)null,
   Drawn=SnapshotDrawnLines(road,curve),Paving=ChoiceBuffer<PavingChoice>(road),Manual=ChoiceBuffer<ManualDecalChoice>(road),Curb=ChoiceBuffer<CurbChoice>(road),Gutter=ChoiceBuffer<GutterChoice>(road),SideRoad=ChoiceBuffer<SideRoadChoice>(road)};
 }
 bool HasRoadStyleChoice(Entity road)=>choiceOwners.MatchesIgnoreFilter(road);
 void CollectNewRoadStyles(){using(TestTrace.Measure("NewRoadStyles.CollectNewRoadStyles")){{
  if(autoActive&&(!S.Enabled||!S.AutoStyleNewRoads||restoring||restoreRequested))ClearAutoRoads();
  if(!newRoadBaseline){
   using(var list=roads.ToEntityArray(Allocator.Temp)){
    // Preserve natural growth and spare capacity on existing maps.
    if(list.Length!=0)sizedKnownRoads=true;
    foreach(var road in list)if(EntityManager.HasComponent<Curve>(road))knownRoads[road]=ReadShape(road);
   }
   newRoadBaseline=true;LoadPendingRoads(UnityEngine.Time.realtimeSinceStartup);return;
  }
  float now=UnityEngine.Time.realtimeSinceStartup;
  ExpireChanges(now);
  bool changed=false;
  using(var deleted=deletedOwners.ToEntityArray(Allocator.Temp))foreach(var road in deleted){
   if(!knownRoads.TryGetValue(road,out var old))continue;
   knownRoads.Remove(road);RememberLoss(road,old,now);changed=true;
  }
  using(var updates=dirty.ToEntityArray(Allocator.Temp)){
   // Dirty includes moved/edited roads. Size only for a confirmed creation burst.
   if(updates.Length>=64&&!foundRoads.Sized&&!createdRoads.IsEmptyIgnoreFilter){
    int count=math.min(updates.Length,createdRoads.CalculateEntityCount());
    ReserveRoadIndex(count);foundRoads.ReserveFirstBatch(count);
   }
   foreach(var road in updates){
    if(!Live(road)||!EntityManager.HasComponent<Curve>(road))continue;
    bool known=knownRoads.TryGetValue(road,out var old);
    var shape=ReadShape(road);knownRoads[road]=shape;
    if(known){
     bool same=old.Ends.m_Start==shape.Ends.m_Start&&old.Ends.m_End==shape.Ends.m_End;
     bool swapped=old.Ends.m_Start==shape.Ends.m_End&&old.Ends.m_End==shape.Ends.m_Start;
     if(same||swapped){
      bool moved=!Geometry.SameCurve(old.Curve,shape.Curve);
      if((swapped||old.Prefab!=shape.Prefab||moved)&&foundRoads.TryGetValue(road,out var fresh)){
       fresh.Refresh(shape);foundRoads.Touch(fresh);changed=true;
      }
      if(same&&moved&&old.Prefab==shape.Prefab&&S.Enabled&&!restoring&&!restoreRequested)ReshapeLines(road,old,shape);
      continue;
     }
    }
    if(known)RememberLoss(road,old,now);
    else if(EntityManager.HasBuffer<DrawnLineChoice>(road))RefreshFillOwner(road);
    foundRoads.Add(new RoadChange(road,shape,now));changed=true;
   }
  }
  if(!S.Enabled||restoring||restoreRequested){
   if(changed||mapWork.Count>0){lostRoads.Clear();foundRoads.Clear();mapWork.Clear();awaitingMap.Clear();}
   return;
  }
  if(changed)MatchChanges();
  DrainMapped(localStyleCommands.Count>0||dragStyleCommands.Count>0||defaultsReplacing);
  if(!changed)return;
  if(!S.AutoStyleNewRoads||createdRoads.IsEmptyIgnoreFilter)return;
  using(var list=createdRoads.ToEntityArray(Allocator.Temp)){
   if(list.Length>=64)ReserveAutoRoads(list.Length);
   foreach(var road in list){
    if(foundRoads.TryGetValue(road,out var fresh)&&!fresh.PendingDefault){fresh.PendingDefault=true;QueueAutoRoad(road,now+.5f);}
   }
  }
 }}}
 bool WaitingForNativeEdge(Entity road){
  for(int i=0;i<nativeCrossingWaiting.Count;i++)if(nativeCrossingWaiting[i].Edge==road)return true;
  return false;
 }
 bool TickNewRoadStyles(){using(TestTrace.Measure("NewRoadStyles.TickNewRoadStyles")){
  if(newRoadStyles.Count==0&&lateLanes.Count==0)return false;
  if(!S.AutoStyleNewRoads||!S.Enabled||restoring||restoreRequested){ClearAutoRoads();return false;}
  if(autoDue.Count==0){newRoadStyles.Clear();lateLanes.Clear();return false;}
  if(loadRestorePending||defaultsReplacing||localStyleCommands.Count>0||dragStyleCommands.Count>0)return false;
  float now=UnityEngine.Time.realtimeSinceStartup;
  if(now<newRoadAssetsAt)return false;
  // Retry at most one expired lane wait per tick, outside the ready FIFO.
  if(lateLanes.Count>0&&now>=lateLanes.Peek().After){
   var retry=lateLanes.Dequeue().Request;
   if(autoDue.TryGetValue(retry.Key,out var current)&&current==retry.Value)newRoadStyles.Enqueue(retry);
  }
  // Skip cancelled entries in bounded batches. Never start two commands in one tick.
  for(int i=0;i<32&&newRoadStyles.Count>0;i++){
   var next=newRoadStyles.Peek();var road=next.Key;
   if(!autoDue.TryGetValue(road,out var due)||due!=next.Value){newRoadStyles.Dequeue();continue;}
   if(now<due)return false;
   if(!StyleRoad(road)){autoDue.Remove(road);newRoadStyles.Dequeue();continue;}
   if(awaitingMap.ContainsKey(road)||pending.Contains(road)||AwaitingTopology(road)||WaitingForNativeEdge(road)){
    newRoadStyles.Dequeue();newRoadStyles.Enqueue(next);return false;
   }
   if(!EntityManager.HasBuffer<SubLane>(road)||EntityManager.GetBuffer<SubLane>(road,true).Length==0){
    newRoadStyles.Dequeue();
    if(HasRoadStyleChoice(road)){autoDue.Remove(road);return false;}
    if(now-due<5)newRoadStyles.Enqueue(next);
    else {
     if(lateLanes.Count==64)lateLanes.Reserve(autoDue.Count);
     lateLanes.Enqueue(new LaneRetry(next,now+2));
    }
    return false;
   }
   if(HasRoadStyleChoice(road)){newRoadStyles.Dequeue();autoDue.Remove(road);return false;}
   if(!CachedAssetsReady()){newRoadAssetsAt=now+2;return false;}
   newRoadStyles.Dequeue();autoDue.Remove(road);RunLocalStyle(road);return true;
  }
  return false;
 }}
}}
