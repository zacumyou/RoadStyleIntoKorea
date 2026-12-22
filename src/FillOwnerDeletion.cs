using System.Collections.Generic;
using Game;
using Game.Common;
using Unity.Collections;
using Unity.Entities;
namespace RoadStyleIntoKorea {
 public partial class FillOwnerDeletionSystem:GameSystemBase {
  EntityQuery deleted;
  protected override void OnCreate(){base.OnCreate();deleted=GetEntityQuery(new EntityQueryDesc{
   All=new[]{ComponentType.ReadOnly<Deleted>()},Any=new[]{ComponentType.ReadOnly<Game.Net.Edge>(),ComponentType.ReadOnly<Game.Net.Node>()},None=new[]{ComponentType.ReadOnly<Game.Tools.Temp>()}});}
  protected override void OnUpdate(){
   if(deleted.IsEmptyIgnoreFilter)return;
   var styles=World.GetExistingSystemManaged<StyleSystem>();if(styles==null)return;
   using(TestTrace.Measure("FillDelete.Retire"))using(var owners=deleted.ToEntityArray(Allocator.Temp))styles.RetireDeletedFillOwners(owners);
  }
 }
 public partial class StyleSystem {
  HashSet<Entity> lastFillGroupOwners=new HashSet<Entity>(),currentFillGroupOwners=new HashSet<Entity>();
  readonly HashSet<Entity> retiredFillAnchors=new HashSet<Entity>();
  readonly HashSet<long> retiredFillGroups=new HashSet<long>();
  readonly List<Entity> retiredStyleOwners=new List<Entity>();
  // PostTool catches bulldozing; Modification4 catches deletion from network updates.
  // Do this before native LaneSystem reads sublanes, not in Modification5.
  internal void RetireDeletedFillOwners(NativeArray<Entity> owners){
   if(saving)return;var deleted=currentFillGroupOwners;deleted.Clear();foreach(var owner in owners)deleted.Add(owner);
   bool editing=false;if(fillEdit!=null)foreach(var edge in fillEdit.Edges)if(deleted.Contains(edge.Owner)){editing=true;break;}
   
   manualFillPoints.RemoveAll(point=>deleted.Contains(point.Owner));
   var affected=retiredFillAnchors;affected.Clear();
   var groups=retiredFillGroups;groups.Clear();
   foreach(var owner in deleted){
    if(!lastFillGroupOwners.Contains(owner))CollectDeletedFillGroups(owner,groups);
    if(fillBoundaries.TryGet(owner,out var visuals))foreach(var visual in visuals)affected.Add(visual.Anchor);
   }
   DirtyFillGroups(groups);
   currentFillGroupOwners=lastFillGroupOwners;lastFillGroupOwners=deleted;
   if(drawnWork!=null&&deleted.Contains(drawnWorkOwner))affected.Add(drawnWorkOwner);
   var styled=retiredStyleOwners;styled.Clear();foreach(var owner in deleted)if(TrackedStyleOwner(owner)||ownerWork.ContainsKey(owner)||nativeSideRoadCuts.ContainsKey(owner)||nativePavingBindings.ContainsKey(owner)||nodeSideRoadCuts.ContainsKey(owner)||nodeCutsByRoad.TryGet(owner,out _))styled.Add(owner);
   if(affected.Count==0&&!editing&&styled.Count==0)return;
   // Discovery reads ECS via its synchronized query/buffer APIs. Only retirement
   // mutates native buffers and renderer state and needs the explicit global fence.
   using(TestTrace.Measure("FillDelete.Sync"))EntityManager.CompleteAllTrackedJobs();
   TestTrace.Event("FILL_DELETE_EARLY",$"deletedOwners={deleted.Count} affectedRecords={affected.Count} preview={editing} styledOwners={styled.Count} stage=before-native-lanes");
   BeginPaintRetirement();try{
    if(editing)CancelFillEditNow();
    // A subsequent deletion may have no fill, but still owns automatic paint,
    // staged work and composition aliases. Retire those before native consumers too.
    foreach(var owner in styled){FinishRenderReuse(owner);ReleaseDeletedStyleOwner(owner);}
    foreach(var anchor in affected){
     if(!Live(anchor)){if(drawnWork!=null&&drawnWorkOwner==anchor)ReleaseManual(anchor,"owner-delete-early");continue;}
     if(drawnWork!=null&&drawnWorkOwner==anchor)ReleaseManual(anchor,"owner-delete-early");
     else if(manualRecords.TryGetValue(anchor,out var record)){
      for(int i=record.Fills.Count-1;i>=0;i--){
       var visual=record.Fills[i];if(!visual.BoundaryOwners.Overlaps(deleted))continue;
       ReleaseFillVisual(visual);record.Fills.RemoveAt(i);
      }
     }
     manualDirty.Add(anchor);
    }
   }finally{EndPaintRetirement();}
   fillPreview.Clear();fillRevision=-1;
   TestTrace.Event("FILL_DELETE_RETIRED",$"records={affected.Count} styledOwners={styled.Count}");
  }
 }
}
