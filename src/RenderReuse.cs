using System.Collections.Generic;
using Game.Common;
using Game.Net;
using Game.Rendering;
using Unity.Entities;
using UnityEngine;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 // A rebuild owns a bounded pool from its previous record. No cross-owner or
 // cross-category sharing: only entities actually retired by this work qualify.
 sealed class RenderReuse {
  internal Entity Owner;
  internal readonly HashSet<Entity> Eligible=new HashSet<Entity>(),Held=new HashSet<Entity>();
  internal readonly Dictionary<(Entity,bool),WorkQueue<Entity>> Paint=new Dictionary<(Entity,bool),WorkQueue<Entity>>();
  internal readonly HashSet<PavingSurfaceInstance> EligibleSurfaces=new HashSet<PavingSurfaceInstance>();
  internal readonly List<PavingSurfaceInstance> Surfaces=new List<PavingSurfaceInstance>();
 }
 readonly Dictionary<Entity,RenderReuse> renderReuse=new Dictionary<Entity,RenderReuse>();
 RenderReuse currentReuse;
 void BeginRenderReuse(Entity owner){
  if(renderReuse.TryGetValue(owner,out currentReuse))return;
  currentReuse=null;
  if((!IsRoad(owner)&&!SafeNode(owner))||!records.TryGetValue(owner,out var record)||EntityManager.HasBuffer<RemovedPaintChoice>(owner))return;
  var reuse=CreateRenderReuse(owner,record);
  renderReuse.Add(owner,reuse);currentReuse=reuse;
 }
 RenderReuse CreateRenderReuse(Entity owner,params Record[] recordsToReuse){
  if(EntityManager.HasBuffer<RemovedPaintChoice>(owner))return null;
  var reuse=new RenderReuse{Owner=owner};
  foreach(var record in recordsToReuse){if(record==null)continue;
  foreach(var e in record.Paint)if(Live(e)&&EntityManager.HasComponent<GeneratedPaint>(e)&&!EntityManager.HasComponent<Created>(e)&&
   !EntityManager.HasComponent<NodeLane>(e)&&!EntityManager.HasBuffer<CutRange>(e)&&!removedPaint.Contains(e)&&!suppressedWarnings.Contains(e)&&
   !EntityManager.HasComponent<Game.Tools.Hidden>(e))reuse.Eligible.Add(e);
  foreach(var surface in record.PavingSurfaces)reuse.EligibleSurfaces.Add(surface);
  }return reuse;
 }
 bool HoldRenderPaint(Entity e){
  var reuse=currentReuse;if(reuse==null||!reuse.Eligible.Contains(e))return false;
  if(reuse.Held.Add(e)){
   var key=(Prefab(e),EntityManager.HasComponent<Lane>(e));
   if(!reuse.Paint.TryGetValue(key,out var list))reuse.Paint[key]=list=new WorkQueue<Entity>();list.Enqueue(e);
  }
  return true;
 }
 bool TakeRenderPaint(Entity owner,Entity prefab,bool lane,out Entity entity){
  entity=Entity.Null;var reuse=currentReuse;
  if(reuse==null||reuse.Owner!=owner||!reuse.Paint.TryGetValue((prefab,lane),out var list))return false;
  while(list.Count>0){var e=list.Dequeue();reuse.Held.Remove(e);reuse.Eligible.Remove(e);
   // The old record already handed this entity to the pool. If it changed
   // between work slices, retirement still owns the native buffer detach.
   var parent=PaintParent(e);
   if(!Live(e)||!EntityManager.HasComponent<GeneratedPaint>(e)||EntityManager.HasComponent<Created>(e)||
      (lane||parent!=Entity.Null)&&parent!=owner){RetirePaint(e,owner);continue;}
   if(EntityManager.HasComponent<PaintRemovalGroup>(e))EntityManager.RemoveComponent<PaintRemovalGroup>(e);

   if(EntityManager.HasComponent<SignPiece>(e)){
    // A panel previously attached to a lamp may next be used on a standalone post.
    var sign=EntityManager.GetComponentData<SignPiece>(e);
    if(!lane&&parent!=Entity.Null&&sign.Kind==ManualDecalChoice.Modular&&ModularSignSpec.Mount(sign.Symbol)==1)
     EntityManager.RemoveComponent<Owner>(e);
    EntityManager.RemoveComponent<SignPiece>(e);
   }
   entity=e;return true;
  }return false;
 }
 void ReusedPaintChanged(Entity e){
  if(!EntityManager.HasComponent<Updated>(e))EntityManager.AddComponent<Updated>(e);
  DirtyBatch(e);QueuePaintRegistration(e);
 }
 bool HoldPavingSurface(PavingSurfaceInstance surface){
  if(currentReuse==null||!currentReuse.EligibleSurfaces.Remove(surface))return false;
  currentReuse.Surfaces.Add(surface);return true;
 }
 PavingSurfaceInstance TakePavingSurface(Material material,float lift,bool hard,bool pavingFinish){
  if(currentReuse==null)return null;
  var list=currentReuse.Surfaces;
  int selected=-1;
  for(int i=0;i<list.Count;i++){
   var surface=list[i];
   if(surface.Object==null||surface.Mesh==null||surface.Lift!=lift||surface.Hard!=hard)continue;
   if(surface.Material==material){selected=i;break;}
   if(selected<0&&pavingFinish&&IsPavingFinish(surface.Style))selected=i;
  }
  if(selected<0)return null;
  var result=list[selected];list.RemoveAt(selected);return result;
 }
 void FinishRenderReuse(Entity owner){
  if(!renderReuse.TryGetValue(owner,out var reuse))return;
  renderReuse.Remove(owner);FinishRenderReuse(reuse);
 }
 void FinishRenderReuse(RenderReuse reuse){
  if(reuse==null)return;
  var active=currentReuse;currentReuse=null;
  try{
   BeginPaintRetirement();
   try{foreach(var e in reuse.Held)RetirePaint(e,reuse.Owner);}
   finally{EndPaintRetirement();}
   foreach(var surface in reuse.Surfaces)surface.Dispose();
  }
  finally{if(active!=reuse)currentReuse=active;}
 }
 void ClearRenderReuse(){foreach(var owner in new List<Entity>(renderReuse.Keys))FinishRenderReuse(owner);currentReuse=null;}
}}
