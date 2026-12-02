using System;
using System.Collections.Generic;
using Colossal.IO.AssetDatabase;
using Colossal.Mathematics;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Game.Rendering;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine.Rendering;
namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  sealed class NativeSideRoadCut {
   internal Entity Original,Composition,Mesh;
   internal bool Retired;
   internal readonly List<Entity> Owned=new List<Entity>();
   internal List<SideRoadCutGeometry.Cell> Cells;
  }
  readonly HashSet<Entity> sideRoadEdgesAfterPaving=new HashSet<Entity>();
  void FlushSideRoadEdgesAfterPaving(){
   if(sideRoadEdgesAfterPaving.Count==0)return;
   foreach(var road in new List<Entity>(sideRoadEdgesAfterPaving)){
    if(ownerWork.ContainsKey(road)||pending.Contains(road))continue;
    sideRoadEdgesAfterPaving.Remove(road);
    if(!IsRoad(road)||!nativeSideRoadCuts.ContainsKey(road))continue;
    TestTrace.Event("SIDE_ROAD_EDGE_REFRESH",$"road={road} afterPaving=True");EnqueueEdgeOnly(road);
   }
  }
  readonly Dictionary<Entity,NativeSideRoadCut> nativeSideRoadCuts=new Dictionary<Entity,NativeSideRoadCut>();
  readonly Dictionary<Entity,PrefabData> savedCutPrefabData=new Dictionary<Entity,PrefabData>();
  sealed class CutSource {
   internal float3[] P,N;internal float4[] T;internal float2[] UV;internal int[] I;internal MeshMaterial[] Materials;
  }
  readonly Dictionary<Entity,CutSource> sideRoadCutSources=new Dictionary<Entity,CutSource>();
  CutSource ReadCutSource(Entity piece){
   if(sideRoadCutSources.TryGetValue(piece,out var cached)){TestTrace.Count("sideRoad.cutSourceHit");return cached;}
   TestTrace.Count("sideRoad.cutSourceMiss");
   var materialList=new List<MeshMaterial>();foreach(var m in EntityManager.GetBuffer<MeshMaterial>(piece,true))materialList.Add(m);
   var source=new CutSource{Materials=materialList.ToArray()};
   var prefabs=World.GetExistingSystemManaged<PrefabSystem>();
   if(!prefabs.TryGetPrefab<PrefabBase>(piece,out var p)||!(p is RenderPrefab render)||render.geometryAsset==null)throw new InvalidOperationException("Native cut source has no geometry asset");
   var data=new GeometryAsset.Data();var loading=new GeometryAsset.Loading();
   try{
    var asset=render.geometryAsset;
    GeometryAsset.LoadSync(asset.database.GetAsyncReadDescriptor(asset.id),GeometryAsset.Attribute.Position|GeometryAsset.Attribute.Normal|GeometryAsset.Attribute.Tangent|GeometryAsset.Attribute.TexCoord0,ref data,ref loading);
    if(data.meshCount<1)throw new InvalidOperationException("Native cut source has no meshes");
    var positions=new List<float3>();var normals=new List<float3>();var tangents=new List<float4>();var uvs=new List<float2>();var indices=new List<int>();int materialOffset=0;
    for(int mesh=0;mesh<data.meshCount;mesh++){
    int vc=GeometryAsset.GetVertexCount(ref data,mesh),ic=GeometryAsset.GetIndicesCount(ref data,mesh);
    using(var v=new NativeArray<MeshVertex>(vc,Allocator.Temp))using(var n=new NativeArray<MeshNormal>(vc,Allocator.Temp))
    using(var t=new NativeArray<MeshTangent>(vc,Allocator.Temp))using(var uv=new NativeArray<MeshUV0>(vc,Allocator.Temp))using(var ix=new NativeArray<MeshIndex>(ic,Allocator.Temp)){
     GeometryAsset.GetAttributeFormat(ref data,mesh,VertexAttribute.Position,out var vf,out int vd);MeshVertex.Unpack(GeometryAsset.GetAttributeData(ref data,mesh,VertexAttribute.Position),v,vc,vf,vd);
     GeometryAsset.GetAttributeFormat(ref data,mesh,VertexAttribute.Normal,out var nf,out int nd);MeshNormal.Unpack(GeometryAsset.GetAttributeData(ref data,mesh,VertexAttribute.Normal),n,vc,nf,nd);
     GeometryAsset.GetAttributeFormat(ref data,mesh,VertexAttribute.Tangent,out var tf,out int td);MeshTangent.Unpack(GeometryAsset.GetAttributeData(ref data,mesh,VertexAttribute.Tangent),t,vc,tf,td);
     GeometryAsset.GetAttributeFormat(ref data,mesh,VertexAttribute.TexCoord0,out var uf,out int ud);MeshUV0.Unpack(GeometryAsset.GetAttributeData(ref data,mesh,VertexAttribute.TexCoord0),uv,vc,uf,ud);
     MeshIndex.Unpack(GeometryAsset.GetIndices(ref data,mesh),ix,ic,GeometryAsset.GetIndexFormat(ref data,mesh),positions.Count);
     int indexOffset=indices.Count;
     positions.AddRange(v.Reinterpret<float3>().ToArray());normals.AddRange(n.Reinterpret<float3>().ToArray());tangents.AddRange(t.Reinterpret<float4>().ToArray());uvs.AddRange(uv.Reinterpret<float2>().ToArray());indices.AddRange(ix.Reinterpret<int>().ToArray());
     int count=data.meshInfos[mesh].subMeshCount;if(materialOffset+count>source.Materials.Length)throw new InvalidOperationException("Native material/submesh count mismatch");
     for(int i=0;i<count;i++){var range=data.subMeshInfos[data.meshOffsets[mesh].subMeshesOffset+i].ToSubMeshDescriptor();if(range.baseVertex!=0)throw new InvalidOperationException("Native cut does not support baseVertex offsets");var m=source.Materials[materialOffset+i];m.m_StartIndex=indexOffset+range.indexStart;m.m_IndexCount=range.indexCount;source.Materials[materialOffset+i]=m;}
     materialOffset+=count;
    }
    }
    if(materialOffset!=source.Materials.Length)throw new InvalidOperationException("Native material/submesh total mismatch");
    source.P=positions.ToArray();source.N=normals.ToArray();source.T=tangents.ToArray();source.UV=uvs.ToArray();source.I=indices.ToArray();
    TestTrace.Event("SIDE_ROAD_SOURCE_READY",$"piece={piece} prefab={PieceName(piece)} meshes={data.meshCount} materials={materialOffset} vertices={positions.Count} indices={indices.Count}");
   }finally{loading.Dispose();data.Dispose();}
   if(sideRoadCutSources.Count<32)sideRoadCutSources[piece]=source;return source;
  }
  sealed class PreparedCutPiece {internal NetCompositionPiece Part;internal List<SideRoadCutGeometry.Vertex> Vertices;internal List<MeshMaterial> Materials;}
  IEnumerable<int> BuildCutPieceSteps(NetCompositionPiece part,float width,EdgeGeometry shape,List<SideRoadCutGeometry.Cell> cells,PreparedCutPiece prepared,Func<float3,float3> nodeDeform=null){
   CutSource source;using(TestTrace.Measure("SideRoadNativeCut.SourceRead"))source=ReadCutSource(part.m_Piece);
   var sign=new float2((part.m_SectionFlags&NetSectionFlags.Invert)!=0?1:-1,(part.m_SectionFlags&NetSectionFlags.FlipMesh)!=0?1:-1);var offset=part.m_Offset;
   if((part.m_SectionFlags&NetSectionFlags.HalfLength)!=0){sign.y*=2;offset.z+=part.m_Size.z*.5f;}
   Func<float3,float3> deform=nodeDeform??(p=>PavingMeshGeometry.Deform(p,offset,sign,part.m_Size.z,width,shape.m_Start.m_Left,shape.m_Start.m_Right,shape.m_End.m_Left,shape.m_End.m_Right,false));
   var vertices=new SideRoadCutGeometry.Vertex[source.P.Length];
   for(int i=0;i<vertices.Length;i++){vertices[i]=new SideRoadCutGeometry.Vertex{Local=source.P[i],World=deform(source.P[i]),Normal=source.N[i],Tangent=source.T[i],UV=source.UV[i]};if((i+1)%256==0)yield return 0;}
   var result=new List<SideRoadCutGeometry.Vertex>();var materials=new List<MeshMaterial>();
   foreach(var material in source.Materials){
    int start=result.Count;
    for(int i=material.m_StartIndex;i+2<material.m_StartIndex+material.m_IndexCount;i+=3){
     foreach(var step in SideRoadCutGeometry.EmitSteps(vertices[source.I[i]],vertices[source.I[i+1]],vertices[source.I[i+2]],cells,deform,result))yield return step;
     if((i-material.m_StartIndex)/3%32==31)yield return 0;
    }
    var m=material;m.m_StartIndex=start;m.m_IndexCount=result.Count-start;m.m_StartVertex=start;m.m_VertexCount=result.Count-start;materials.Add(m);
   }
   prepared.Part=part;prepared.Vertices=result;prepared.Materials=materials;
  }
  Entity MakeCutPiece(PreparedCutPiece prepared,NativeSideRoadCut cut){
   var part=prepared.Part;var result=prepared.Vertices;var materials=prepared.Materials;
   var entity=EntityManager.CreateEntity();cut.Owned.Add(entity);
   // BatchMeshSystem accepts raw geometry, but ManagedBatchSystem still resolves
   // each material through the piece's RenderPrefab. Keep its source identity.
   EntityManager.AddComponentData(entity,EntityManager.GetComponentData<PrefabData>(part.m_Piece));
   var mesh=EntityManager.GetComponentData<MeshData>(part.m_Piece);mesh.m_IndexCount=result.Count;EntityManager.AddComponentData(entity,mesh);
   EntityManager.AddBuffer<MeshVertex>(entity);EntityManager.AddBuffer<MeshNormal>(entity);EntityManager.AddBuffer<MeshTangent>(entity);EntityManager.AddBuffer<MeshUV0>(entity);EntityManager.AddBuffer<MeshIndex>(entity);EntityManager.AddBuffer<MeshMaterial>(entity);
   var positions=EntityManager.GetBuffer<MeshVertex>(entity).Reinterpret<float3>();var normals=EntityManager.GetBuffer<MeshNormal>(entity).Reinterpret<float3>();var tangents=EntityManager.GetBuffer<MeshTangent>(entity).Reinterpret<float4>();var tex=EntityManager.GetBuffer<MeshUV0>(entity).Reinterpret<float2>();var indices=EntityManager.GetBuffer<MeshIndex>(entity).Reinterpret<int>();
   for(int i=0;i<result.Count;i++){var v=result[i];positions.Add(v.Local);normals.Add(math.normalizesafe(v.Normal,new float3(0,1,0)));tangents.Add(v.Tangent);tex.Add(v.UV);indices.Add(i);}
   var mb=EntityManager.GetBuffer<MeshMaterial>(entity);foreach(var m in materials)mb.Add(m);
   return entity;
  }
  IEnumerable<int> PrepareNativeSideRoadCutSteps(Entity road,List<SideRoadOpening> preparedOpenings){
   // .379 and .380 crashed at the same native Burst instruction even while
   // retired aliases were retained. Do not inject cloned native compositions.
   // The caller already supports the standalone apron path with empty openings.
   ReleaseNativeSideRoadCut(road);
   preparedOpenings.Clear();
   TestTrace.Count("sideRoad.nativeCutBypassed");
   yield break;
  }
  IEnumerable<int> BuildNativeSideRoadCutSteps(Entity road,List<SideRoadOpening> preparedOpenings){
   if(!IsRoad(road)||!EntityManager.HasComponent<EdgeGeometry>(road))yield break;
   if(retiredSideRoadCuts.Count>=32){TestTrace.Event("CUT_RETIRE_BACKPRESSURE",$"road={road} pending={retiredSideRoadCuts.Count} fallback=apron");yield break;}
   ReleaseNativeSideRoadCut(road);sideRoadWork.Remove(road);
   var openings=SideRoadOpenings(road,false);if(openings.Count==0)yield break;
   var cp=EntityManager.GetComponentData<Composition>(road);var cut=new NativeSideRoadCut{Original=cp.m_Edge,Cells=SideRoadCutGeometry.Cells(openings)};
   bool committed=false;
   try{
    var data=EntityManager.GetComponentData<NetCompositionData>(cp.m_Edge);var shape=EntityManager.GetComponentData<EdgeGeometry>(road);
    var parts=new List<NetCompositionPiece>();foreach(var p in EntityManager.GetBuffer<NetCompositionPiece>(cp.m_Edge,true))parts.Add(p);
    var renderParts=new List<NetCompositionPiece>();var preparedParts=new List<(int Slot,PreparedCutPiece Data)>();int replaced=0;
    foreach(var original in parts){
     if((original.m_PieceFlags&NetPieceFlags.HasMesh)==0||(original.m_SectionFlags&NetSectionFlags.Hidden)!=0)continue;
     var part=original;string name=PieceName(part.m_Piece);
     if((part.m_SectionFlags&(NetSectionFlags.Underground|NetSectionFlags.Overhead))==0&&(PavingPolicy.Kind(name)>0||name.StartsWith("Sidewalk Side",StringComparison.Ordinal))){
      TestTrace.Event("SIDE_ROAD_CUT_PART",$"road={road} composition={cp.m_Edge} piece={part.m_Piece} prefab={name} sectionFlags={part.m_SectionFlags} pieceFlags={part.m_PieceFlags} offset={part.m_Offset} size={part.m_Size} openings={openings.Count} cells={cut.Cells.Count}");
      var prepared=new PreparedCutPiece();
      foreach(var step in BuildCutPieceSteps(part,data.m_Width,shape,cut.Cells,prepared))yield return step;
      preparedParts.Add((renderParts.Count,prepared));replaced++;yield return 0;
     }
     renderParts.Add(part);
    }
    if(replaced==0)throw new InvalidOperationException("No supported native sidewalk pieces");
    if(!IsRoad(road)||!EntityManager.HasComponent<Composition>(road)||!EntityManager.GetComponentData<Composition>(road).m_Edge.Equals(cp.m_Edge)||!EntityManager.GetComponentData<EdgeGeometry>(road).Equals(shape)){
     TestTrace.Count("sideRoad.cutInputChanged");EnqueuePaving(road);yield break;
    }
    using(TestTrace.Measure("SideRoadNativeCut.Commit")){
    // Commit only after all numeric preparation completes; no transient entities survive a yield.
    foreach(var prepared in preparedParts){var part=renderParts[prepared.Slot];part.m_Piece=MakeCutPiece(prepared.Data,cut);renderParts[prepared.Slot]=part;}
    var mesh=EntityManager.CreateEntity();cut.Mesh=mesh;cut.Owned.Add(mesh);
    var md=new NetCompositionMeshData{m_Flags=data.m_Flags,m_Width=data.m_Width,m_MiddleOffset=data.m_MiddleOffset,m_HeightRange=data.m_HeightRange,m_Hash=int.MinValue+mesh.Index};
    var unique=new HashSet<int>();var mats=new List<MeshMaterial>();
    foreach(var part in renderParts){
     var pd=EntityManager.GetComponentData<MeshData>(part.m_Piece);md.m_DefaultLayers|=pd.m_DefaultLayers;md.m_State|=pd.m_State;md.m_IndexFactor+=(float)pd.m_IndexCount/math.max(1,MathUtils.Size(pd.m_Bounds.z));md.m_LodBias+=pd.m_LodBias;md.m_ShadowBias+=pd.m_ShadowBias;
     foreach(var m in EntityManager.GetBuffer<MeshMaterial>(part.m_Piece,true))if(unique.Add(m.m_MaterialIndex))mats.Add(new MeshMaterial{m_MaterialIndex=m.m_MaterialIndex});
    }
    ValidateCutMaterials(renderParts);
    md.m_LodBias/=renderParts.Count;md.m_ShadowBias/=renderParts.Count;
    EntityManager.AddComponentData(mesh,md);EntityManager.AddBuffer<NetCompositionPiece>(mesh);EntityManager.AddBuffer<MeshMaterial>(mesh);EntityManager.AddBuffer<BatchGroup>(mesh);EntityManager.AddComponent<Created>(mesh);EntityManager.AddComponent<Updated>(mesh);
    var pieces=EntityManager.GetBuffer<NetCompositionPiece>(mesh);foreach(var p in renderParts)pieces.Add(p);var mm=EntityManager.GetBuffer<MeshMaterial>(mesh);foreach(var m in mats)mm.Add(m);
    var clone=EntityManager.Instantiate(cp.m_Edge);cut.Composition=clone;cut.Owned.Add(clone);
    EntityManager.RemoveComponent<Created>(clone);EntityManager.RemoveComponent<Updated>(clone);EntityManager.RemoveComponent<PrefabData>(clone);
    EntityManager.RemoveComponent<LoadedIndex>(clone);
    EntityManager.SetComponentData(clone,new NetCompositionMeshRef{m_Mesh=mesh,m_Rotate=false});
    cp.m_Edge=clone;EntityManager.SetComponentData(road,cp);DirtyBatch(road);nativeSideRoadCuts.Add(road,cut);
    foreach(var opening in openings)opening.CutSurface=true;
    PrepareSideRoadHeights(road,openings);
    TestTrace.Event("SIDE_ROAD_CUT_RESULT",$"road={road} result=committed pieces={replaced} openings={openings.Count} composition={cut.Composition} mesh={cut.Mesh} original={cut.Original} owned={cut.Owned.Count}");
    preparedOpenings.AddRange(openings);committed=true;TestTrace.Count("sideRoad.cutCommitted");EnqueueCurb(road);sideRoadEdgesAfterPaving.Add(road);
    }
   }finally{if(!committed){
    if(EntityManager.HasComponent<Composition>(road)){var restore=EntityManager.GetComponentData<Composition>(road);if(cut.Composition!=Entity.Null&&restore.m_Edge==cut.Composition){restore.m_Edge=cut.Original;EntityManager.SetComponentData(road,restore);DirtyBatch(road);}}
    TestTrace.Event("SIDE_ROAD_CUT_RESULT",$"road={road} result=discarded original={cut.Original} openings={openings.Count} cutSurface=False");
    nativeSideRoadCuts.Remove(road);foreach(var opening in openings)opening.CutSurface=false;RetireNativeSideRoadCut(cut);TestTrace.Count("sideRoad.cutDiscarded");
   }}
  }
  Entity CommitNodeCutMesh(Entity original,NativeSideRoadCut cut,List<NetCompositionPiece> renderParts){
    var data=EntityManager.GetComponentData<NetCompositionData>(original);
    var mesh=EntityManager.CreateEntity();cut.Mesh=mesh;cut.Owned.Add(mesh);
    var md=new NetCompositionMeshData{m_Flags=data.m_Flags,m_Width=data.m_Width,m_MiddleOffset=data.m_MiddleOffset,m_HeightRange=data.m_HeightRange,m_Hash=int.MinValue+mesh.Index};
    var unique=new HashSet<int>();var mats=new List<MeshMaterial>();
    foreach(var part in renderParts){
     var pd=EntityManager.GetComponentData<MeshData>(part.m_Piece);md.m_DefaultLayers|=pd.m_DefaultLayers;md.m_State|=pd.m_State;md.m_IndexFactor+=(float)pd.m_IndexCount/math.max(1,MathUtils.Size(pd.m_Bounds.z));md.m_LodBias+=pd.m_LodBias;md.m_ShadowBias+=pd.m_ShadowBias;
     foreach(var m in EntityManager.GetBuffer<MeshMaterial>(part.m_Piece,true))if(unique.Add(m.m_MaterialIndex))mats.Add(new MeshMaterial{m_MaterialIndex=m.m_MaterialIndex});
    }
    ValidateCutMaterials(renderParts);
    md.m_LodBias/=renderParts.Count;md.m_ShadowBias/=renderParts.Count;
    EntityManager.AddComponentData(mesh,md);EntityManager.AddBuffer<NetCompositionPiece>(mesh);EntityManager.AddBuffer<MeshMaterial>(mesh);EntityManager.AddBuffer<BatchGroup>(mesh);EntityManager.AddComponent<Created>(mesh);EntityManager.AddComponent<Updated>(mesh);
    var pieces=EntityManager.GetBuffer<NetCompositionPiece>(mesh);foreach(var p in renderParts)pieces.Add(p);var mm=EntityManager.GetBuffer<MeshMaterial>(mesh);foreach(var m in mats)mm.Add(m);
    var clone=EntityManager.Instantiate(original);cut.Composition=clone;cut.Owned.Add(clone);
    EntityManager.RemoveComponent<Created>(clone);EntityManager.RemoveComponent<Updated>(clone);EntityManager.RemoveComponent<PrefabData>(clone);
    EntityManager.RemoveComponent<LoadedIndex>(clone);
    EntityManager.SetComponentData(clone,new NetCompositionMeshRef{m_Mesh=mesh,m_Rotate=false});
    return clone;
  }
  void ValidateCutMaterials(List<NetCompositionPiece> parts){
   var prefabs=World.GetExistingSystemManaged<PrefabSystem>();
   foreach(var part in parts){
    if(!prefabs.TryGetPrefab<RenderPrefab>(part.m_Piece,out var prefab)||prefab==null)throw new InvalidOperationException("Native cut piece has no RenderPrefab material source: "+part.m_Piece);
    var materials=EntityManager.GetBuffer<MeshMaterial>(part.m_Piece,true);
    for(int i=0;i<materials.Length;i++)if(prefab.GetSurfaceAsset(i)==null)throw new InvalidOperationException("Native cut piece has no surface at material slot "+i);
   }
  }
  void RetireNativeSideRoadCut(NativeSideRoadCut cut){
   if(cut.Retired||cut.Owned.Count==0)return;cut.Retired=true;retiredSideRoadCuts.Add(cut);
   TestTrace.Event("CUT_RETIRE_QUEUED",$"composition={cut.Composition} mesh={cut.Mesh} entities={cut.Owned.Count} pending={retiredSideRoadCuts.Count}");
  }
  void ReleaseNativeSideRoadCut(Entity road){
   ReleaseNodeSideRoadCuts(road);
   if(!nativeSideRoadCuts.TryGetValue(road,out var cut))return;
   if(EntityManager.HasComponent<Composition>(road)){var cp=EntityManager.GetComponentData<Composition>(road);if(cp.m_Edge==cut.Composition){cp.m_Edge=cut.Original;EntityManager.SetComponentData(road,cp);DirtyBatch(road);}}
   nativeSideRoadCuts.Remove(road);sideRoadWork.Remove(road);RetireNativeSideRoadCut(cut);
  }
  void SuspendNativeSideRoadCuts(){using(TestTrace.Measure("SideRoadNativeCut.SuspendNativeSideRoadCuts")){
   savedCutPrefabData.Clear();
   SuspendNodeSideRoadCuts();
   foreach(var pair in nativeSideRoadCuts){
    if(EntityManager.HasComponent<Composition>(pair.Key)){var cp=EntityManager.GetComponentData<Composition>(pair.Key);if(cp.m_Edge==pair.Value.Composition){cp.m_Edge=pair.Value.Original;EntityManager.SetComponentData(pair.Key,cp);}}
    SuspendCutEntities(pair.Value);
   }
   foreach(var cut in retiredSideRoadCuts)SuspendCutEntities(cut);
  }}
  void SuspendCutEntities(NativeSideRoadCut cut){
    foreach(var e in cut.Owned)if(EntityManager.Exists(e)){
     // Temp alone does not exclude an enabled PrefabData from the game's
     // BeginPrefabSerializationSystem. These render aliases are not prefabs.
     if(EntityManager.HasComponent<PrefabData>(e)){savedCutPrefabData[e]=EntityManager.GetComponentData<PrefabData>(e);EntityManager.RemoveComponent<PrefabData>(e);}
     if(!EntityManager.HasComponent<Temp>(e)){EntityManager.AddComponent<Temp>(e);saveTemps.Add(e);}
    }
  }
  void ResumeNativeSideRoadCuts(){using(TestTrace.Measure("SideRoadNativeCut.ResumeNativeSideRoadCuts")){
   foreach(var pair in savedCutPrefabData)if(EntityManager.Exists(pair.Key)&&!EntityManager.HasComponent<Deleted>(pair.Key))EntityManager.AddComponentData(pair.Key,pair.Value);
   savedCutPrefabData.Clear();
   ResumeNodeSideRoadCuts();
   foreach(var pair in nativeSideRoadCuts)if(EntityManager.HasComponent<Composition>(pair.Key)){
    var cp=EntityManager.GetComponentData<Composition>(pair.Key);if(cp.m_Edge==pair.Value.Original){cp.m_Edge=pair.Value.Composition;EntityManager.SetComponentData(pair.Key,cp);DirtyBatch(pair.Key);}
   }
  }}
 }
}
