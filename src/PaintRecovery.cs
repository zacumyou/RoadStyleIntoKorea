using System.Collections.Generic;
using Game.Common;
using Unity.Entities;
using Unity.Collections;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 readonly WorkQueue<(Entity Owner,long RecordId,int Kind)> paintAudit=new WorkQueue<(Entity,long,int)>();
 long lastAuditId;
 void QueueAudit(Dictionary<Entity,Record> source,int kind){
  foreach(var pair in source){
   var record=pair.Value;
   if(record.AuditId==0)record.AuditId=++lastAuditId;
   paintAudit.Enqueue((pair.Key,record.AuditId,kind));
  }
 }
 // Keep the main road/node audit in insertion order. Each sweep ends at the
 // generation present when it began, even if an owner is removed and recreated.
 readonly LinkedList<(Entity Owner,long Id)> mainAuditOwners=new LinkedList<(Entity,long)>();
 LinkedListNode<(Entity Owner,long Id)> mainAuditCursor;
 long mainAuditLimit;
 Record AddMainRecord(Entity owner){
  var record=new Record{AuditId=++lastAuditId};
  records.Add(owner,record);
  record.AuditNode=mainAuditOwners.AddLast((owner,record.AuditId));
  return record;
 }
 void RemoveMainRecord(Entity owner,Record record){
  var node=record.AuditNode;
  if(mainAuditCursor==node)mainAuditCursor=node.Next;
  mainAuditOwners.Remove(node);record.AuditNode=null;
  records.Remove(owner);
 }
 void BeginMainAudit(){mainAuditLimit=lastAuditId;mainAuditCursor=mainAuditOwners.First;}
 bool NextMainAudit(out (Entity Owner,long RecordId,int Kind) item){
  var node=mainAuditCursor;
  if(node==null||node.Value.Id>mainAuditLimit){mainAuditCursor=null;item=default;return false;}
  item=(node.Value.Owner,node.Value.Id,0);mainAuditCursor=node.Next;return true;
 }
 float nextPaintAudit;
 readonly WorkQueue<Entity> renderRepair=new WorkQueue<Entity>();
 readonly HashSet<Entity> renderRepairPending=new HashSet<Entity>();
 void RepairRenderBatches(){using(TestTrace.Measure("PaintRecovery.RepairRenderBatches")){
  for(int i=0;i<8&&renderRepair.Count>0;i++){
   var e=renderRepair.Dequeue();renderRepairPending.Remove(e);
   if(!Live(e)||EntityManager.HasComponent<Game.Tools.Hidden>(e)||EntityManager.HasComponent<Created>(e))continue;
   using(TestTrace.Measure("Sync.PaintRecovery"))EntityManager.CompleteAllTrackedJobs();
   // Native PreCullingSystem reserves zero for an unregistered entry (-1 is invalid).
   if(!EntityManager.HasComponent<Game.Rendering.CullingInfo>(e))EntityManager.AddComponentData(e,new Game.Rendering.CullingInfo());
   if(!EntityManager.HasBuffer<Game.Rendering.MeshBatch>(e))EntityManager.AddBuffer<Game.Rendering.MeshBatch>(e);
   if(!EntityManager.HasComponent<Updated>(e))EntityManager.AddComponent<Updated>(e);
   DirtyBatch(e);
  }
 }}
 void AuditPaint(){using(TestTrace.Measure("PaintRecovery.AuditPaint")){{
  if(!S.Enabled||restoreRequested||restoring||loadRestorePending)return;
  RepairRenderBatches();
  float now=UnityEngine.Time.realtimeSinceStartup;
  if(mainAuditCursor==null&&paintAudit.Count==0){
   if(now<nextPaintAudit)return;nextPaintAudit=now+30;
   BeginMainAudit();QueueAudit(approachRecords,1);QueueAudit(approachStopRecords,2);
   QueueAudit(manualRecords,3);QueueAudit(curbRecords,5);QueueAudit(guideRecords,4);
  }
  if(!NextMainAudit(out var item)){if(paintAudit.Count==0)return;item=paintAudit.Dequeue();}
  if(!Live(item.Owner)){
   if(TrackedStyleOwner(item.Owner)){using(TestTrace.Measure("Sync.PaintRecovery"))EntityManager.CompleteAllTrackedJobs();BeginPaintRetirement();try{var groups=new HashSet<long>();CollectDeletedFillGroups(item.Owner,groups);DirtyFillGroups(groups);FinishRenderReuse(item.Owner);ReleaseDeletedStyleOwner(item.Owner);}finally{EndPaintRetirement();}}
   return;
  }
  if(pending.Contains(item.Owner)||manualDirty.Contains(item.Owner)||curbDirty.Contains(item.Owner)||guideDirty.Contains(item.Owner)||approachPending.Contains(item.Owner)||approachStopsPending.Contains(item.Owner)||(approachWork!=null&&approachOwner==item.Owner))return;
  var dictionary=item.Kind==0?records:item.Kind==1?approachRecords:item.Kind==2?approachStopRecords:item.Kind==3?manualRecords:item.Kind==5?curbRecords:guideRecords;
  if(!dictionary.TryGetValue(item.Owner,out var current)||current.AuditId!=item.RecordId)return;
  if(item.Kind==3&&current.Sockets!=null&&IsRoad(item.Owner)&&SocketChanged(item.Owner,current.Sockets)){
   manualDirty.Add(item.Owner);return;
  }
  bool near=current.Paint.Count!=0&&LoadVisible(item.Owner);
  // Updated events repair normal changes immediately. A slow fallback sweep is
  // still needed for graphics resets that clear native indexes without Updated.
  // It is separate from edit work and registration remains bounded to 32/frame.
  int repaired=0;bool missing=false;
  foreach(var e in current.Paint){
   QueuePaintRegistration(e);
   if(!EntityManager.Exists(e)||EntityManager.HasComponent<Deleted>(e)){missing=true;continue;}
   if(!near||EntityManager.HasComponent<Game.Tools.Temp>(e)||EntityManager.HasComponent<Game.Tools.Hidden>(e)||EntityManager.HasComponent<Created>(e))continue;
   bool missingRender=!EntityManager.HasComponent<Game.Rendering.CullingInfo>(e)||!EntityManager.HasBuffer<Game.Rendering.MeshBatch>(e);
   if(missingRender&&renderRepairPending.Add(e)){renderRepair.Enqueue(e);repaired++;}
  }
  foreach(var surface in current.PavingSurfaces){
   if(surface.MissingGeometry){if(item.Kind==5)curbDirty.Add(item.Owner);else if(item.Kind==3)manualDirty.Add(item.Owner);else EnqueuePaving(item.Owner);break;}
  }
  if(current.SideRoadMarks!=null)foreach(var surface in current.SideRoadMarks.PavingSurfaces){
   if(surface.MissingGeometry){EnqueueEdgeOnly(item.Owner);break;}
  }
  if(MissingBundleSurface(current.EdgeBundle)||MissingBundleSurface(current.JoinBundle))EnqueueEdgeOnly(item.Owner);
  // Native regeneration can clear rendering tags without replacing the entity.
  foreach(var e in current.Hidden)if(Live(e)&&(!EntityManager.HasComponent<Game.Tools.Hidden>(e)||!EntityManager.HasComponent<OriginalPaintHidden>(e))){
   ProtectHidden(e);EntityManager.AddComponent<Game.Tools.Hidden>(e);EntityManager.AddComponent<OriginalPaintHidden>(e);DirtyBatch(e);
  }
  if(!missing)return;
  // Only repair the category already represented by this record. No new choices.
  if(item.Kind==1)approachPending.Add(item.Owner);
  else if(item.Kind==2)approachStopsPending.Add(item.Owner);
  else if(item.Kind==3)manualDirty.Add(item.Owner);
  else if(item.Kind==5)curbDirty.Add(item.Owner); else if(item.Kind==4)guideDirty.Add(item.Owner);
  else if(current.FullMarkings)EnqueueMarkings(item.Owner);
  else {
   if(MissingPaint(current.PavingPaint))EnqueuePaving(item.Owner);
   if(MissingPaint(current.CenterPaint))EnqueueCenterOnly(item.Owner);
   if(MissingPaint(current.CrossPaint))EnqueueCrossOnly(item.Owner);
   if(MissingPaint(current.EdgePaint)||MissingPaint(current.EdgeJoins))EnqueueEdgeOnly(item.Owner);
  }
 }}}
 static bool MissingBundleSurface(EdgeBundle bundle){
  if(bundle!=null)foreach(var surface in bundle.Visual.PavingSurfaces)if(surface.MissingGeometry)return true;
  return false;
 }
 bool MissingPaint(List<Entity> paint){foreach(var e in paint)if(!EntityManager.Exists(e)||EntityManager.HasComponent<Deleted>(e))return true;return false;}
}}
