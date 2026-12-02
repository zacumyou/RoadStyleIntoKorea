using System.Collections.Generic;
using Game.Net;
using Game.Prefabs;
using Unity.Collections;
using Unity.Entities;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  readonly Dictionary<Entity,Entity> originalDividerMeshes=new Dictionary<Entity,Entity>();
  Entity koreanDividerMesh;
  Dictionary<string,Entity> dividerCatalog;

  void RefreshDividerBatches(HashSet<Entity> changed){
   if(changed.Count==0)return;
   using(var query=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Game.Net.Curve>(),ComponentType.ReadOnly<PrefabRef>()))
   using(var lanes=query.ToEntityArray(Allocator.Temp)){
    foreach(var lane in lanes)if(changed.Contains(Prefab(lane)))DirtyBatch(lane);
   }
  }

  void RestoreDividerMeshes(){
   var changed=new HashSet<Entity>();
   foreach(var entry in originalDividerMeshes){
    if(!EntityManager.HasBuffer<SubMesh>(entry.Key))continue;
    var meshes=EntityManager.GetBuffer<SubMesh>(entry.Key);
    if(meshes.Length!=1||meshes[0].m_SubMesh!=koreanDividerMesh)continue;
    var mesh=meshes[0];mesh.m_SubMesh=entry.Value;meshes[0]=mesh;changed.Add(entry.Key);
   }
   originalDividerMeshes.Clear();koreanDividerMesh=Entity.Null;dividerCatalog=null;
   RefreshDividerBatches(changed);
  }

  void UpdateDividerMeshes(){
   if(!S.KoreanDivider||!S.Enabled||restoreRequested||restoring){
    if(dividerCatalog!=null)RestoreDividerMeshes();
    return;
   }
   if(ReferenceEquals(dividerCatalog,assets.Named)||assets.Named.Count==0)return;
   if(dividerCatalog!=null)RestoreDividerMeshes();
   var replacement=assets.Get(DrawnLinePolicy.Assets[DrawnLinePolicy.UrbanDivider]);
   if(!EntityManager.HasBuffer<SubMesh>(replacement))return;
   var source=EntityManager.GetBuffer<SubMesh>(replacement,true);
   if(source.Length!=1)return;
   koreanDividerMesh=source[0].m_SubMesh;
   var changed=new HashSet<Entity>();
   foreach(var entry in assets.Named){
    if(entry.Key!="Car Lane Line"&&!entry.Key.EndsWith(" Car Lane Line",System.StringComparison.Ordinal))continue;
    if(!EntityManager.HasBuffer<SubMesh>(entry.Value))continue;
    var meshes=EntityManager.GetBuffer<SubMesh>(entry.Value);
    if(meshes.Length!=1)continue;
    var mesh=meshes[0];
    originalDividerMeshes[entry.Value]=mesh.m_SubMesh;
    mesh.m_SubMesh=koreanDividerMesh;meshes[0]=mesh;changed.Add(entry.Value);
   }
   dividerCatalog=assets.Named;RefreshDividerBatches(changed);
  }
 }
}
