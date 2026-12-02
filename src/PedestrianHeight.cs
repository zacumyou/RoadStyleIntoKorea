using System.Collections.Generic;
using Game.Common;
using Game.Net;
using Game.Pathfind;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 sealed class WalkCurve {internal Curve Base,Applied;internal Entity Owner;}
 readonly Dictionary<Entity,WalkCurve> walkCurves=new Dictionary<Entity,WalkCurve>();
 readonly Dictionary<Entity,Curve> saveWalkCurves=new Dictionary<Entity,Curve>();
 readonly PedestrianFitCache walkFitCache=new PedestrianFitCache();
 readonly ReadyRotation<Entity> walkDirty=new ReadyRotation<Entity>();
 Entity walkPreparingOwner;
 List<Entity> walkPreparingLanes;
 int walkPreparingCursor;
 void ResetWalkPreparation(){walkPreparingOwner=Entity.Null;walkPreparingLanes=null;walkPreparingCursor=0;}
 void QueueWalkHeight(Entity owner){if(owner==walkPreparingOwner)ResetWalkPreparation();if(owner!=Entity.Null)walkDirty.Add(owner);}
 HashSet<Entity> WalkHeightScope(Entity owner){
  var owners=new HashSet<Entity>{owner};
  if(Live(owner))foreach(var e in DirectRefreshNeighbors(owner))owners.Add(e);
  foreach(var e in new List<Entity>(owners))if(Live(e)&&EntityManager.HasBuffer<ConnectedEdge>(e))
   foreach(var c in EntityManager.GetBuffer<ConnectedEdge>(e,true))if(IsRoad(c.m_Edge))owners.Add(c.m_Edge);
  return owners;
 }
 Curve WalkBase(Entity lane,Curve current){
  if(walkCurves.TryGetValue(lane,out var saved)){
   if(Geometry.SameCurve(current.m_Bezier,saved.Applied.m_Bezier))return saved.Base;
   walkCurves.Remove(lane); // Native reconstruction or another mod supersedes us.
  }
  return current;
 }
 void RestoreWalkLane(Entity lane,bool requeue=true){
  if(!walkCurves.TryGetValue(lane,out var saved))return;
  walkCurves.Remove(lane);if(requeue)QueueWalkHeight(saved.Owner);
  if(Live(lane)&&EntityManager.HasComponent<Curve>(lane)&&Geometry.SameCurve(EntityManager.GetComponentData<Curve>(lane).m_Bezier,saved.Applied.m_Bezier)){
   EntityManager.SetComponentData(lane,saved.Base);
#if RSIK_DIAGNOSTICS
   TraceCrossingEntity("height-restore",saved.Owner,lane,Entity.Null);
#endif
   MarkTrafficUpdated(lane);
  }
 }
 void RestoreWalkHeights(){
  foreach(var lane in new List<Entity>(walkCurves.Keys))RestoreWalkLane(lane);
  ResetWalkPreparation();walkDirty.Clear();walkFitCache.Clear();saveWalkCurves.Clear();
 }
 void SuspendWalkHeights(){using(TestTrace.Measure("PedestrianHeight.SuspendWalkHeights")){
  saveWalkCurves.Clear();
  foreach(var pair in walkCurves)if(Live(pair.Key)&&Geometry.SameCurve(EntityManager.GetComponentData<Curve>(pair.Key).m_Bezier,pair.Value.Applied.m_Bezier)){
   saveWalkCurves[pair.Key]=pair.Value.Applied;EntityManager.SetComponentData(pair.Key,pair.Value.Base);
  }
 }}
 void ResumeWalkHeights(){using(TestTrace.Measure("PedestrianHeight.ResumeWalkHeights")){foreach(var pair in saveWalkCurves)if(Live(pair.Key)&&walkCurves.TryGetValue(pair.Key,out var saved)&&Geometry.SameCurve(EntityManager.GetComponentData<Curve>(pair.Key).m_Bezier,saved.Base.m_Bezier))EntityManager.SetComponentData(pair.Key,pair.Value);saveWalkCurves.Clear();}}
 internal void ApplyWalkHeights(){using(TestTrace.Measure("PedestrianHeight.ApplyWalkHeights")){
  var watch=System.Diagnostics.Stopwatch.StartNew();int completed=0;bool synchronized=false;
  while(WalkBatchPolicy.Continue(LoadingThroughput,completed,watch.Elapsed.TotalMilliseconds)){
   if(!ApplyWalkHeightScope(ref synchronized))break;completed++;
  }
  if(completed>1)TestTrace.Count("walk.batchAdditionalScopes",completed-1);
  TestTrace.State("walk.pending",walkDirty.Count);
 }}
 bool ApplyWalkHeightScope(ref bool synchronized){using(TestTrace.Measure("PedestrianHeight.Scope")){
  if(saving||!ready||S==null)return false;
  if(!S.Enabled||!S.Paving||restoreRequested||restoring){ResetWalkPreparation();if(walkCurves.Count>0){EntityManager.CompleteAllTrackedJobs();RestoreWalkHeights();}return false;}
  TestTrace.State("walk.pending",walkDirty.Count);
  if(walkDirty.Count==0){ResetWalkPreparation();return false;}
  HashSet<Entity> owners=null;var probeWatch=System.Diagnostics.Stopwatch.StartNew();
  // Wait for the actual paving/curb inputs, including work not admitted yet.
  // Rotate a bounded set so one unfinished neighborhood does not block others.
  bool Ready(Entity candidate){
   var scope=WalkHeightScope(candidate);TestTrace.Count("walk.scopeProbes");
   foreach(var e in scope){
    deferredLoad.TryGetValue(e,out int mask);
    if(pending.Contains(e)||curbDirty.Contains(e)||EntityManager.HasComponent<Game.Common.Updated>(e)||
       (mask&(8|128))!=0||nativePavingWaiting.Contains(e)){
     TestTrace.Count((mask&(8|128))!=0||nativePavingWaiting.Contains(e)?"walk.blockedSurfaceInputs":"walk.blockedScopes");return false;
    }
   }
   owners=scope;return true;
  }
  Entity owner;
  if(LoadingThroughput&&walkPreparingOwner!=Entity.Null&&walkDirty.Contains(walkPreparingOwner)&&Ready(walkPreparingOwner)){
   owner=walkPreparingOwner;walkDirty.Remove(owner);
  }else{
   ResetWalkPreparation();
   if(!walkDirty.TryTake(Ready,8,()=>probeWatch.Elapsed.TotalMilliseconds<.25,out owner))return false;
  }
  if(!synchronized){using(TestTrace.Measure("PedestrianHeight.SyncWait"))EntityManager.CompleteAllTrackedJobs();synchronized=true;}
  var lanes=new HashSet<Entity>();
  foreach(var e in owners){
   if(!Live(e)||!EntityManager.HasBuffer<SubLane>(e))continue;
   foreach(var sub in EntityManager.GetBuffer<SubLane>(e,true))if(Live(sub.m_SubLane)&&EntityManager.HasComponent<PedestrianLane>(sub.m_SubLane)&&!EntityManager.HasComponent<MasterLane>(sub.m_SubLane)&&EntityManager.HasComponent<Curve>(sub.m_SubLane))lanes.Add(sub.m_SubLane);
  }
  var surfaceCache=new Dictionary<Entity,List<SidewalkFootprint>>();
  List<SidewalkFootprint> Surfaces(Entity lane){
   var root=EntityManager.HasComponent<Owner>(lane)?EntityManager.GetComponentData<Owner>(lane).m_Owner:owner;
   if(surfaceCache.TryGetValue(root,out var cached))return cached;
   var context=new HashSet<Entity>{root};if(Live(root))foreach(var neighbor in DirectRefreshNeighbors(root))context.Add(neighbor);
   foreach(var e in new List<Entity>(context))if(Live(e)&&EntityManager.HasBuffer<ConnectedEdge>(e))foreach(var edge in EntityManager.GetBuffer<ConnectedEdge>(e,true))if(IsRoad(edge.m_Edge))context.Add(edge.m_Edge);
   var result=new List<SidewalkFootprint>();foreach(var e in context)if(records.TryGetValue(e,out var record)&&record.WalkSurface!=null)result.Add(record.WalkSurface);
   surfaceCache[root]=result;return result;
  }
  // Prepare only numerical memo entries across frames. No lane writes or
  // rollback decisions survive a yield. The original pass below re-resolves
  // every current curve/surface revision and commits a complete scope.
  if(LoadingThroughput){
   if(walkPreparingOwner!=owner||walkPreparingLanes==null||!lanes.SetEquals(walkPreparingLanes)){
    walkPreparingOwner=owner;walkPreparingLanes=new List<Entity>(lanes);walkPreparingCursor=0;
   }
   var prepareWatch=System.Diagnostics.Stopwatch.StartNew();int prepared=0;
   using(TestTrace.Measure("PedestrianHeight.PrepareFits")){
    while(walkPreparingCursor<walkPreparingLanes.Count){
     var lane=walkPreparingLanes[walkPreparingCursor++];
     var source=EntityManager.GetComponentData<Curve>(lane);
     if(walkCurves.TryGetValue(lane,out var saved)&&Geometry.SameCurve(source.m_Bezier,saved.Applied.m_Bezier))source=saved.Base;
     walkFitCache.Resolve(source.m_Bezier,Surfaces(lane),out bool reused);
     TestTrace.Count(reused?"walk.prepareFitHit":"walk.prepareFitMiss");prepared++;
     if(prepared>=64||prepareWatch.Elapsed.TotalMilliseconds>=2)break;
    }
   }
   if(walkPreparingCursor<walkPreparingLanes.Count){walkDirty.Add(owner);TestTrace.Count("walk.prepareYield");return false;}
  }
  ResetWalkPreparation();
  TestTrace.Count("walk.scopesExecuted");TestTrace.Count("walk.lanesVisited",lanes.Count);
  int changed=0,rejected=0;
  var bases=new Dictionary<Entity,Curve>();var targets=new Dictionary<Entity,Curve>();
  var links=new Dictionary<PathNode,List<Entity>>();var blocked=new WorkQueue<Entity>();var omitted=new HashSet<Entity>();
  foreach(var lane in lanes){
   // The same lane must sample the same surfaces regardless of which adjacent
   // road scheduled this work. Otherwise two owners alternately raise/restore it.
   var surfaces=Surfaces(lane);
   var source=WalkBase(lane,EntityManager.GetComponentData<Curve>(lane));bases[lane]=source;
   if(EntityManager.HasComponent<Lane>(lane)){
    var link=EntityManager.GetComponentData<Lane>(lane);
    foreach(var key in new[]{link.m_StartNode,link.m_EndNode}){
     if(key.Equals(default(PathNode)))continue;
     if(!links.TryGetValue(key,out var list))links[key]=list=new List<Entity>();list.Add(lane);
    }
   }
   bool fits;BezierFitResult fit;
   using(TestTrace.Measure("PedestrianHeight.FitLookup")){fit=walkFitCache.Resolve(source.m_Bezier,surfaces,out bool reused);TestTrace.Count(reused?"walk.fitHit":"walk.fitMiss");fits=fit.Valid;}
   var target=fit.Target;
   if(!fits){
    omitted.Add(lane);blocked.Enqueue(lane);rejected++;continue;
   }
   float length=new Geometry.Arc(target).Length;
   if(!TrafficCurvePolicy.Valid(target,length)){omitted.Add(lane);blocked.Enqueue(lane);rejected++;continue;}
   targets[lane]=new Curve{m_Bezier=target,m_Length=length};
  }
  // If a complicated surface cannot fit one native cubic, do not leave its
  // adjacent lane raised at the same path node. Propagate rollback locally.
  while(blocked.Count>0){
   var lane=blocked.Dequeue();if(!EntityManager.HasComponent<Lane>(lane))continue;
   var link=EntityManager.GetComponentData<Lane>(lane);
   foreach(var key in new[]{link.m_StartNode,link.m_EndNode})if(links.TryGetValue(key,out var neighbors))foreach(var other in neighbors){
    if(omitted.Contains(other)||!targets.TryGetValue(other,out var target))continue;
    var otherLink=EntityManager.GetComponentData<Lane>(other);bool start=otherLink.m_StartNode.Equals(key);
    float delta=start?target.m_Bezier.a.y-bases[other].m_Bezier.a.y:target.m_Bezier.d.y-bases[other].m_Bezier.d.y;
    if(math.abs(delta)>.002f&&omitted.Add(other))blocked.Enqueue(other);
   }
  }
  foreach(var lane in lanes){
   if(omitted.Contains(lane)){RestoreWalkLane(lane,false);continue;}
   var applied=targets[lane];var source=bases[lane];var current=EntityManager.GetComponentData<Curve>(lane);
   if(Geometry.SameCurve(applied.m_Bezier,current.m_Bezier))continue;
   if(Geometry.SameCurve(applied.m_Bezier,source.m_Bezier)){RestoreWalkLane(lane,false);continue;}
   walkCurves[lane]=new WalkCurve{Base=source,Applied=applied,Owner=EntityManager.HasComponent<Owner>(lane)?EntityManager.GetComponentData<Owner>(lane).m_Owner:owner};
   EntityManager.SetComponentData(lane,applied);
#if RSIK_DIAGNOSTICS
   TraceCrossingEntity("height-curve",walkCurves[lane].Owner,lane,Entity.Null);
#endif
   MarkTrafficUpdated(lane);changed++;
  }
  TestTrace.Count("walk.lanesChanged",changed);TestTrace.Count("walk.lanesRejected",rejected);
  // Neighbor requests whose entire fitting scope was just processed need no
  // second pass. Partial overlaps remain queued; never drop work outside scope.
  foreach(var candidate in owners)if(walkDirty.Contains(candidate)&&WalkHeightScope(candidate).IsSubsetOf(owners)){
   walkDirty.Remove(candidate);TestTrace.Count("walk.requestsCoalesced");
  }
  return true;
   }}
}}
