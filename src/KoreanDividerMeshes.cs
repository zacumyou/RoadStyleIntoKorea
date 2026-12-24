using System.Collections.Generic;
using Game.Net;
using Game.Prefabs;
using Unity.Collections;
using Unity.Entities;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  readonly Dictionary<Entity,Entity> originalDividerMeshes=new Dictionary<Entity,Entity>();
  Entity koreanDividerMesh;
  int dividerRevision=-1;
  float nextDividerCheck;
  readonly HashSet<Entity> dividerChanges=new HashSet<Entity>(),dividerTargets=new HashSet<Entity>();
  readonly List<Entity> droppedDividers=new List<Entity>();

  void RefreshDividerBatches(HashSet<Entity> changed){
   if(changed.Count==0)return;
   using(var query=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Game.Net.Curve>(),ComponentType.ReadOnly<PrefabRef>()))
   using(var lanes=query.ToEntityArray(Allocator.Temp)){
    foreach(var lane in lanes)if(changed.Contains(Prefab(lane)))DirtyBatch(lane);
   }
  }

  void RevertDivider(Entity key){
   if(!EntityManager.HasBuffer<SubMesh>(key))return;
   var meshes=EntityManager.GetBuffer<SubMesh>(key);
   if(meshes.Length!=1||meshes[0].m_SubMesh!=koreanDividerMesh)return;
   var mesh=meshes[0];var original=originalDividerMeshes[key];
   if(mesh.m_SubMesh==original)return;
   mesh.m_SubMesh=original;meshes[0]=mesh;dividerChanges.Add(key);
  }
  void RestoreDividerMeshes(){
   dividerChanges.Clear();
   foreach(var key in originalDividerMeshes.Keys)RevertDivider(key);
   originalDividerMeshes.Clear();koreanDividerMesh=Entity.Null;dividerRevision=-1;nextDividerCheck=0;
   RefreshDividerBatches(dividerChanges);
  }
  void UpdateDividerMeshes(){
   if(!S.KoreanDivider||!S.Enabled||restoreRequested||restoring){
    if(dividerRevision!=-1)RestoreDividerMeshes();
    return;
   }
   float now=UnityEngine.Time.realtimeSinceStartup;
   if(assets.Named.Count==0||(dividerRevision==assets.DividerRevision&&now<nextDividerCheck))return;
   nextDividerCheck=now+1;dividerRevision=assets.DividerRevision;
   var replacement=assets.Get(DrawnLinePolicy.Assets[DrawnLinePolicy.UrbanDivider]);
   Entity target=Entity.Null;
   if(replacement!=Entity.Null&&EntityManager.HasBuffer<SubMesh>(replacement)){
    var source=EntityManager.GetBuffer<SubMesh>(replacement,true);
    if(source.Length==1)target=source[0].m_SubMesh;
   }
   dividerTargets.Clear();dividerChanges.Clear();droppedDividers.Clear();
   if(target!=Entity.Null&&EntityManager.Exists(target))
    foreach(var key in assets.Dividers.Values)if(Live(key)&&EntityManager.HasBuffer<SubMesh>(key))dividerTargets.Add(key);
   foreach(var key in originalDividerMeshes.Keys)if(!dividerTargets.Contains(key)){
    RevertDivider(key);droppedDividers.Add(key);
   }
   foreach(var key in droppedDividers)originalDividerMeshes.Remove(key);
   foreach(var key in dividerTargets){
    var read=EntityManager.GetBuffer<SubMesh>(key,true);
    if(read.Length!=1){originalDividerMeshes.Remove(key);continue;}
    var mesh=read[0];
    if(mesh.m_SubMesh==target)continue;
    // If another tool took over an already styled lane, do not fight it every second.
    if(originalDividerMeshes.ContainsKey(key)&&mesh.m_SubMesh!=koreanDividerMesh)continue;
    if(mesh.m_SubMesh!=koreanDividerMesh||!originalDividerMeshes.ContainsKey(key))
     originalDividerMeshes[key]=mesh.m_SubMesh;
    var meshes=EntityManager.GetBuffer<SubMesh>(key);
    mesh.m_SubMesh=target;meshes[0]=mesh;dividerChanges.Add(key);
   }
   koreanDividerMesh=target;
   RefreshDividerBatches(dividerChanges);
  }
 }
}
