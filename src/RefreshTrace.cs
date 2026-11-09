using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using Unity.Entities;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 sealed class QueueTrace {internal long Start;internal int Frame;internal bool Started;}
 readonly Dictionary<Entity,QueueTrace> refreshTrace=new Dictionary<Entity,QueueTrace>();
 string refreshTraceSession;
 void TraceQueued(Entity owner){
  if(!TestTrace.Active)return;
  if(refreshTraceSession!=TestTrace.LastPath){refreshTrace.Clear();refreshTraceSession=TestTrace.LastPath;}
  if(refreshTrace.ContainsKey(owner))return;
  if(refreshTrace.Count>=8192){TestTrace.Count("trace.queueCapacitySkipped");return;}
  refreshTrace[owner]=new QueueTrace{Start=Stopwatch.GetTimestamp(),Frame=UnityEngine.Time.frameCount};
 }
 void TraceQueueStart(Entity owner){
  TraceUserWorkStart(owner);
  if(!TestTrace.Active||refreshTraceSession!=TestTrace.LastPath||!refreshTrace.TryGetValue(owner,out var stamp)||stamp.Started)return;
  stamp.Started=true;TestTrace.Sample("Latency.MainQueueFirstStart",Stopwatch.GetTimestamp()-stamp.Start);
 }
 void TraceQueueEnd(Entity owner,string outcome){
  if(!refreshTrace.TryGetValue(owner,out var stamp))return;refreshTrace.Remove(owner);
  if(!TestTrace.Active||refreshTraceSession!=TestTrace.LastPath)return;
  long elapsed=Stopwatch.GetTimestamp()-stamp.Start;
  TestTrace.Sample("Latency.MainQueueResidence",elapsed);
  TestTrace.Event("QUEUE_END",$"owner={owner} outcome={outcome} ms={TraceMs(elapsed)} frames={UnityEngine.Time.frameCount-stamp.Frame} started={stamp.Started}");
 }
 static string TraceMs(long ticks)=>(ticks*1000.0/Stopwatch.Frequency).ToString("0.###",CultureInfo.InvariantCulture);
 void TraceStagedEndAfterVisit(Entity owner,OwnerWork work,long start,string outcome){
  if(start!=0){work.TraceTicks+=Stopwatch.GetTimestamp()-start;work.TraceVisits++;}
  if(outcome!=null)TraceStagedEnd(owner,work,outcome);
 }
 void TraceStagedEnd(Entity owner,OwnerWork work,string outcome){
  if(work.TraceReported)return;work.TraceReported=true;
  if(work.TraceSession==null||work.TraceSession!=TestTrace.LastPath||!TestTrace.Active)return;
  TestTrace.Sample("Staged.Execute."+outcome,work.TraceTicks);
  TestTrace.Sample("Latency.StagedLifetime."+outcome,Stopwatch.GetTimestamp()-work.TraceStart);
  TestTrace.Event("WORK_STAGED",$"owner={owner} kind={work.Kind} outcome={outcome} executeMs={TraceMs(work.TraceTicks)} lifetimeMs={TraceMs(Stopwatch.GetTimestamp()-work.TraceStart)} visits={work.TraceVisits}");
 }
}}
