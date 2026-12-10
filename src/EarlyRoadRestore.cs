using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Game.Tools;
using Unity.Entities;
using CarLane=Game.Net.CarLane;
using SubLane=Game.Net.SubLane;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  Entity[] earlyRoadCandidates;
  int earlyRoadCursor,earlyRoadFrame=-1;
  bool earlyRoadFailed,earlyRoadRetried;
  float earlyRoadRetryAt=-1;
  readonly WorkQueue<(Entity Owner,List<object> Shape)> earlyRoadProbes=new WorkQueue<(Entity,List<object>)>();
  readonly Dictionary<Entity,List<object>> earlyRoadPaint=new Dictionary<Entity,List<object>>();
  readonly HashSet<Entity> verifiedEarlyRoadPaint=new HashSet<Entity>();

  void ResetEarlyRoadRestore(){
   earlyRoadCandidates=null;earlyRoadCursor=0;earlyRoadFrame=-1;earlyRoadFailed=earlyRoadRetried=false;earlyRoadRetryAt=-1;
   earlyRoadProbes.Clear();earlyRoadPaint.Clear();verifiedEarlyRoadPaint.Clear();
  }

  bool LocalNativeSettled(Entity e)=>Live(e)&&!EntityManager.HasComponent<Created>(e)&&
   !EntityManager.HasComponent<Updated>(e)&&!EntityManager.HasComponent<Applied>(e);

  // Eligibility is deliberately narrow: only a real native center decal on an
  // ordinary road, with no crossing, geometry edit or junction in its read scope.
  List<object> EarlyCenterInputs(Entity road){
   if(!IsRoad(road)||!LocalNativeSettled(road)||!EntityManager.HasComponent<CenterChoice>(road)||
      EntityManager.HasBuffer<CenterPathChoice>(road)||EntityManager.HasBuffer<RemovedPaintChoice>(road)||
      EntityManager.HasComponent<UTurnChoice>(road)||StyleBlocked(road)||CenterDivided(road))return null;
   var saved=EntityManager.GetComponentData<CenterChoice>(road);
   if(saved.Left<3||saved.Left>5)return null;
   var stylePrefab=assets.Get(CenterLinePolicy.Asset(saved.Left-1));
   if(!Live(stylePrefab)||!EntityManager.HasComponent<NetLaneGeometryData>(stylePrefab))return null;
   var inputs=new List<object>(96){saved,stylePrefab,S.PaintClearance,EntityManager.GetComponentOrderVersion<PrefabData>()};
   var ends=EntityManager.GetComponentData<Edge>(road);
   if(ends.m_Start==ends.m_End)return null;
   bool ownNativeCenter=false;
   bool LanesSettled(Entity owner,bool ownRoad){
    if(!EntityManager.HasBuffer<SubLane>(owner))return false;
    var lanes=EntityManager.GetBuffer<SubLane>(owner,true);
    if(lanes.Length==0||lanes.Length>64)return false;
    foreach(var item in lanes){
     var lane=item.m_SubLane;
     if(EntityManager.HasComponent<GeneratedPaint>(lane))continue;
     if(!LocalNativeSettled(lane)||!EntityManager.HasComponent<Curve>(lane)||IsCrosswalk(lane))return false;
     var prefab=Prefab(lane);
     if(!Live(prefab)||!EntityManager.HasComponent<NetLaneData>(prefab))return false;
     bool center=EntityManager.HasComponent<Game.Net.SecondaryLane>(lane)&&!EntityManager.HasComponent<CarLane>(lane)&&
      UTurnPolicy.CenterLine(assets.Name(prefab));
     // A pre-existing hidden center can have been removed externally. Our own
     // tracked hide leaves the numeric snapshot unchanged at reconciliation.
     if(ownRoad&&center&&EntityManager.HasComponent<Hidden>(lane)&&!hiddenOwners.Contains(lane))return false;
     ownNativeCenter|=ownRoad&&center;
     inputs.Add(lane);inputs.Add(prefab);inputs.Add(center);inputs.Add(EntityManager.GetComponentData<Curve>(lane));
     inputs.Add(EntityManager.GetComponentData<NetLaneData>(prefab));
     if(EntityManager.HasComponent<CarLane>(lane))inputs.Add(EntityManager.GetComponentData<CarLane>(lane));
     if(EntityManager.HasComponent<Game.Net.PedestrianLane>(lane))inputs.Add(EntityManager.GetComponentData<Game.Net.PedestrianLane>(lane));
    }
    return true;
   }
   bool CompositionSettled(Entity composition){
    if(!LocalNativeSettled(composition)||!EntityManager.HasComponent<NetCompositionData>(composition)||
       !EntityManager.HasBuffer<NetCompositionPiece>(composition))return false;
    inputs.Add(composition);inputs.Add(EntityManager.GetComponentData<NetCompositionData>(composition));
    var pieces=EntityManager.GetBuffer<NetCompositionPiece>(composition,true);
    if(pieces.Length>64)return false;
    inputs.Add(pieces.Length);
    foreach(var piece in pieces)inputs.Add(piece);
    return true;
   }
   var roads=new HashSet<Entity>{road};
   foreach(var node in new[]{ends.m_Start,ends.m_End}){
    if(!LocalNativeSettled(node)||!EntityManager.HasComponent<Node>(node)||!EntityManager.HasComponent<NodeGeometry>(node)||
       !EntityManager.HasBuffer<ConnectedEdge>(node)||EntityManager.HasComponent<CrossingDistanceChoice>(node)||
       RoundaboutNode(node)||!LanesSettled(node,false))return null;
    inputs.Add(node);inputs.Add(EntityManager.GetComponentData<Node>(node));inputs.Add(EntityManager.GetComponentData<NodeGeometry>(node));
    var links=EntityManager.GetBuffer<ConnectedEdge>(node,true);
    if(links.Length<1||links.Length>2)return null;
    bool found=false;
    foreach(var link in links){found|=link.m_Edge==road;roads.Add(link.m_Edge);inputs.Add(link.m_Edge);}
    if(!found)return null;
   }
   foreach(var edge in roads){
    if(!IsRoad(edge)||!LocalNativeSettled(edge)||EntityManager.HasComponent<Hidden>(edge)||
       EntityManager.HasComponent<CrosswalkChoice>(edge)||EntityManager.HasBuffer<PavingChoice>(edge)||
       EntityManager.HasBuffer<CurbChoice>(edge)||EntityManager.HasBuffer<GutterChoice>(edge)||
       EntityManager.HasBuffer<SideRoadChoice>(edge)||EntityManager.HasBuffer<NodeSideRoadChoice>(edge)||
       !EntityManager.HasComponent<Composition>(edge)||!EntityManager.HasComponent<EdgeGeometry>(edge)||
       !EntityManager.HasComponent<StartNodeGeometry>(edge)||!EntityManager.HasComponent<EndNodeGeometry>(edge)||
       !EntityManager.HasComponent<Curve>(edge)||!LanesSettled(edge,edge==road))return null;
    var shape=EntityManager.GetComponentData<Composition>(edge);
    if(!CompositionSettled(shape.m_Edge)||!CompositionSettled(shape.m_StartNode)||!CompositionSettled(shape.m_EndNode))return null;
    inputs.Add(edge);inputs.Add(Prefab(edge));inputs.Add(EntityManager.GetComponentData<Edge>(edge));
    inputs.Add(EntityManager.GetComponentData<Curve>(edge));inputs.Add(EntityManager.GetComponentData<EdgeGeometry>(edge));
    inputs.Add(EntityManager.GetComponentData<StartNodeGeometry>(edge));inputs.Add(EntityManager.GetComponentData<EndNodeGeometry>(edge));
   }
   return ownNativeCenter?inputs:null;
  }

  void TryRestoreLocalRoads(){using(TestTrace.Measure("LoadRestore.LocalRoads")){
   if(earlyRoadFailed||earlyRoadPaint.Count>=LocalRoadRestore.OwnerLimit||assets.Named.Count==0||
      UnityEngine.Time.realtimeSinceStartup-cityLoad.DeserializedAt<.15f)return;
   int frame=UnityEngine.Time.frameCount;
   if(earlyRoadFrame==frame)return;
   earlyRoadFrame=frame;
   try{
    if(earlyRoadCandidates==null)
     earlyRoadCandidates=LoadOwners(EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Edge>(),ComponentType.ReadOnly<CenterChoice>()));
    if(earlyRoadCursor==earlyRoadCandidates.Length&&earlyRoadProbes.Count==0){
     if(earlyRoadRetried||earlyRoadCursor==0)return;
     if(earlyRoadRetryAt<0)earlyRoadRetryAt=UnityEngine.Time.realtimeSinceStartup+.5f;
     if(UnityEngine.Time.realtimeSinceStartup<earlyRoadRetryAt)return;
     earlyRoadRetried=true;earlyRoadCursor=0;
    }
    var watch=Stopwatch.StartNew();
    // Recheck only observations from a different native update. One potentially
    // expensive publication per frame, within the normal live preparation budget.
    bool synchronized=false;
    while(earlyRoadProbes.Count>0&&watch.Elapsed.TotalMilliseconds<2){
     var candidate=earlyRoadProbes.Dequeue();
     var owner=candidate.Owner;
     if(!LocalNativeSettled(owner)||records.ContainsKey(owner))continue;
     if(!synchronized){
      using(TestTrace.Measure("Sync.LocalRoadRestore"))EntityManager.CompleteAllTrackedJobs();
      synchronized=true;
     }
     if(!LocalRoadRestore.Same(candidate.Shape,EarlyCenterInputs(owner)))continue;
     var record=new Record();
     records.Add(owner,record);
     try{
      ClearLinePlans();
      TrackCenter(record,()=>ApplyCenterLines(owner,record,Lanes(owner)));
      if(record.CenterPaint.Count>0){
       if(earlyRoadPaint.Count==0)TestTrace.Event("LOAD_PIPELINE",$"first-local-center afterDeserializeSeconds={UnityEngine.Time.realtimeSinceStartup-cityLoad.DeserializedAt:F3}");
       earlyRoadPaint.Add(owner,candidate.Shape);
       TestTrace.Count("load.localCenterPlaced");
      }else Release(owner);
     }catch{
      if(record.CenterPaint.Count>0)earlyRoadPaint[owner]=null;
      else Release(owner);
      throw;
     }
     return;
    }
    if(earlyRoadProbes.Count>0)return;
    for(int i=0;i<LocalRoadRestore.OwnersPerFrame&&earlyRoadCursor<earlyRoadCandidates.Length&&watch.Elapsed.TotalMilliseconds<2;i++){
     var owner=earlyRoadCandidates[earlyRoadCursor++];
     if(records.ContainsKey(owner))continue;
     var shape=EarlyCenterInputs(owner);
     if(shape!=null)earlyRoadProbes.Enqueue((owner,shape));
    }
   }catch(Exception error){
    earlyRoadFailed=true;earlyRoadProbes.Clear();
    TestTrace.Event("LOAD_PIPELINE","local center fallback: "+error.Message);
   }
  }}

  IEnumerable<int> ReconcileEarlyRoads(){
   earlyRoadCandidates=null;earlyRoadProbes.Clear();
   if(earlyRoadPaint.Count==0)yield break;
   ClearLinePlans();
   foreach(var entry in earlyRoadPaint){
    var owner=entry.Key;
    bool keep=LocalRoadRestore.Same(entry.Value,EarlyCenterInputs(owner))&&records.TryGetValue(owner,out var record)&&
     record.CenterPaint.Count>0&&!MissingPaint(record.CenterPaint)&&
     record.CenterHidden.All(lane=>Live(lane)&&EntityManager.HasComponent<Hidden>(lane)&&
      EntityManager.HasComponent<OriginalPaintHidden>(lane));
    if(keep){
     ObserveOwnerShape(owner);verifiedEarlyRoadPaint.Add(owner);
     if(deferredLoad.TryGetValue(owner,out int mask)){
      int remaining=LocalRoadRestore.AfterCenter(mask);
      if(remaining==0)deferredLoad.Remove(owner);else deferredLoad[owner]=remaining;
     }
    }else if(Live(owner)){
     // Regular owner scheduling respects native Created registration before
     // retiring or reusing anything from the earlier placement.
     DeferLoad(owner,1);
    }
    TestTrace.Count(keep?"load.localCenterKept":"load.localCenterRequeued");
    yield return 0;
   }
   earlyRoadPaint.Clear();
  }
 }
}
