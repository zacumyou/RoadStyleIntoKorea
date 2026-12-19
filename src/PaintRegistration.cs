using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Game.Rendering;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 // Verify the spatial entry itself, not camera visibility or an empty MeshBatch.
 // Native culling is allowed to evict batches for offscreen objects.
 readonly WorkQueue<Entity> paintRegistration=new WorkQueue<Entity>();
 readonly HashSet<Entity> paintRegistrationPending=new HashSet<Entity>();
 EntityQuery changedPaintRegistration;
 void CreatePaintRegistrationQuery(){
  changedOverrides=GetEntityQuery(new EntityQueryDesc{
   All=new[]{ComponentType.ReadOnly<Overridden>(),ComponentType.ReadOnly<Updated>(),ComponentType.ReadOnly<Game.Objects.Transform>()},
   None=new[]{ComponentType.ReadOnly<Deleted>(),ComponentType.ReadOnly<Game.Tools.Temp>(),ComponentType.ReadOnly<Game.Tools.Hidden>()}});
  changedPaintRegistration=GetEntityQuery(new EntityQueryDesc{
  All=new[]{ComponentType.ReadOnly<GeneratedPaint>(),ComponentType.ReadOnly<Updated>()},
  None=new[]{ComponentType.ReadOnly<Deleted>(),ComponentType.ReadOnly<Game.Tools.Temp>()}});}
 void QueuePaintRegistration(Entity e){if(paintRegistrationPending.Add(e))paintRegistration.Enqueue(e);}
 void CheckPaintRegistration(){using(TestTrace.Measure("PaintRegistration.CheckPaintRegistration")){
  if(saving||!ready||S==null||!S.Enabled)return;
  QueueAttachmentChecks();
  if(!changedPaintRegistration.IsEmptyIgnoreFilter)using(var changes=changedPaintRegistration.ToEntityArray(Unity.Collections.Allocator.Temp))foreach(var e in changes)QueuePaintRegistration(e);
  if(paintRegistration.Count==0)return;
  var nets=World.GetExistingSystemManaged<Game.Net.SearchSystem>();
  var objects=World.GetExistingSystemManaged<Game.Objects.SearchSystem>();
  if(nets==null||objects==null)return;
  Colossal.Collections.NativeQuadTree<Entity,QuadTreeBoundsXZ> laneTree=default,objectTree=default;
  bool laneRead=false,objectRead=false,laneWrite=false,objectWrite=false,synchronized=false;
  int queued=paintRegistration.Count,inspected=0,repairs=0,spatialEdits=0;
  for(int i=0;i<32&&paintRegistration.Count>0;i++){
   var e=paintRegistration.Dequeue();paintRegistrationPending.Remove(e);
   bool loose=CheckLoose(e);
   if(!Live(e))continue;
   bool host=!loose&&!EntityManager.HasComponent<GeneratedPaint>(e);
   if(removedPaint.Contains(e)||suppressedWarnings.Contains(e)||hiddenOwners.Contains(e))continue;
   if(EntityManager.HasComponent<Owner>(e)){var owner=EntityManager.GetComponentData<Owner>(e).m_Owner;if(!Live(owner)||EntityManager.HasComponent<Game.Tools.Hidden>(owner)&&!previewVisibleOwners.Contains(owner))continue;}
   if(host){
    if(!RestorePole(e))continue;
    DirtyBatch(e);
   }
   var prefab=Prefab(e);bool lane=EntityManager.HasComponent<Lane>(e);
   if(!lane&&!host&&!loose)RepairDecalHeight(e);
   Bounds3 bounds;int lod;BoundsMask mask=BoundsMask.Debug|BoundsMask.NotOverridden;
   if(lane&&EntityManager.HasComponent<Curve>(e)&&EntityManager.HasComponent<NetLaneGeometryData>(prefab)){
    var data=EntityManager.GetComponentData<NetLaneGeometryData>(prefab);var curve=EntityManager.GetComponentData<Curve>(e);
    bounds=MathUtils.Expand(MathUtils.Bounds(curve.m_Bezier),data.m_Size.xyx*.5f);lod=data.m_MinLod;
    if(curve.m_Length>.1f)mask|=CommonUtils.GetBoundsMask(data.m_GameLayers);
   }else if(!lane&&EntityManager.HasComponent<Game.Objects.Transform>(e)&&EntityManager.HasComponent<ObjectGeometryData>(prefab)){
    var data=EntityManager.GetComponentData<ObjectGeometryData>(prefab);var transform=EntityManager.GetComponentData<Game.Objects.Transform>(e);
    bounds=Game.Objects.ObjectUtils.CalculateBounds(transform.m_Position,transform.m_Rotation,data);lod=data.m_MinLod;
    mask|=CommonUtils.GetBoundsMask(data.m_Layers);
    if((data.m_Flags&Game.Objects.GeometryFlags.WalkThrough)==0)mask|=BoundsMask.NotWalkThrough;
   }else continue;
   // A not-yet-initialized prefab is retried by the existing record audit.
   if((mask&BoundsMask.AllLayers)==0||!math.all(math.isfinite(bounds.min))||!math.all(math.isfinite(bounds.max)))continue;
   // Fetch only the tree needed by eligible work, after all skip conditions.
   if(lane&&!laneRead){laneTree=nets.GetLaneSearchTree(true,out var jobs);using(TestTrace.Measure("Registration.WaitLaneTree"))jobs.Complete();laneRead=true;TestTrace.Count("registration.laneRead");}
   if(!lane&&!objectRead){objectTree=objects.GetStaticSearchTree(true,out var jobs);using(TestTrace.Measure("Registration.WaitObjectTree"))jobs.Complete();objectRead=true;TestTrace.Count("registration.objectRead");}
   var tree=lane?laneTree:objectTree;
   inspected++;bool found=tree.TryGet(e,out var previous);
   bool overridden=host||EntityManager.HasComponent<Overridden>(e),hidden=EntityManager.HasComponent<Game.Tools.Hidden>(e);
   bool hasCulling=EntityManager.HasComponent<CullingInfo>(e),hasBatch=EntityManager.HasBuffer<MeshBatch>(e);
   var bits=BoundsMask.AllLayers|BoundsMask.NotOverridden;
   // Keep the native pole's collision volume, layer modifiers and LOD intact.
   if(host&&found){
    bounds=previous.m_Bounds;lod=previous.m_MinLod;
    mask|=previous.m_Mask;
   }
   bool mismatch=!found||(previous.m_Mask&bits)!=(mask&bits)||!previous.m_Bounds.Equals(bounds)||previous.m_MinLod!=lod;
   bool updated=EntityManager.HasComponent<Updated>(e);
   var check=new PaintRegistrationCheck(found,mismatch,overridden||hidden,hasCulling,hasBatch,updated);
   bool staleCulling=check.CheckCulling&&(EntityManager.GetComponentData<CullingInfo>(e).m_Mask&BoundsMask.AllLayers)!=(mask&BoundsMask.AllLayers);
   if(!check.RepairRequired&&!staleCulling)continue;
   if(host||loose)TestTrace.Event("ATTACHMENT_RENDER",$"entity={e} prefab={prefab} host={host} overridden={overridden} tree={check.Tree} culling={hasCulling} batch={hasBatch}");
   repairs++;if(!synchronized){using(TestTrace.Measure("Sync.PaintRegistration"))EntityManager.CompleteAllTrackedJobs();synchronized=true;}
   if(check.Tree!=PaintTreeEdit.None){
    if(lane&&!laneWrite){laneTree=nets.GetLaneSearchTree(false,out var jobs);using(TestTrace.Measure("Registration.WaitLaneWriter"))jobs.Complete();laneWrite=true;}
    if(!lane&&!objectWrite){objectTree=objects.GetStaticSearchTree(false,out var jobs);using(TestTrace.Measure("Registration.WaitObjectWriter"))jobs.Complete();objectWrite=true;}
    tree=lane?laneTree:objectTree;
   }
   // Mod-owned paint is an explicit overlay, not a removable roadside prop.
   // Intentional removals and deleted roads were excluded above.
   if(overridden&&!host)EntityManager.RemoveComponent<Overridden>(e);
   if(hidden&&!host&&!loose)EntityManager.RemoveComponent<Game.Tools.Hidden>(e);
   if(!hasCulling)EntityManager.AddComponent<CullingInfo>(e);
   if(!hasBatch)EntityManager.AddBuffer<MeshBatch>(e);
   if(check.Tree!=PaintTreeEdit.None){
    spatialEdits++;
    var entry=new QuadTreeBoundsXZ(bounds,mask,lod);
    if(check.Tree==PaintTreeEdit.Add)tree.Add(e,entry);else tree.Update(e,entry);
   }
   // Re-issuing Updated every time a pole overlaps its socket would restart
   // collision resolution. Restore just its rendering layers and dirty the batch.
   if((host||loose)&&hasCulling){
    var info=EntityManager.GetComponentData<CullingInfo>(e);
    info.m_Mask|=mask&bits;
    EntityManager.SetComponentData(e,info);
   }
   if(!updated&&!host&&!loose)EntityManager.AddComponent<Updated>(e);
   if(!host)DirtyBatch(e);
  }
  CountRegistration(queued,inspected,repairs,spatialEdits);
  // Synchronous writes are finished; publish that state to native readers.
  if(laneWrite)nets.AddLaneSearchTreeWriter(default);if(objectWrite)objects.AddStaticSearchTreeWriter(default);
 }}
}}
