using System;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Entities;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 sealed class OwnerWork {internal int Kind;internal Record Record;internal FrameSteps Steps;internal long TraceStart,TraceTicks;internal int TraceVisits;internal string TraceSession;internal bool TraceCancelled,TraceAdvancing,TraceReported;}
 readonly Dictionary<Entity,OwnerWork> ownerWork=new Dictionary<Entity,OwnerWork>();
 readonly Dictionary<Entity,(float First,float Last)> crossRefreshWindows=new Dictionary<Entity,(float,float)>();
 bool StagedDependencyPending(Entity owner){
  if(ownerWork.ContainsKey(owner)){TestTrace.Count("schedule.ownerCalculationBlockedProbe");return true;}
  foreach(var neighbor in DirectRefreshNeighbors(owner))if(ownerWork.ContainsKey(neighbor)){TestTrace.Count("schedule.neighborCalculationBlockedProbe");return true;}
  return false;
 }
 void NoteCrossRefresh(Entity owner){
  if(admittingLoad)return;
  float now=UnityEngine.Time.realtimeSinceStartup;
  if(crossRefreshWindows.TryGetValue(owner,out var previous))crossRefreshWindows[owner]=(previous.First,now);
  else crossRefreshWindows[owner]=(now,now);
 }
 bool AwaitingCrossRefresh(Entity owner){
  if(!crossOnlyPending.Contains(owner)||crossingDistancePriority.Contains(owner)||ownerWork.ContainsKey(owner))return false;
  if(!crossRefreshWindows.TryGetValue(owner,out var window))return false;
  return !MarkingPolicy.RefreshDue(UnityEngine.Time.realtimeSinceStartup,window.First,window.Last);
 }
 void CancelOwnerWork(Entity owner){
  if(!ownerWork.TryGetValue(owner,out var work))return;
  FinishRenderReuse(owner);ownerWork.Remove(owner);work.TraceCancelled=true;work.Steps.Dispose();if(!work.TraceAdvancing)TraceStagedEnd(owner,work,"cancelled");TestTrace.Count("work.cancelled");
 }
 bool AdvanceOwnerWork(Entity owner,int kind,Record record,Func<IEnumerator<int>> create,Stopwatch frame,double budget){
  if(!ownerWork.TryGetValue(owner,out var work)){
   // First-load work also needs a baseline so native edits between steps
   // invalidate captured geometry, before the first completed record exists.
   if(!ownerShapes.ContainsKey(owner))ObserveOwnerShape(owner);
   crossRefreshWindows.Remove(owner);
   work=new OwnerWork{Kind=kind,Record=record,Steps=new FrameSteps(create()),TraceStart=TestTrace.Active?Stopwatch.GetTimestamp():0,TraceSession=TestTrace.Active?TestTrace.LastPath:null};ownerWork.Add(owner,work);
  }
  if(work.Kind!=kind||work.Record!=record)throw new InvalidOperationException("Owner work category changed without invalidation");
  // At least one step, then yield by time or count. No ECS DynamicBuffer is
  // retained by these iterators. The existing pending set covers partial work.
  bool more;long traceStart=work.TraceSession!=null?Stopwatch.GetTimestamp():0;work.TraceAdvancing=true;
  try{more=work.Steps.Advance(()=>frame.Elapsed.TotalMilliseconds<budget,steps=>{
   using(TestTrace.Measure(kind==8?"Work.PavingStep":kind==4?"Work.CrossStep":"Work.OwnerStep"))return steps.MoveNext();
  },loadBatchActive?64:16);}
  catch{TraceStagedEndAfterVisit(owner,work,traceStart,"failed");throw;}
  finally{work.TraceAdvancing=false;}
  TraceStagedEndAfterVisit(owner,work,traceStart,work.TraceCancelled?"cancelled":!more?"completed":null);
  if(!more){ownerWork.Remove(owner);TestTrace.Count("work.completed");return false;}
  TestTrace.Count("work.yielded");return true;
 }
 IEnumerable<int> CrossCategorySteps(Entity owner,Record record,bool syncTraffic=true){
  if(!IsRoad(owner)&&!SafeNode(owner))yield break;
  var lanes=Lanes(owner);
  foreach(var lane in lanes)if(IsCrosswalk(lane)){
   TrackCross(record,()=>ReplaceCrosswalks(owner,record,new List<Entity>{lane}));yield return 0;
  }
  using(var steps=ProtectCrosswalkStopSteps(owner,record,lanes,syncTraffic).GetEnumerator()){
   bool more=true;while(more){TrackCross(record,()=>more=steps.MoveNext());if(more)yield return 0;}
  }
  if(syncTraffic&&SafeNode(owner))foreach(var lane in lanes)if(IsCrosswalk(lane)){PlanPedestrianFlow(owner,new List<Entity>{lane});yield return 0;}
 }
}}
