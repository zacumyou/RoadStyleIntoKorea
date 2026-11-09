using System.Collections.Generic;
using Game.Prefabs;
using Unity.Entities;
using UnityEngine;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 object FillSurfaceAudit(Entity entity){
  if(!EntityManager.Exists(entity))return null;var p=Prefab(entity);var batch=EntityManager.GetComponentData<Game.Areas.Batch>(entity);var data=EntityManager.GetComponentData<RenderedAreaData>(p);
  var system=World.GetExistingSystemManaged<Game.Rendering.AreaBatchSystem>();Material material=null;int count=0,priority=0;bool draw=false;
  if(data.m_BatchIndex>=0&&data.m_BatchIndex<system.GetBatchCount())draw=system.GetAreaBatch(data.m_BatchIndex,out var triangles,out var colors,out var indices,out material,out var bounds,out count,out priority);
  float[] Vector(string key){var v=material!=null?material.GetVector(key):Vector4.zero;return new[]{v.x,v.y,v.z,v.w};}
  return new{allocated=batch.m_AllocatedSize,visible=batch.m_VisibleCount,batchIndex=batch.m_BatchIndex,prefabBatch=data.m_BatchIndex,height=data.m_HeightOffset,expand=data.m_ExpandAmount,draw,count,priority,shader=material?.shader?.name,keywords=material?.shaderKeywords,color=Vector("_BaseColor"),fade=Vector("colossal_EdgeFadeRange"),noise=Vector("colossal_EdgeNoise"),parameters=Vector("colossal_AreaParameters"),layers=material?.GetFloat("colossal_DecalLayerMask"),areaFlags=EntityManager.GetComponentData<Game.Areas.Area>(entity).m_Flags.ToString()};
 }
 // Fixed, local-only renderer probes; no arbitrary material keys/values or entities.
 void ProbeFillSurface(string preset){
  if(preset!="default"&&preset!="opaque"&&preset!="allLayers")throw new System.ArgumentException("Unknown surface probe");
  var ps=World.GetExistingSystemManaged<PrefabSystem>();var menu=World.GetExistingSystemManaged<EdgeMenuSystem>();var system=World.GetExistingSystemManaged<Game.Rendering.AreaBatchSystem>();
  foreach(var prefab in menu.FillPrefabs){if(prefab==null||!ps.TryGetEntity(prefab,out var e))continue;var data=EntityManager.GetComponentData<RenderedAreaData>(e);
   if(system.GetAreaBatch(data.m_BatchIndex,out var triangles,out var colors,out var indices,out var material,out var bounds,out var count,out var priority)&&material!=null){
    material.SetVector("colossal_EdgeFadeRange",preset=="opaque"?new Vector4(2,1,0,0):new Vector4(.75f,.25f,0,0));material.SetVector("colossal_EdgeNoise",new Vector4(.5f,.5f,0,0));
    material.SetFloat("colossal_DecalLayerMask",preset=="allLayers"?63:2);
   }
  }
 }
}}
