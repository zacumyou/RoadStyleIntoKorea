using System.Collections.Generic;
using Game;
using Game.Common;
using Game.Net;
using Unity.Collections;
using Unity.Entities;
namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  int paintRetirementDepth;
  readonly HashSet<Entity> retiringPaint=new HashSet<Entity>(),retiringPaintOwners=new HashSet<Entity>();
  readonly List<Entity> retiringPaintLive=new List<Entity>();
  readonly Dictionary<Entity,Entity> retirementSources=new Dictionary<Entity,Entity>();
  Entity PaintParent(Entity e)=>EntityManager.Exists(e)&&EntityManager.HasComponent<Owner>(e)?EntityManager.GetComponentData<Owner>(e).m_Owner:Entity.Null;
  void BeginPaintRetirement(){paintRetirementDepth++;}
  void EndPaintRetirement(){
   if(--paintRetirementDepth!=0)return;
   using(TestTrace.Measure("Paint.RetireBatch"))try{
    // Detach once per owner, preserving every native/unrelated buffer entry.
#if RSIK_DIAGNOSTICS
    var journal=TestTrace.RetirementActive?new System.Text.StringBuilder():null;
#endif
    foreach(var e in retiringPaint){
     bool exists=EntityManager.Exists(e);
     bool generated=exists&&EntityManager.HasComponent<GeneratedPaint>(e);
     var owner=PaintParent(e);retirementSources.TryGetValue(e,out var original);
     var createdBy=generated?EntityManager.GetComponentData<GeneratedPaint>(e).CreationOwner:Entity.Null;
     bool delete=generated&&!EntityManager.HasComponent<Deleted>(e);
#if RSIK_DIAGNOSTICS
     journal?.Append("entity=").Append(e).Append(" recordOwner=").Append(original).Append(" owner=").Append(owner)
      .Append(" creationOwner=").Append(createdBy).Append(" generatedPaint=").Append(generated).Append(" action=").Append(delete?"markDeleted":exists&&!generated?"skipUnmarked":"detachOnly").AppendLine();
#endif
     if(!exists||generated){
      if(createdBy!=Entity.Null)retiringPaintOwners.Add(createdBy);
      if(owner!=Entity.Null)retiringPaintOwners.Add(owner);
     }
     if(delete)retiringPaintLive.Add(e);
    }
#if RSIK_DIAGNOSTICS
    if(journal!=null&&journal.Length>0)TestTrace.RetirementJournal(journal);
#endif
    retiringPaint.RemoveWhere(e=>EntityManager.Exists(e)&&!EntityManager.HasComponent<GeneratedPaint>(e));
    foreach(var owner in retiringPaintOwners){
     if(!EntityManager.Exists(owner))continue;
     if(EntityManager.HasBuffer<Game.Areas.SubArea>(owner)){var b=EntityManager.GetBuffer<Game.Areas.SubArea>(owner);int n=0;for(int i=0;i<b.Length;i++){var entry=b[i];if(retiringPaint.Contains(entry.m_Area))continue;if(i!=n)b[n]=entry;n++;}if(n!=b.Length)b.ResizeUninitialized(n);}
     if(EntityManager.HasBuffer<SubLane>(owner)){var b=EntityManager.GetBuffer<SubLane>(owner);int n=0;for(int i=0;i<b.Length;i++){var entry=b[i];if(retiringPaint.Contains(entry.m_SubLane))continue;if(i!=n)b[n]=entry;n++;}if(n!=b.Length)b.ResizeUninitialized(n);}
     if(EntityManager.HasBuffer<Game.Objects.SubObject>(owner)){var b=EntityManager.GetBuffer<Game.Objects.SubObject>(owner);int n=0;for(int i=0;i<b.Length;i++){var entry=b[i];if(retiringPaint.Contains(entry.m_SubObject))continue;if(i!=n)b[n]=entry;n++;}if(n!=b.Length)b.ResizeUninitialized(n);}
    }
    // No frame deferral: native lane systems must see all of these as Deleted now.
    if(retiringPaintLive.Count==1){EntityManager.AddComponent<Deleted>(retiringPaintLive[0]);TestTrace.Count("paint.retireRequested");
#if RSIK_DIAGNOSTICS
     TraceCrossingEntity("deleted",Entity.Null,retiringPaintLive[0],Entity.Null);
#endif
    }else if(retiringPaintLive.Count>0){var entities=new NativeArray<Entity>(retiringPaintLive.Count,Allocator.Temp);try{
     for(int i=0;i<entities.Length;i++)entities[i]=retiringPaintLive[i];
     EntityManager.AddComponent<Deleted>(entities);
#if RSIK_DIAGNOSTICS
     foreach(var entity in retiringPaintLive)TraceCrossingEntity("deleted",Entity.Null,entity,Entity.Null);
#endif
     TestTrace.Count("paint.retireRequested",entities.Length);
    }finally{entities.Dispose();}}
    TestTrace.Count("paint.retireBatches");TestTrace.Count("paint.retireOwnerScans",retiringPaintOwners.Count);
   }finally{retirementSources.Clear();retiringPaint.Clear();retiringPaintOwners.Clear();retiringPaintLive.Clear();}
  }
  void DetachPaint(Entity entity){
   if(!EntityManager.Exists(entity)||!EntityManager.HasComponent<GeneratedPaint>(entity)||!EntityManager.HasComponent<Owner>(entity))return;
   var owner=EntityManager.GetComponentData<Owner>(entity).m_Owner;
   if(EntityManager.HasBuffer<Game.Areas.SubArea>(owner)){var areas=EntityManager.GetBuffer<Game.Areas.SubArea>(owner);for(int i=areas.Length-1;i>=0;i--)if(areas[i].m_Area==entity)areas.RemoveAt(i);}
   if(EntityManager.HasBuffer<SubLane>(owner)){var lanes=EntityManager.GetBuffer<SubLane>(owner);for(int i=lanes.Length-1;i>=0;i--)if(lanes[i].m_SubLane==entity)lanes.RemoveAt(i);}
   if(EntityManager.HasBuffer<Game.Objects.SubObject>(owner)){var objects=EntityManager.GetBuffer<Game.Objects.SubObject>(owner);for(int i=objects.Length-1;i>=0;i--)if(objects[i].m_SubObject==entity)objects.RemoveAt(i);}
  }
  void RetirePaint(Entity entity,Entity recordOwner=default){
   if(currentReuse!=null&&Live(entity)&&HoldRenderPaint(entity))return;
   removedPaint.Remove(entity);suppressedWarnings.Remove(entity);
   if(recordOwner!=Entity.Null){
    retirementSources[entity]=recordOwner;
    retiringPaintOwners.Add(recordOwner);
   }
   if(paintRetirementDepth>0){
    var queuedOwner=PaintParent(entity);
    if(queuedOwner!=Entity.Null)retiringPaintOwners.Add(queuedOwner);
   }
   retiringPaint.Add(entity);
   if(paintRetirementDepth==0){BeginPaintRetirement();EndPaintRetirement();}
  }
 }
}
