using System;
using System.Collections.Generic;
using System.Reflection;
using Colossal.Collections;
using Colossal.Mathematics;
using Game;
using Game.Common;
using Game.Prefabs;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
namespace RoadStyleIntoKorea {
 // GroundHeight BoundsFindJob.ObjectIterator indexes PrefabRef without an existence
 // check. Only remove invalid index entries, never their objects or transport data.
 public partial class ObjectSearchLifetimeGuard:GameSystemBase {
  FieldInfo readyField,depsField;
  Game.Simulation.GroundHeightSystem heights;
  Game.Objects.SearchSystem search;
  EntityQuery deletedObjects;
  readonly HashSet<Entity> invalid=new HashSet<Entity>();
  protected override void OnCreate(){
   base.OnCreate();search=World.GetOrCreateSystemManaged<Game.Objects.SearchSystem>();
   heights=World.GetOrCreateSystemManaged<Game.Simulation.GroundHeightSystem>();
   const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
   readyField=typeof(Game.Simulation.GroundHeightSystem).GetField("m_ReadyUpdates",flags);
   depsField=typeof(Game.Simulation.GroundHeightSystem).GetField("m_UpdateDeps",flags);
   if(readyField?.FieldType!=typeof(NativeList<Bounds2>)||depsField?.FieldType!=typeof(JobHandle)){
    readyField=depsField=null;TestTrace.Event("OBJECT_TREE_GUARD","height bounds API unavailable; deletion guard only");
   }
   deletedObjects=GetEntityQuery(ComponentType.ReadOnly<Game.Objects.Object>(),ComponentType.ReadOnly<Game.Objects.Static>(),ComponentType.ReadOnly<Deleted>());
  }
  struct InvalidObjects:INativeQuadTreeIterator<Entity,QuadTreeBoundsXZ>,IUnsafeQuadTreeIterator<Entity,QuadTreeBoundsXZ>{
   internal Bounds2 Bounds;internal EntityManager Manager;internal HashSet<Entity> Invalid;internal int Visited;
   public bool Intersect(QuadTreeBoundsXZ b)=>MathUtils.Intersect(b.m_Bounds.xz,Bounds);
   public void Iterate(QuadTreeBoundsXZ b,Entity e){if(!Intersect(b))return;Visited++;if(!Manager.Exists(e)||!Manager.HasComponent<PrefabRef>(e)||Manager.HasComponent<Deleted>(e))Invalid.Add(e);}
  }
  protected override void OnUpdate(){
   using(TestTrace.Measure("ObjectTree.HeightGuard")){
    if(readyField==null)return;
    ((JobHandle)depsField.GetValue(heights)).Complete();
    var bounds=(NativeList<Bounds2>)readyField.GetValue(heights);
    if(!bounds.IsCreated||bounds.Length==0)return;
    var tree=search.GetStaticSearchTree(false,out var deps);deps.Complete();
    EntityManager.CompleteAllTrackedJobs();invalid.Clear();int visited=0;
    // Match the exact native work bounds. No every-frame whole-city scan.
    for(int i=0;i<bounds.Length;i++){
     var iterator=new InvalidObjects{Bounds=bounds[i],Manager=EntityManager,Invalid=invalid};tree.Iterate(ref iterator);visited+=iterator.Visited;
    }
    foreach(var e in invalid){Trace(e,"height-ready");tree.TryRemove(e);}
    search.AddStaticSearchTreeWriter(default);
    TestTrace.Count("objectTree.heightVisited",visited);TestTrace.Count("objectTree.heightRemoved",invalid.Count);
   }
  }
  internal void BeforeCleanup(){
   if(deletedObjects.IsEmptyIgnoreFilter)return;
   using(TestTrace.Measure("ObjectTree.BeforeCleanup")){
    var tree=search.GetStaticSearchTree(false,out var deps);deps.Complete();EntityManager.CompleteAllTrackedJobs();
    using(var entities=deletedObjects.ToEntityArray(Allocator.Temp))foreach(var e in entities){
     bool indexed=tree.TryGet(e,out var bounds);
     // Capture the identity before CleanUpSystem physically destroys the entity.
     if(indexed||EntityManager.HasComponent<Game.Routes.BusStop>(e)){Trace(e,"cleanup indexed="+indexed);}
     if(indexed){tree.TryRemove(e);TestTrace.Count("objectTree.deletedRemoved");}
    }
    search.AddStaticSearchTreeWriter(default);
   }
  }
  void Trace(Entity e,string stage){
   bool exists=EntityManager.Exists(e);string prefab="missing";Entity owner=Entity.Null;
   if(exists){
    if(EntityManager.HasComponent<Owner>(e))owner=EntityManager.GetComponentData<Owner>(e).m_Owner;
    if(EntityManager.HasComponent<PrefabRef>(e)){
     var pe=EntityManager.GetComponentData<PrefabRef>(e).m_Prefab;prefab=pe.ToString();
     var ps=World.GetExistingSystemManaged<PrefabSystem>();if(ps!=null&&ps.TryGetPrefab<PrefabBase>(pe,out var p)&&p!=null)prefab=p.name;
    }
   }
   TestTrace.Event("OBJECT_TREE_LIFETIME",$"stage={stage} entity={e} exists={exists} prefab={prefab} owner={owner} busStop={exists&&EntityManager.HasComponent<Game.Routes.BusStop>(e)} rsikPaint={exists&&EntityManager.HasComponent<GeneratedPaint>(e)}");
  }
 }
 public partial class ObjectSearchCleanupGuard:GameSystemBase {
  protected override void OnUpdate()=>World.GetExistingSystemManaged<ObjectSearchLifetimeGuard>()?.BeforeCleanup();
 }
}
