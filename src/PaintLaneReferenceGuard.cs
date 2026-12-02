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
  void BeginPaintRetirement(){paintRetirementDepth++;}
  void EndPaintRetirement(){
   if(--paintRetirementDepth!=0)return;
   using(TestTrace.Measure("Paint.RetireBatch"))try{
    // Detach once per owner, preserving every native/unrelated buffer entry.
    foreach(var e in retiringPaint)if(EntityManager.Exists(e)){
     if(EntityManager.HasComponent<GeneratedPaint>(e)&&EntityManager.HasComponent<Owner>(e))retiringPaintOwners.Add(EntityManager.GetComponentData<Owner>(e).m_Owner);
     if(!EntityManager.HasComponent<Deleted>(e))retiringPaintLive.Add(e);
    }
    foreach(var owner in retiringPaintOwners){
     if(!EntityManager.Exists(owner))continue;
     if(EntityManager.HasBuffer<Game.Areas.SubArea>(owner)){var b=EntityManager.GetBuffer<Game.Areas.SubArea>(owner);int n=0;for(int i=0;i<b.Length;i++){var entry=b[i];if(retiringPaint.Contains(entry.m_Area))continue;if(i!=n)b[n]=entry;n++;}if(n!=b.Length)b.ResizeUninitialized(n);}
     if(EntityManager.HasBuffer<SubLane>(owner)){var b=EntityManager.GetBuffer<SubLane>(owner);int n=0;for(int i=0;i<b.Length;i++){var entry=b[i];if(retiringPaint.Contains(entry.m_SubLane))continue;if(i!=n)b[n]=entry;n++;}if(n!=b.Length)b.ResizeUninitialized(n);}
     if(EntityManager.HasBuffer<Game.Objects.SubObject>(owner)){var b=EntityManager.GetBuffer<Game.Objects.SubObject>(owner);int n=0;for(int i=0;i<b.Length;i++){var entry=b[i];if(retiringPaint.Contains(entry.m_SubObject))continue;if(i!=n)b[n]=entry;n++;}if(n!=b.Length)b.ResizeUninitialized(n);}
    }
    // No frame deferral: native lane systems must see all of these as Deleted now.
    if(retiringPaintLive.Count>0){var entities=new NativeArray<Entity>(retiringPaintLive.Count,Allocator.Temp);try{
     for(int i=0;i<entities.Length;i++)entities[i]=retiringPaintLive[i];
     EntityManager.AddComponent<Deleted>(entities);
#if RSIK_DIAGNOSTICS
     foreach(var entity in retiringPaintLive)TraceCrossingEntity("deleted",Entity.Null,entity,Entity.Null);
#endif
     TestTrace.Count("paint.retireRequested",entities.Length);
    }finally{entities.Dispose();}}
    TestTrace.Count("paint.retireBatches");TestTrace.Count("paint.retireOwnerScans",retiringPaintOwners.Count);
   }finally{retiringPaint.Clear();retiringPaintOwners.Clear();retiringPaintLive.Clear();}
  }
  void DetachPaint(Entity entity){
   if(!EntityManager.Exists(entity)||!EntityManager.HasComponent<GeneratedPaint>(entity)||!EntityManager.HasComponent<Owner>(entity))return;
   var owner=EntityManager.GetComponentData<Owner>(entity).m_Owner;
   if(EntityManager.HasBuffer<Game.Areas.SubArea>(owner)){var areas=EntityManager.GetBuffer<Game.Areas.SubArea>(owner);for(int i=areas.Length-1;i>=0;i--)if(areas[i].m_Area==entity)areas.RemoveAt(i);}
   if(EntityManager.HasBuffer<SubLane>(owner)){var lanes=EntityManager.GetBuffer<SubLane>(owner);for(int i=lanes.Length-1;i>=0;i--)if(lanes[i].m_SubLane==entity)lanes.RemoveAt(i);}
   if(EntityManager.HasBuffer<Game.Objects.SubObject>(owner)){var objects=EntityManager.GetBuffer<Game.Objects.SubObject>(owner);for(int i=objects.Length-1;i>=0;i--)if(objects[i].m_SubObject==entity)objects.RemoveAt(i);}
  }
  void RetirePaint(Entity entity){
   if(!EntityManager.Exists(entity))return;
   if(currentReuse!=null&&!EntityManager.HasComponent<Deleted>(entity)&&HoldRenderPaint(entity))return;
   removedPaint.Remove(entity);suppressedWarnings.Remove(entity);
   if(paintRetirementDepth>0){retiringPaint.Add(entity);return;}
   DetachPaint(entity);
   if(!EntityManager.HasComponent<Deleted>(entity)){TestTrace.Count("paint.retireRequested");EntityManager.AddComponent<Deleted>(entity);
#if RSIK_DIAGNOSTICS
    TraceCrossingEntity("deleted",Entity.Null,entity,Entity.Null);
#endif
   }
  }
 }
}

