using System.Collections.Generic;
using Unity.Entities;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 readonly WorkQueue<Entity> loadProgressOwners=new WorkQueue<Entity>();
 // Initially saved owners become eligible for registration checks once their final deferred category leaves the queue.
 readonly HashSet<Entity> unadmittedProgressOwners=new HashSet<Entity>();
 void RemoveDeferredOwner(Entity owner){
  deferredLoad.Remove(owner);
  if(unadmittedProgressOwners.Remove(owner))loadProgressOwners.Enqueue(owner);
 }
 int loadProgressTotal,loadProgressDone;
 long loadArcHits,loadArcMisses;
 float loadProgressFinished=-1;bool loadAwaitSettled;
 internal bool LoadProgressVisible=>BlocksInitialSelection||progressiveLoad||loadProgressFinished>=0&&UnityEngine.Time.realtimeSinceStartup-loadProgressFinished<2;
 internal int LoadProgressTotal=>loadProgressTotal;
 internal int LoadProgressDone=>loadProgressDone;
 internal bool LoadProgressComplete=>!progressiveLoad&&!loadRestorePending&&loadProgressFinished>=0;
 internal bool LoadProgressFinishing=>progressiveLoad&&loadProgressTotal>0&&loadProgressDone==loadProgressTotal;
 void ResetLoadProgress(){unadmittedProgressOwners.Clear();ResetPaintTrace();restoreSurfaceCounts.Clear();loadAwaitSettled=false;loadProgressOwners.Clear();loadProgressTotal=loadProgressDone=0;loadProgressFinished=-1;userWork.Clear();userWorkTrace.Clear();}
 void StartLoadProgress(){
  ResetLoadProgress();unadmittedProgressOwners.UnionWith(deferredLoad.Keys);
  StartCrossingTrace();loadArcHits=Geometry.Arc.CacheHits;loadArcMisses=Geometry.Arc.CacheMisses;
  loadProgressTotal=unadmittedProgressOwners.Count;
  foreach(var owner in verifiedEarlyRoadPaint)if(!unadmittedProgressOwners.Contains(owner)){
   loadProgressOwners.Enqueue(owner);loadProgressTotal++;
  }
  TestTrace.Event("LOAD_PROGRESS",$"start owners={loadProgressTotal}");
 }
 void TickLoadProgress(){
  if(loadAwaitSettled&&!progressiveLoad&&!loadRestorePending&&walkDirty.Count==0&&!HasStyleLoadWork()&&flowPlans.Count==0&&nativeCrossingRequests.Count==0&&nativeCrossingWaiting.Count==0&&nativePavingWaiting.Count==0){
   float now=UnityEngine.Time.realtimeSinceStartup;loadAwaitSettled=false;
   TestTrace.Event("LOAD_SETTLED",$"owners={loadProgressTotal} placementSeconds={now-loadStartedAt:F3} afterVisualSeconds={now-loadProgressFinished:F3} walkPending=0");
  }
  if(!progressiveLoad)return;
  // Fixed initial owner count, never a decal estimate or admission count.
  // Check at most 64 owners per frame, only while restoring this city.
  int count=System.Math.Min(64,loadProgressOwners.Count);
  while(count-->0){var owner=loadProgressOwners.Dequeue();
   if(OwnerWorkPending(owner)||!RecordRegistered(records,owner)||!RecordRegistered(manualRecords,owner)||!RecordRegistered(curbRecords,owner)||!RecordRegistered(guideRecords,owner)||!RecordRegistered(approachRecords,owner)||!RecordRegistered(approachStopRecords,owner))loadProgressOwners.Enqueue(owner);
   else loadProgressDone++;
  }
 }
 void FinishLoadProgress(){Mod.CurveResults?.FinishRestoreReads();ReportPaintTrace();ReportRestoreSurfaces();loadAwaitSettled=true;TraceBundleSummary();Mod.PavingResults?.Flush();Mod.PavingRenders?.Flush();Mod.CurveResults?.Flush();Mod.WalkProofs?.Flush();Mod.CrosswalkCuts?.Flush();Mod.CrossClearResults?.Flush();loadProgressDone=loadProgressTotal;loadProgressOwners.Clear();loadProgressFinished=UnityEngine.Time.realtimeSinceStartup;TestTrace.Event("LOAD_PROGRESS",$"complete owners={loadProgressTotal} seconds={loadProgressFinished-loadStartedAt:F3} walkPending={walkDirty.Count}");TestTrace.Event("LOAD_ARC_CACHE",$"hits={Geometry.Arc.CacheHits-loadArcHits} misses={Geometry.Arc.CacheMisses-loadArcMisses} retained={Geometry.Arc.CacheCount}");}
}}
