using System.Collections.Generic;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 readonly Dictionary<Entity,int> deferredLoad=new Dictionary<Entity,int>();
 readonly RotationQueue<Entity> loadCandidates=new RotationQueue<Entity>();
 readonly HashSet<Entity> loadCandidateSet=new HashSet<Entity>();
 readonly List<(Entity Owner,float Distance,bool Visible)> admissionCandidates=new List<(Entity,float,bool)>(64);
 int loadScanFrame=-1,loadScanWaves;
 bool progressiveLoad,loadBatchActive,admittingLoad;float loadReadyAt,lastUserEdit=-100;
 float loadStartedAt;bool visibleLoadReported;
 float pavingFingerprintWaitStarted=-1;
 bool AwaitLoadPavingFingerprint(float now){
  if(pavingFingerprintWaitStarted<0)return false;
  bool pending=PavingFingerprintsPending();
  float elapsed=now-pavingFingerprintWaitStarted;
  if(pending&&elapsed<LoadBudgetPolicy.PavingFingerprintWaitSeconds)return true;
  pavingFingerprintWaitStarted=-1;
  TestTrace.Event("PAVING_CACHE",$"fingerprint admission waitMs={elapsed*1000:F3} pending={pending}");
  return false;
 }
 void CancelProgressiveLoad(){pavingFingerprintWaitStarted=-1;Mod.CurveResults?.FinishRestoreReads();deferredLoad.Clear();loadCandidates.Clear();loadCandidateSet.Clear();loadScanFrame=-1;progressiveLoad=loadBatchActive=false;ResetLoadProgress();}
 internal void PrioritizeUserEdit(){lastUserEdit=UnityEngine.Time.realtimeSinceStartup;loadBatchActive=false;}
 void DeferLoad(Entity owner,int flags){if(owner==Entity.Null)return;if(deferredLoad.TryGetValue(owner,out int old)){
   if((old&flags)!=flags)deferredLoad[owner]=old|flags;
   return;
  }
  deferredLoad.Add(owner,flags);if(loadCandidateSet.Add(owner))loadCandidates.Enqueue(owner);}
 // A normal refresh can fulfill saved load work before camera admission reaches it.
 // Consume only the category actually starting; later live invalidations stay queued.
 void ConsumeDeferredLoad(Entity owner,int flags){
  if(!deferredLoad.TryGetValue(owner,out int mask))return;
  int removed=mask&flags;if(removed==0)return;
  mask&=~flags;if(mask==0)RemoveDeferredOwner(owner);else deferredLoad[owner]=mask;
  TestTrace.Event("LOAD_FULFILLED",$"owner={owner} flags={removed} remaining={mask}");
 }
 void StageLoadWork(){
  pavingFingerprintWaitStarted=-1;trafficReclipOnly.Clear();
  foreach(var owner in new List<Entity>(ownerWork.Keys))CancelOwnerWork(owner);
  foreach(var e in centerOnlyPending)DeferLoad(e,1);
  foreach(var e in edgeOnlyPending)DeferLoad(e,2);
  foreach(var e in crossOnlyPending)DeferLoad(e,4);
  foreach(var e in pavingOnlyPending)DeferLoad(e,8);
  foreach(var e in approachPending)DeferLoad(e,16);
  foreach(var e in guideDirty)DeferLoad(e,32);
  foreach(var e in manualDirty)DeferLoad(e,64);manualDirty.Clear();
  foreach(var e in curbDirty)DeferLoad(e,128);curbDirty.Clear();
  queue.Clear();pending.Clear();centerOnlyPending.Clear();edgeOnlyPending.Clear();crossOnlyPending.Clear();pavingOnlyPending.Clear();approachPending.Clear();guideDirty.Clear();
  progressiveLoad=deferredLoad.Count>0||verifiedEarlyRoadPaint.Count>0;loadBatchActive=false;
  loadStartedAt=UnityEngine.Time.realtimeSinceStartup;visibleLoadReported=false;loadReadyAt=loadStartedAt;
  StartLoadProgress();verifiedEarlyRoadPaint.Clear();if(progressiveLoad)targetedActive=true;else Mod.CurveResults?.FinishRestoreReads();
 }
 void QueueDerivedGuide(Entity node,Entity source=default){
  if(!Live(node)||!EntityManager.HasBuffer<GuideChoice>(node)||!DerivedEndpointAllowed(node,source))return;
  if(EntityManager.GetBuffer<GuideChoice>(node,true).Length==0&&!guideRecords.ContainsKey(node))return;
  if(progressiveLoad)DeferLoad(node,32);else if(guideDirty.Add(node))TestTrace.Event("GUIDE_REFRESH",$"node={node} source={source}");
 }
 bool BoundaryWorkPending(Entity owner)=>pending.Contains(owner)&&(!pavingOnlyPending.Contains(owner)||centerOnlyPending.Contains(owner)||crossOnlyPending.Contains(owner)||edgeOnlyPending.Contains(owner)||markingsOnlyPending.Contains(owner));
 bool ManualLoadDependenciesPending(Entity owner)=>BoundaryWorkPending(owner)||approachPending.Contains(owner)||approachStopsPending.Contains(owner)||(approachWork!=null&&approachOwner==owner)||(deferredLoad.TryGetValue(owner,out int mask)&&LoadBudgetPolicy.ManualDependency(mask));
 bool PavingNodeDependenciesPending(Entity node){
  if(!Live(node)||!EntityManager.HasComponent<Node>(node)||!EntityManager.HasBuffer<ConnectedEdge>(node))return false;
  foreach(var item in EntityManager.GetBuffer<ConnectedEdge>(node,true)){
   var edge=item.m_Edge;if(!IsRoad(edge))continue;
   deferredLoad.TryGetValue(edge,out int mask);
   if(LoadBudgetPolicy.PavingDependency(mask,pavingOnlyPending.Contains(edge),nativePavingWaiting.Contains(edge)))return true;
  }return false;
 }
 bool GuideDependenciesPending(Entity node){
  if(BoundaryWorkPending(node)||AwaitingTopology(node))return true;
  if(deferredLoad.TryGetValue(node,out int own)&&PaintRecoveryPolicy.GuideDependency(own))return true;
  if(!Live(node)||!EntityManager.HasBuffer<ConnectedEdge>(node))return false;
  foreach(var edge in EntityManager.GetBuffer<ConnectedEdge>(node,true))
   if(BoundaryWorkPending(edge.m_Edge)||approachPending.Contains(edge.m_Edge)||approachStopsPending.Contains(edge.m_Edge)||manualDirty.Contains(edge.m_Edge)||(approachWork!=null&&approachOwner==edge.m_Edge)||(deferredLoad.TryGetValue(edge.m_Edge,out int mask)&&PaintRecoveryPolicy.GuideDependency(mask)))return true;
  return false;
 }
 bool LoadNodeBoundaryPending(Entity node){
  if(!SafeNode(node))return false;
  foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true)){
   var edge=link.m_Edge;
   if(BoundaryWorkPending(edge)||approachPending.Contains(edge)||approachStopsPending.Contains(edge)||(approachWork!=null&&approachOwner==edge)||
      deferredLoad.TryGetValue(edge,out int mask)&&(mask&(1|2|4|16))!=0)return true;
  }return false;
 }
 float LoadDistance(Entity owner,float3 focus){
  if(!Live(owner))return float.MaxValue;
  if(EntityManager.HasComponent<Node>(owner))return math.distancesq(focus.xz,EntityManager.GetComponentData<Node>(owner).m_Position.xz);
  if(EntityManager.HasComponent<Curve>(owner)){var c=CurveOf(owner);return math.min(math.distancesq(focus.xz,c.a.xz),math.min(math.distancesq(focus.xz,c.d.xz),math.distancesq(focus.xz,Geometry.Position(c,.5f).xz)));}
  return float.MaxValue;
 }
 bool HasStyleLoadWork()=>drawnWork!=null||curbDirty.Count>0||manualDirty.Count>0||queue.Count>0||approachWork!=null||approachPending.Count>0||approachStopsPending.Count>0||guideDirty.Count>0||guideCommands.Count>0||localStyleCommands.Count>0;
 bool AdmitLoadWork(){using(TestTrace.Measure("ProgressiveLoad.AdmitLoadWork")){{
  if(!progressiveLoad)return false;
  if(restoreRequested||!S.Enabled){CancelProgressiveLoad();return false;}
  if(localStyleCommands.Count>0||guideCommands.Count>0)return false;
  if(!HasStyleLoadWork())loadBatchActive=false;
  if(deferredLoad.Count==0){if(loadProgressOwners.Count>0||HasStyleLoadWork()||flowPlans.Count>0||nativeCrossingRequests.Count>0||nativeCrossingWaiting.Count>0||nativePavingWaiting.Count>0)return false;FinishLoadProgress();progressiveLoad=false;loadCandidates.Clear();loadCandidateSet.Clear();return false;}
  float now=UnityEngine.Time.realtimeSinceStartup;if(now<loadReadyAt)return false;
  bool waitingForPaving=AwaitLoadPavingFingerprint(now);
  if(!LoadBudgetPolicy.VisibleAdmission(queue.Count+approachPending.Count+manualDirty.Count+curbDirty.Count,now-lastUserEdit,LoadingThroughput))return false;
  var camera=World.GetExistingSystemManaged<Game.Rendering.CameraUpdateSystem>();if(!cityLoading&&camera?.activeCameraController==null)return false;
  // A city-sized dictionary must not be walked six times each frame as the camera moves.
  // Rotate a bounded window. Visible roads come first, but offscreen work must also finish.
  if(loadScanFrame!=UnityEngine.Time.frameCount){loadScanFrame=UnityEngine.Time.frameCount;loadScanWaves=0;}
  if(loadScanWaves>=4){TestTrace.Count("load.admissionWaveLimit");return false;}
  loadScanWaves++;
  float3 focus=cityLoading?float3.zero:camera.activeCameraController.pivot;
  bool loading=LoadingThroughput;
  int limit=LoadBudgetPolicy.RestoreAdmissionCount(queue.Count+approachPending.Count+manualDirty.Count+curbDirty.Count,loading);
  var candidates=admissionCandidates; candidates.Clear();
  int window=math.min(64,loadCandidates.Count),scanned=0;
  while(scanned<window&&(!loading||candidates.Count<limit)){
   scanned++;
   var owner=loadCandidates.Dequeue();
   if(!deferredLoad.TryGetValue(owner,out int flags)){loadCandidateSet.Remove(owner);continue;}
   if(!Live(owner)){RemoveDeferredOwner(owner);loadCandidateSet.Remove(owner);continue;}
   loadCandidates.Enqueue(owner);
   if(pending.Contains(owner)||approachPending.Contains(owner)||approachStopsPending.Contains(owner)||manualDirty.Contains(owner)||curbDirty.Contains(owner)||(approachWork!=null&&approachOwner==owner))continue;
   int first=LoadBudgetPolicy.First(flags);
   if((first&7)!=0&&LoadNodeBoundaryPending(owner))continue;
   if(first==32&&GuideDependenciesPending(owner))continue;
   if(first==64&&ManualLoadDependenciesPending(owner))continue;
   if(LoadBudgetPolicy.AwaitPavingFingerprint(first,waitingForPaving))continue;
   if(first==8&&PavingNodeDependenciesPending(owner))continue;
   float distance=cityLoading?0:LoadDistance(owner,focus);candidates.Add((owner,distance,cityLoading||LoadEligible(owner)));
  }
  TestTrace.Count("load.candidatesScanned",scanned);TestTrace.Count("load.candidatesReady",candidates.Count);
  if(candidates.Count==0){if(scanned>=loadCandidates.Count&&!HasStyleLoadWork()&&!visibleLoadReported){visibleLoadReported=true;}if(scanned>=loadCandidates.Count)loadReadyAt=now+.1f;return false;}
  if(!loading)candidates.Sort((a,b)=>a.Visible==b.Visible?a.Distance.CompareTo(b.Distance):(a.Visible?-1:1));
  bool admitted=false;
  for(int i=0;i<math.min(limit,candidates.Count);i++){
  var selected=candidates[i].Owner;float best=candidates[i].Distance;
  // Re-evaluate camera distance before the timer so approaching promotes distant work.
  if(!LoadBudgetPolicy.VisibleAdmission(queue.Count+approachPending.Count+manualDirty.Count+curbDirty.Count,now-lastUserEdit,LoadingThroughput))break;
  int mask=deferredLoad[selected],part=LoadBudgetPolicy.First(mask);
  if(LoadBudgetPolicy.AwaitPavingFingerprint(part,waitingForPaving)||part==32&&GuideDependenciesPending(selected))continue;
  mask&=~part;
  if(mask==0)RemoveDeferredOwner(selected);else deferredLoad[selected]=mask;
  visibleLoadReported=false;loadBatchActive=true;
  admittingLoad=true;
  try{
   if((part&7)!=0){if((part&1)!=0)EnqueueCenterOnly(selected);if((part&2)!=0)EnqueueEdgeOnly(selected);if((part&4)!=0)EnqueueCrossOnly(selected);}
   else switch(part){case 8:EnqueuePaving(selected);break;case 16:approachPending.Add(selected);break;case 32:guideDirty.Add(selected);break;case 64:manualDirty.Add(selected);break;case 128:curbDirty.Add(selected);break;}
  }finally{admittingLoad=false;}
TestTrace.Count("load.admittedOwners");admitted=true;
  }
  return admitted;
 }}}
}}
