using System;
using System.Collections.Generic;
using Unity.Entities;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 readonly HashSet<Entity> userWork=new HashSet<Entity>();
 readonly Dictionary<Entity,(long Start,bool Begun,string Session)> userWorkTrace=new Dictionary<Entity,(long,bool,string)>();
 bool userCommandScope,userQueueChanged;
 int auxiliaryTurn;
 void MarkUserWork(Entity owner){
  if(owner==Entity.Null||!(soundScope||userCommandScope))return;
  derivedGuideScopes.Remove(owner);
  if(userWork.Add(owner)){TestTrace.Event("USER_WORK",$"owner={owner}");if(TestTrace.Active)userWorkTrace[owner]=(System.Diagnostics.Stopwatch.GetTimestamp(),false,TestTrace.LastPath);}
  userQueueChanged=true;
  // A suspended approach iterator contains the previous selection. Only cancel
  // that owner's work, never the unrelated background restore.
  CancelApproachWork(owner);
  if(drawnWork!=null&&drawnWorkOwner==owner){ReleaseManual(owner,"user-edit");manualDirty.Add(owner);}
 }
 void CancelApproachWork(Entity owner){if(approachWork!=null&&approachOwner==owner){approachWork.Dispose();approachWork=null;FinishRenderReuse(approachReuse);approachReuse=null;approachPending.Add(owner);approachVisualOnly.Remove(owner);}}
 void PromoteUserWork(){
  if(userWork.Count==0)return;
  userWork.RemoveWhere(e=>{if(OwnerWorkPending(e))return false;
   if(userWorkTrace.TryGetValue(e,out var trace)){if(trace.Session==TestTrace.LastPath)TestTrace.Sample("Latency.UserQueueDrain",System.Diagnostics.Stopwatch.GetTimestamp()-trace.Start);userWorkTrace.Remove(e);}return true;});
  if(userQueueChanged){queue.Promote(userWork);userQueueChanged=false;}
 }
 void TraceUserWorkStart(Entity owner){
  if(!userWorkTrace.TryGetValue(owner,out var trace)||trace.Begun)return;
  if(trace.Session==TestTrace.LastPath)TestTrace.Sample("Latency.UserFirstStart",System.Diagnostics.Stopwatch.GetTimestamp()-trace.Start);
  userWorkTrace[owner]=(trace.Start,true,trace.Session);
 }
 static bool CrossingRequestPending(List<NativeCrossingRequest> requests,Entity owner){
  for(int i=0;i<requests.Count;i++)if(requests[i].Edge==owner)return true;
  return false;
 }
 bool OwnerWorkPending(Entity e)=>(drawnWork!=null&&drawnWorkOwner==e)||deferredLoad.ContainsKey(e)||pending.Contains(e)||ownerWork.ContainsKey(e)||manualDirty.Contains(e)||curbDirty.Contains(e)||guideDirty.Contains(e)||approachPending.Contains(e)||approachStopsPending.Contains(e)||(approachWork!=null&&approachOwner==e)||nativePavingWaiting.Contains(e)||CrossingRequestPending(nativeCrossingWaiting,e)||CrossingRequestPending(nativeCrossingRequests,e)||flowPlans.ContainsKey(e)||AwaitingTopology(e);
 Entity ReadyOwner(HashSet<Entity> candidates,Func<Entity,bool> ready){
  foreach(var e in userWork)if(candidates.Contains(e)&&!HoldingMove(e)&&ready(e))return e;
  foreach(var e in candidates)if(!HoldingMove(e)&&ready(e))return e;
  return Entity.Null;
 }
 bool RecordRegistered(Dictionary<Entity,Record> map,Entity owner){
  if(!map.TryGetValue(owner,out var r))return true;
  bool blocked=PaintReadiness.Pending(EntityManager,r.Paint,ref r.RegistrationHint,true,out int probes);
  CountReadiness(probes,blocked);
  if(blocked)TestTrace.Count("schedule.registrationBlockedProbe");
  return !blocked;
 }
 bool TickAuxiliary(){
  // Rotate categories; a continuous curb backlog must not starve decals/stops.
  for(int i=0;i<3;i++){
   int kind=auxiliaryTurn;auxiliaryTurn=(auxiliaryTurn+1)%3;
   if(kind==0?TickCurbs():kind==1?TickManual():TickApproaches())return true;
  }return false;
 }
}}
