using System.Collections.Generic;
using Unity.Entities;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 readonly Dictionary<Entity,ManualDecalChoice[]> colorManualChoices=new Dictionary<Entity,ManualDecalChoice[]>();
 readonly ManualColorInputs colorInputs=new ManualColorInputs();
 readonly List<Entity> manualDeferredScratch=new List<Entity>();
 bool TickManual(){
  if(drawnWork!=null)manualDirty.Add(drawnWorkOwner);
  if(manualDirty.Count==0)return false;
  // A deferred prerequisite cannot be admitted while this owner is marked
  // manual-dirty. Return those decals to admission before selecting ready work.
  if(progressiveLoad){
   manualDeferredScratch.Clear();foreach(var e in manualDirty)if(deferredLoad.TryGetValue(e,out int mask)&&LoadBudgetPolicy.ManualDependency(mask))manualDeferredScratch.Add(e);
   foreach(var e in manualDeferredScratch){manualDirty.Remove(e);DeferLoad(e,64);}manualDeferredScratch.Clear();
  }
  Entity owner;bool resumed=false;
  if(drawnWork!=null){
   owner=drawnWorkOwner;
   if(HoldingMove(owner))return false;
   string invalid;using(TestTrace.Measure("DrawnWork.Validate"))invalid=DrawnWorkInvalidReason();
   string reason=invalid??(StagedDependencyPending(owner)?"staged-dependency":ManualLoadDependenciesPending(owner)?"manual-dependency":AwaitingTopology(owner)?"topology-pending":null);
   if(reason!=null){
    using(RuntimeCostTrace.Measure("DrawnCancelSync"))using(TestTrace.Measure("Sync.DrawnCancel"))EntityManager.CompleteAllTrackedJobs();
    ReleaseManual(owner,reason);manualDirty.Add(owner);return true;
   }
   if(!RecordRegistered(manualRecords,owner)){
    if(drawnRegistrationWait==0)drawnRegistrationWait=System.Diagnostics.Stopwatch.GetTimestamp();TestTrace.Count("manual.drawnRegistrationBlocked");return false;
   }
   using(RuntimeCostTrace.Measure("DrawnResumeSync"))using(TestTrace.Measure("Sync.DrawnResume"))EntityManager.CompleteAllTrackedJobs();
   try{if(AdvanceDrawnWork())return true;resumed=true;}
   catch(System.Exception error){TestTrace.Event("ERROR","DrawnLineWork: "+error);ReleaseManual(owner,"step-error");manualDirty.Remove(owner);return true;}
  }else{
   owner=ReadyOwner(manualDirty,e=>!StagedDependencyPending(e)&&!ManualLoadDependenciesPending(e)&&RecordRegistered(manualRecords,e));if(owner==Entity.Null)return false;
  }
  if(!resumed){
   manualGeometryChanged=false;bool processed=TickManualCore(owner);if(!processed)return false;
   if(drawnWork!=null){manualDirty.Add(owner);return true;}
  }
  colorInputs.Begin();
  if(Live(owner)&&EntityManager.HasBuffer<ManualDecalChoice>(owner)){
   var buffer=EntityManager.GetBuffer<ManualDecalChoice>(owner,true);
   for(int i=0;i<buffer.Length;i++)colorInputs.Include(buffer[i]);
  }
  colorManualChoices.TryGetValue(owner,out var previous);
  bool refresh=colorInputs.Finish(previous,manualGeometryChanged,out var next);
  if(next!=previous){
   if(next==null)colorManualChoices.Remove(owner);else colorManualChoices[owner]=next;
  }
  if(refresh){
   // Authored color curves can cross several roads while belonging to a node.
   // Rebuild only owners whose actual connected coverage includes the edited road.
   using(var query=EntityManager.CreateEntityQuery(Unity.Entities.ComponentType.ReadOnly<DrawnLineChoice>()))
   using(var entities=query.ToEntityArray(Unity.Collections.Allocator.Temp))foreach(var candidate in entities){
    if(candidate==owner||!HasColorGuide(candidate))continue;
    if(ColorGuideOwners(candidate,ChoiceBuffer<DrawnLineChoice>(candidate)).Contains(owner))manualDirty.Add(candidate);
   }
  }
  return true;
 }
}}
