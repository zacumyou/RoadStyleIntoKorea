using System;
using System.Collections.Generic;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  readonly WorkQueue<Action> localStyleCommands=new WorkQueue<Action>();
  bool TickLocalStyles(){using(TestTrace.Measure("LocalStyles.TickLocalStyles")){{
   try{userCommandScope=true;if(TickCrossingDistanceEdits())return true;}finally{userCommandScope=false;}
   if(localStyleCommands.Count==0)return TickNewRoadStyles();
   RunLocalStyle(Entity.Null);return true;
  }}}
  void RunLocalStyle(Entity fresh){
   EntityManager.CompleteAllTrackedJobs();
   try{
    userCommandScope=true;
    if(fresh==Entity.Null)localStyleCommands.Dequeue()();
    else ApplyNewRoadDefaults(fresh);
   }catch(Exception traceError){TestTrace.Event("ERROR", "LocalStyles.cs "+traceError);}
   finally{userCommandScope=false;}
  }
  void ApplyNewRoadDefaults(Entity road){
   // No enqueue/dequeue or captured callback for this same-frame operation.
   targetedActive=true;Status="선택 범위 모두 추가 대기 / Apply local styles queued";
   ApplyLocalLines(road,false,true,knownFresh:true);
   ApplyLocalPaving(road,false,true);
   if(S.Crosswalks)ApplyLocalCrossings(road,true,road);
   ChooseApproach(road,false,true);
  }
  internal bool LocalStyleTarget(Entity target)=>StyleRoad(target)||SafeNode(target)&&EntityManager.HasBuffer<ConnectedEdge>(target);
  internal bool ChooseLocalStyles(Entity target,bool remove,bool defaults=false,bool suppressRoadSigns=false,bool roadPhaseOnly=false){
   if(!S.Enabled||!LocalStyleTarget(target))return false;
   var roadsHere=new List<Entity>();var nodesHere=new HashSet<Entity>();
   bool segment=StyleRoad(target);
   if(segment){roadsHere.Add(target);var ends=EntityManager.GetComponentData<Edge>(target);nodesHere.Add(ends.m_Start);nodesHere.Add(ends.m_End);}
   else {nodesHere.Add(target);foreach(var c in EntityManager.GetBuffer<ConnectedEdge>(target,true))if(StyleRoad(c.m_Edge)&&!roadsHere.Contains(c.m_Edge))roadsHere.Add(c.m_Edge);}
   // A restore also cancels defaults before the first choice exists, including a save this tick.
   bool cancelled=false;
   if(remove&&autoDue.Count>0)foreach(var road in roadsHere)cancelled|=autoDue.Remove(road);
   bool affected=!remove||localStyleCommands.Count>0;
   if(!affected)foreach(var road in roadsHere){
    if(awaitingMap.ContainsKey(road)||HasRoadStyleChoice(road)){affected=true;break;}
   }
   if(!affected)foreach(var node in nodesHere){
    if(!Live(node))continue;
    if(EntityManager.HasBuffer<ManualDecalChoice>(node)||EntityManager.HasBuffer<DrawnLineChoice>(node)||
       EntityManager.HasBuffer<GuideChoice>(node)&&EntityManager.GetBuffer<GuideChoice>(node,true).Length>0){affected=true;break;}
   }
   if(!affected)return cancelled;
   foreach(var road in roadsHere){
    var owner=road;
    if(remove){
     localStyleCommands.Enqueue(()=>RemoveLocalRoad(owner,segment,target));
     continue;
    }
    // Keep the four choices for this segment together across save and topology boundaries.
    localStyleCommands.Enqueue(()=>{
     if(!ApplyRoadChoices(owner,segment,target,defaults,suppressRoadSigns,roadPhaseOnly))return;
     if(!defaults&&S.AutoTrafficSigns)ApplyTrafficSigns(owner,segment?Entity.Null:target,!suppressRoadSigns);
    });
   }
   foreach(var node in nodesHere){if(segment&&!remove)continue;var owner=node;localStyleCommands.Enqueue(()=>{if(remove){EntityManager.RemoveComponent<RemovedPaintChoice>(owner);EntityManager.RemoveComponent<ManualDecalChoice>(owner);RemoveDrawnChoices(owner);manualDirty.Add(owner);}if(SafeNode(owner)&&(remove||IsGuideJunction(owner)))guideCommands.Enqueue(new GuideCommand{Node=owner,Kind=remove?3:1});});}
   if(!remove&&!defaults&&S.TLIKCompatibility)foreach(var node in nodesHere){var owner=node;localStyleCommands.Enqueue(()=>{if(S.TLIKCompatibility&&!StyleBlocked(owner))TrafficLightCompatibility.Apply(World,owner);});}
   targetedActive=true;Status=remove?"선택 범위 모두 복원 대기 / Restore local styles queued":"선택 범위 모두 추가 대기 / Apply local styles queued";
   return true;
  }
  bool ApplyRoadChoices(Entity owner,bool segment,Entity target,bool defaults,bool suppressRoadSigns,bool roadPhaseOnly){
   if(!StyleRoad(owner))return false;
   ApplyLocalLines(owner,false,defaults);
   ApplyLocalPaving(owner,false,defaults);
   if(!roadPhaseOnly&&S.Crosswalks)ApplyLocalCrossings(owner,segment,target);
   ApplyApproachOnRoad(owner,false,defaults||suppressRoadSigns);
   return true;
  }
  // Called synchronously after the road guard in TickNewRoadStyles or ApplyRoadChoices.
  // Only the former also proved that the road has no choices.
  void ApplyLocalLines(Entity owner,bool remove,bool defaults,bool knownFresh=false){
   PrepareToolTarget(owner);var ends=EntityManager.GetComponentData<Edge>(owner);
   if(remove){EntityManager.RemoveComponent<CurbChoice>(owner);EntityManager.RemoveComponent<GutterChoice>(owner);EntityManager.RemoveComponent<RemovedPaintChoice>(owner);EnqueueCurb(owner);EntityManager.RemoveComponent<ManualDecalChoice>(owner);RemoveDrawnChoices(owner);manualDirty.Add(owner);EntityManager.RemoveComponent<CenterChoice>(owner);EntityManager.RemoveComponent<CenterPathChoice>(owner);EntityManager.RemoveComponent<EdgeChoice>(owner);EntityManager.RemoveComponent<UTurnChoice>(owner);}
   else {
    int center=defaults?(int)S.DefaultCenter:(int)(CenterDivided(owner)?EdgeStyle.YellowSolid:EdgeStyle.YellowDouble);
    int edge=defaults?(int)(S.EdgeLines?S.DefaultEdge:EdgeStyle.Original):(int)S.Brush;if(!defaults&&edge<2)edge=(int)EdgeStyle.YellowSolid;
    // All callers also set ApproachChoice in this same command. A fresh road needs only one move.
    bool fresh=knownFresh||!HasRoadStyleChoice(owner);
    if(fresh)EntityManager.AddComponent(owner,new ComponentTypeSet(ComponentType.ReadWrite<CenterChoice>(),ComponentType.ReadWrite<EdgeChoice>(),ComponentType.ReadWrite<ApproachChoice>()));
    else if(!EntityManager.HasComponent<CenterChoice>(owner))EntityManager.AddComponent<CenterChoice>(owner);
    EntityManager.RemoveComponent<CenterPathChoice>(owner);EntityManager.SetComponentData(owner,new CenterChoice{Left=center+1,Right=center+1});
    if(!fresh&&!EntityManager.HasComponent<EdgeChoice>(owner))EntityManager.AddComponent<EdgeChoice>(owner);
    EntityManager.SetComponentData(owner,new EdgeChoice{Left=edge+1,Right=edge+1});
    if((!defaults||S.UTurnZones)&&ManualUTurnAllowed(owner)){if(!EntityManager.HasComponent<UTurnChoice>(owner))EntityManager.AddComponent<UTurnChoice>(owner);EntityManager.SetComponentData(owner,new UTurnChoice{Position=.5f,Length=UTurnRoutePolicy.ClampLength(S.UTurnZoneLength),Automatic=true});}
   }
   EnqueueCenterOnly(owner);EnqueueCenterOnly(ends.m_Start);EnqueueCenterOnly(ends.m_End);
   EnqueueEdgeOnly(owner);EnqueueEdgeOnly(ends.m_Start);EnqueueEdgeOnly(ends.m_End);InvalidateToolPreview();
  }
  void ApplyLocalPaving(Entity owner,bool remove,bool defaults){
   if(remove){EntityManager.RemoveComponent<PavingChoice>(owner);EnqueuePaving(owner);var e=EntityManager.GetComponentData<Edge>(owner);EnqueuePaving(e.m_Start);EnqueuePaving(e.m_End);}
   else {bool highway=HighwayRoad(owner),pave=S.AutoPaving&&(!highway||S.HighwayPaving);
    var regions=pave?PavingRegions(owner):null;
    ApplyBulkStructures(owner,defaults,regions,highway);if(!pave)return;
    var old=S.PavingBrush;try{if(defaults)S.PavingBrush=S.DefaultPaving;ApplyPavingRegions(owner,regions,true);}finally{S.PavingBrush=old;}}
  }
  void ApplyLocalCrossings(Entity owner,bool segment,Entity target){
   if(!S.Crosswalks||!StyleRoad(owner))return;
   var ends=EntityManager.GetComponentData<Edge>(owner);
   bool start=segment||ends.m_Start==target,end=segment||ends.m_End==target;
   if(!start&&!end)return;
   var c=EntityManager.HasComponent<CrosswalkChoice>(owner)?EntityManager.GetComponentData<CrosswalkChoice>(owner):default;
   if(start){c.Start=CrosswalkStylePolicy.Automatic;c.ForceStartArrows=false;}
   if(end){c.End=CrosswalkStylePolicy.Automatic;c.ForceEndArrows=false;}
   if(!EntityManager.HasComponent<CrosswalkChoice>(owner))EntityManager.AddComponent<CrosswalkChoice>(owner);
   EntityManager.SetComponentData(owner,c);
   crossingPlans.Clear();crossingSizes.Clear();crossingTrafficPlans.Clear();InvalidateToolPreview();
   if(start)RefreshCrosswalkDependents(owner,ends.m_Start);
   if(end&&(!start||ends.m_End!=ends.m_Start))RefreshCrosswalkDependents(owner,ends.m_End);
  }
  void RemoveLocalRoad(Entity owner,bool segment,Entity target){using(TestTrace.Measure("LocalStyles.RemoveLocalRoad")){{
   if(!IsRoad(owner))return;
   if(autoDue.Count>0)autoDue.Remove(owner);
   PrepareToolTarget(owner);var ends=EntityManager.GetComponentData<Edge>(owner);
   // Remove selections together before scheduling any dependent reconstruction.
   EntityManager.RemoveComponent<CurbChoice>(owner);EntityManager.RemoveComponent<GutterChoice>(owner);
   EntityManager.RemoveComponent<RemovedPaintChoice>(owner);EntityManager.RemoveComponent<ManualDecalChoice>(owner);
   RemoveDrawnChoices(owner);EntityManager.RemoveComponent<CenterChoice>(owner);EntityManager.RemoveComponent<CenterPathChoice>(owner);
   EntityManager.RemoveComponent<EdgeChoice>(owner);EntityManager.RemoveComponent<UTurnChoice>(owner);
   int sideRoads=EntityManager.HasBuffer<SideRoadChoice>(owner)?EntityManager.GetBuffer<SideRoadChoice>(owner,true).Length:0;
   EntityManager.RemoveComponent<SideRoadChoice>(owner);EntityManager.RemoveComponent<NodeSideRoadChoice>(owner);nodeSideRoadRevision++;ReleaseNodeSideRoadCuts(owner);sideRoadWork.Remove(owner);
   EntityManager.RemoveComponent<PavingChoice>(owner);
   foreach(bool start in new[]{true,false}){
    if(!segment&&(start?ends.m_Start:ends.m_End)!=target)continue;
    QueueNativeCrossing(owner,start,true);
    var c=EntityManager.HasComponent<CrosswalkChoice>(owner)?EntityManager.GetComponentData<CrosswalkChoice>(owner):default;
    if(start){c.Start=0;c.ForceStartArrows=false;}else{c.End=0;c.ForceEndArrows=false;}
    if(c.Start==0&&c.End==0)EntityManager.RemoveComponent<CrosswalkChoice>(owner);
    else EntityManager.SetComponentData(owner,c);
    RefreshCrosswalkDependents(owner,start?ends.m_Start:ends.m_End);
   }
   ChooseApproach(owner,true);EntityManager.RemoveComponent<ApproachChoice>(owner);
   EnqueueCurb(owner);manualDirty.Add(owner);
   foreach(var entity in new[]{owner,ends.m_Start,ends.m_End}){
    EnqueueCenterOnly(entity);EnqueueEdgeOnly(entity);EnqueuePaving(entity);
   }
   crossingPlans.Clear();crossingSizes.Clear();crossingTrafficPlans.Clear();InvalidateToolPreview();
  }}}
  void ApplyBulkStructures(Entity road,bool defaults,List<PavingRegion> regions=null,bool? knownHighway=null){
   bool highway=knownHighway??HighwayRoad(road),curb=!highway||S.HighwayCurbs;
   if(!curb)return;
   if(regions==null)regions=PavingRegions(road);
   if(curb&&!EntityManager.HasBuffer<CurbChoice>(road))EntityManager.AddBuffer<CurbChoice>(road);
   foreach(var region in regions){
    if(!AutomaticPavingRegion(road,region))continue;
    if(curb&&!CurbSelected(road,region)){CurbLimits(region,out float min,out float max);EntityManager.GetBuffer<CurbChoice>(road).Add(new CurbChoice{Kind=region.Kind,Min=min,Max=max});}
   }
   EnqueueCurb(road);EnqueuePaving(road);var ends=EntityManager.GetComponentData<Edge>(road);EnqueuePaving(ends.m_Start);EnqueuePaving(ends.m_End);
  }
 }
}

