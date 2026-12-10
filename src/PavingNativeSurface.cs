using System;
using System.Collections.Generic;
using Colossal.IO.AssetDatabase;
using Colossal.Mathematics;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
namespace RoadStyleIntoKorea
{
    public partial class StyleSystem
    {
        sealed class PavingTemplate { internal string ResultHash,MaskInputHash;internal float3[] Vertices;internal int[] Indices,AllIndices;internal List<int2> Rims; }
        readonly Dictionary<Entity,PavingTemplate> pavingTemplates=new Dictionary<Entity,PavingTemplate>();
        PavingTemplate NativePavingTemplate(Entity piece)
        {
            if(pavingTemplates.TryGetValue(piece,out var cached))return cached;
            var vertices=new List<float3>();var indices=new List<int>();var allIndices=new List<int>();
            var prefabs=World.GetExistingSystemManaged<PrefabSystem>();
            prefabs.TryGetPrefab<PrefabBase>(piece,out var prefab);var render=prefab as RenderPrefab;
            var skip=new List<bool>();if(render!=null)foreach(var surface in render.surfaceAssets)skip.Add(surface!=null&&PavingPolicy.PlantedSurface(surface.name));
            bool plants=skip.Contains(true);
            if(EntityManager.HasBuffer<MeshVertex>(piece)&&EntityManager.HasBuffer<MeshIndex>(piece)&&(!plants||EntityManager.HasBuffer<MeshMaterial>(piece)))
            {
                foreach(var v in EntityManager.GetBuffer<MeshVertex>(piece,true))vertices.Add(v.m_Vertex);
                var faces=EntityManager.GetBuffer<MeshIndex>(piece,true);foreach(var face in faces)allIndices.Add(face.m_Index);
                if(!plants)foreach(var i in faces)indices.Add(i.m_Index);
                else
                {
                    int material=0;
                    foreach(var range in EntityManager.GetBuffer<MeshMaterial>(piece,true))
                    {
                        bool omit=material<skip.Count&&skip[material++];if(omit)continue;
                        for(int i=range.m_StartIndex;i<range.m_StartIndex+range.m_IndexCount&&i<faces.Length;i++)indices.Add(faces[i].m_Index);
                    }
                }
            }
            else
            {
                // Independent CPU data, only on application and once per prefab.
                // Do not change the renderer's shared mesh/readability or reference count.
                if(render==null||render.geometryAsset==null)return null;
                var data=new GeometryAsset.Data();var loading=new GeometryAsset.Loading();
                try
                {
                    var asset=render.geometryAsset;
                    GeometryAsset.LoadSync(asset.database.GetAsyncReadDescriptor(asset.id),GeometryAsset.Attribute.Position,ref data,ref loading);
                    int material=0;
                    for(int mesh=0;mesh<data.meshCount;mesh++)
                    {
                        int vc=GeometryAsset.GetVertexCount(ref data,mesh),ic=GeometryAsset.GetIndicesCount(ref data,mesh);
                        using(var points=new NativeArray<MeshVertex>(vc,Allocator.Temp))
                        using(var faces=new NativeArray<MeshIndex>(ic,Allocator.Temp))
                        {
                            GeometryAsset.GetAttributeFormat(ref data,mesh,VertexAttribute.Position,out var format,out int dimension);
                            MeshVertex.Unpack(GeometryAsset.GetAttributeData(ref data,mesh,VertexAttribute.Position),points,vc,format,dimension);
                            MeshIndex.Unpack(GeometryAsset.GetIndices(ref data,mesh),faces,ic,GeometryAsset.GetIndexFormat(ref data,mesh),vertices.Count);
                            foreach(var p in points)vertices.Add(p.m_Vertex);foreach(var face in faces)allIndices.Add(face.m_Index);
                            for(int sub=0;sub<data.meshInfos[mesh].subMeshCount;sub++)
                            {
                                var range=data.subMeshInfos[data.meshOffsets[mesh].subMeshesOffset+sub].ToSubMeshDescriptor();
                                bool omit=material<skip.Count&&skip[material++];if(omit)continue;
                                for(int i=range.indexStart;i<range.indexStart+range.indexCount;i++)indices.Add(faces[i].m_Index);
                            }
                        }
                    }
                }
                catch(Exception traceError){TestTrace.Event("ERROR", "PavingNativeSurface.cs "+traceError);return null;}
                finally{loading.Dispose();data.Dispose();}
            }
            if(vertices.Count==0||indices.Count==0)return null;
            if(pavingTemplates.Count>=256)pavingTemplates.Clear();
            var vp=vertices.ToArray();var pavement=NativeSurfacePolicy.Pavement(vp,allIndices.ToArray(),out var rims);
            var allowed=new HashSet<int>();foreach(var i in pavement)allowed.Add(i);
            var selected=new List<int>();for(int i=0;i+2<indices.Count;i+=3)if(allowed.Contains(indices[i])&&allowed.Contains(indices[i+1])&&allowed.Contains(indices[i+2])){selected.Add(indices[i]);selected.Add(indices[i+1]);selected.Add(indices[i+2]);}
            cached=new PavingTemplate{Vertices=vp,Indices=selected.ToArray(),AllIndices=allIndices.ToArray(),Rims=rims};pavingTemplates[piece]=cached;return cached;
        }
        IEnumerable<int> PaintNativePavingSteps(Entity edge,Record record,int style,PavingRegion region,EdgeGeometry shape,List<SideRoadCutGeometry.Cell> cells,bool world,float scale,string identity)
        {
            if(region.PaintMax-region.PaintMin<.05f)yield break;
            var p=region.Piece;var template=NativePavingTemplate(p.m_Piece);if(template==null)yield break;
            var sign=new float2((p.m_SectionFlags&NetSectionFlags.Invert)!=0?1:-1,(p.m_SectionFlags&NetSectionFlags.FlipMesh)!=0?1:-1);
            var offset=p.m_Offset;float clipMin=region.PaintMin,clipMax=region.PaintMax;
            if(region.Kind==1&&PavingPolicy.Bay(PieceName(p.m_Piece))&&template.Indices.Length>0){
                var bounds=NativeSurfacePolicy.PavementBounds(template.Vertices,template.Indices,sign.x,offset.x);
                clipMin=bounds.x;clipMax=bounds.y;
            }
            if(region.Kind==2&&CurbSelected(edge,region)){
                offset.y+=NativeCurbGeometry.Rise;
            }
            if(clipMax<=clipMin)yield break;
            if((p.m_SectionFlags&NetSectionFlags.HalfLength)!=0){sign.y*=2;offset.z+=p.m_Size.z*.5f;}
            bool ramped=region.Kind==2&&CurbSelected(edge,region);
            var ramps=ramped?CurbRamps(edge):null;
            float mid=.5f+(clipMin+clipMax)*.5f/region.RoadWidth;
            var uvA=Between(shape.m_Start.m_Left,shape.m_Start.m_Right,mid,0);
            var uvB=Between(shape.m_End.m_Left,shape.m_End.m_Right,mid,0);
            float lift=ramped?0:.012f;
            string key=record.HoverPreview!=null?null:PavingMeshKey(template,style,false,offset,sign,p.m_Size.z,region.RoadWidth,clipMin,clipMax,
                shape.m_Start.m_Left,shape.m_Start.m_Right,shape.m_End.m_Left,shape.m_End.m_Right,uvA,uvB,clipMax-clipMin,0,default,null,ramps,cells,lift,PatternKey(identity,scale,world,region.PaintMin+region.PaintMax<0));
            if(QueueCachedPaving(record,style,key,lift))yield break;
            if(!ReadPavingResult(key,out var vertices,out var indices,out var uv)){
                PavingRoadGeometry.Result result=null;
                // The owner iterator may be disposed on an edit or world change.
                // A late worker only completes its private managed result.
                if(progressiveLoad&&LoadingThroughput&&ownerWork.ContainsKey(edge)&&record.HoverPreview==null&&!ramped&&cells==null&&
                   PavingRoadGeometry.CanOffload(template.Vertices.Length,template.Indices.Length)){
                    var geometry=new PavingRoadGeometry{
                        Source=template.Vertices,Faces=template.Indices,Offset=offset,Sign=sign,Length=p.m_Size.z,
                        Width=region.RoadWidth,Min=clipMin,Max=clipMax,StartLeft=shape.m_Start.m_Left,StartRight=shape.m_Start.m_Right,
                        EndLeft=shape.m_End.m_Left,EndRight=shape.m_End.m_Right
                    };
                    var composition=EntityManager.GetComponentData<Composition>(edge);
                    var worker=geometry.TrySchedule();
                    if(worker!=null){
                        TestTrace.Count("paving.roadGeometryWorkers");
                        while(!worker.IsCompleted)yield return -1;
                        // Recheck before publishing any result from another frame.
                        if(!IsRoad(edge)||!EntityManager.HasComponent<Composition>(edge)||
                           !EntityManager.HasComponent<EdgeGeometry>(edge)||
                           !composition.Equals(EntityManager.GetComponentData<Composition>(edge))||
                           !shape.Equals(EntityManager.GetComponentData<EdgeGeometry>(edge))){
                            EnqueuePaving(edge);yield break;
                        }
                        var outcome=worker.Result;
                        if(outcome.Error==null){
                            result=outcome;
                            TestTrace.Sample("Paving.RoadGeometryWorkerBuild",result.BuildTicks);
                            TestTrace.Sample("Paving.RoadGeometryWorkerSubdivide",result.SubdivideTicks);
                        }else TestTrace.Event("PAVING_CACHE","road geometry worker fallback: "+outcome.Error.Message);
                    }
                }
                if(result==null){
                    using(TestTrace.Measure("Paving.BuildRoad"))PavingMeshGeometry.Build(template.Vertices,template.Indices,offset,sign,p.m_Size.z,region.RoadWidth,clipMin,clipMax,
                        shape.m_Start.m_Left,shape.m_Start.m_Right,shape.m_End.m_Left,shape.m_End.m_Right,out vertices,out indices,out uv);
                    if(indices.Count==0)yield break;
                    yield return 0;
                    using(TestTrace.Measure("Paving.Subdivide"))PavingUVPolicy.Subdivide(ref vertices,ref indices,ref uv);
                    yield return 0;
                }else{
                    if(result.Indices.Count==0)yield break;
                    vertices=result.Vertices;indices=result.Indices;uv=result.UV;
                }
                if(record.HoverPreview==null){foreach(var step in MapPavingUVSteps(vertices,uv,uvA,uvB,clipMax-clipMin))yield return step;
                bool reversePattern=region.PaintMin+region.PaintMax<0;
                PavingPattern.Map(vertices,uv,PavingPattern.CurbAnchor(uvA.a,Geometry.Tangent(uvA,0),clipMax-clipMin,reversePattern),PavingPattern.CurbAnchor(uvB.d,Geometry.Tangent(uvB,1),clipMax-clipMin,reversePattern),new Geometry.Arc(uvA).Length+new Geometry.Arc(uvB).Length,0,clipMax-clipMin,reversePattern,scale,world);}
                yield return 0;
                if(ramped)ramps.Paving(ref vertices,ref indices,ref uv);
                if(cells!=null)SideRoadCutGeometry.ClipSurface(cells,ref vertices,ref indices,ref uv);
                // Commit only a fully computed fragment. No partially yielded job is persisted.
                StorePavingResult(key,vertices,indices,uv);
            }
            CreatePavingMesh(record,record.HoverPreview!=null?null:PavingMaterial(style),vertices,indices,uv,lift,false,key);
yield break;
        }
        IEnumerable<int> PaintNativeCornerSteps(Entity owner,Record record,int style,bool world,float scale,string identity,bool reversed,int kind,Entity composition,Segment segment,float origin,float width,
            float min,float max,bool right,bool start,Bezier4x3 orientedA,Bezier4x3 orientedB,float phase,bool curbAtA,float4 syncTarget,float raise=0,bool bayTransition=false,PavingNodeWarp warp=null)
        {
            if(!EntityManager.HasBuffer<NetCompositionPiece>(composition))yield break;
            float clipMin=kind==1&&right?min+.6f:min,clipMax=kind==1&&!right?max-.6f:max,center=origin+width*.5f;
            
            var nodeCuts=NodeSideRoadCells(owner);
            var data=EntityManager.GetComponentData<NetCompositionData>(composition);
            var sync=new NodeSurfaceSync{Enabled=true,Source=right?data.m_SyncVertexOffsetsRight:data.m_SyncVertexOffsetsLeft,Target=syncTarget};
            var pieces=new List<NetCompositionPiece>();foreach(var piece in EntityManager.GetBuffer<NetCompositionPiece>(composition,true))pieces.Add(piece);
            foreach(var p in pieces)
            {
                if(PavingPolicy.Kind(PieceName(p.m_Piece))!=kind||
                   (p.m_SectionFlags&(NetSectionFlags.Median|NetSectionFlags.Hidden|NetSectionFlags.HiddenSurface|NetSectionFlags.Underground|NetSectionFlags.Overhead))!=0||
                   (p.m_PieceFlags&(NetPieceFlags.Side|NetPieceFlags.Bottom|NetPieceFlags.PreserveShape))!=0||
                   p.m_Offset.x+p.m_Size.x*.5f<=clipMin||p.m_Offset.x-p.m_Size.x*.5f>=clipMax)continue;
                yield return 0;
                var template=NativePavingTemplate(p.m_Piece);if(template==null)continue;
                var sign=new float2((p.m_SectionFlags&NetSectionFlags.Invert)!=0?1:-1,(p.m_SectionFlags&NetSectionFlags.FlipMesh)!=0?1:-1);
                float pieceMin=clipMin,pieceMax=clipMax;
                if(kind==1&&bayTransition&&template.Indices.Length>0){
                    // Only the selected candidate piece; its filtered pavement
                    // triangles exclude the carriageway, gutter and curb faces.
                    var bounds=NativeSurfacePolicy.PavementBounds(template.Vertices,template.Indices,sign.x,p.m_Offset.x);
                    pieceMin=math.max(origin,bounds.x);pieceMax=math.min(origin+width,bounds.y);
                }
                if(pieceMax<=pieceMin)continue;
                var offset=p.m_Offset;offset.x-=center;offset.y+=raise;
                if((p.m_SectionFlags&NetSectionFlags.HalfLength)!=0){sign.y*=2;offset.z+=p.m_Size.z*.5f;}
                var path=new Geometry.Arc(Between(segment.m_Left,segment.m_Right,((pieceMin+pieceMax)*.5f-origin)/width,0));
                var first=(orientedA.a+orientedB.a)*.5f;
                bool reverse=math.distance(path.Curve.d,first)<math.distance(path.Curve.a,first);
                float initial=float.IsNaN(phase)?-path.Length:phase;
                var uvPath=reverse?Geometry.Reverse(path.Curve):path.Curve;
                var ramps=raise>0?CurbRamps(owner):null;
                float lift=raise>0?0:.012f;
                string key=record.HoverPreview!=null?null:PavingMeshKey(template,style,true,offset,sign,p.m_Size.z,width,pieceMin-center,pieceMax-center,
                    segment.m_Left,segment.m_Right,segment.m_Left,segment.m_Right,uvPath,default,pieceMax-pieceMin,initial,sync,warp,ramps,nodeCuts,lift,PatternKey(identity,scale,world,reversed));
                if(QueueCachedPaving(record,style,key,lift))continue;
                if(!ReadPavingResult(key,out var vertices,out var indices,out var uv)){
                    int cacheHits=PavingMeshGeometry.SourceCacheHits,cacheMisses=PavingMeshGeometry.SourceCacheMisses;
                    using(TestTrace.Measure("Paving.BuildCorner"))PavingMeshGeometry.Build(template.Vertices,template.Indices,offset,sign,p.m_Size.z,width,pieceMin-center,pieceMax-center,
                        segment.m_Left,segment.m_Right,segment.m_Left,segment.m_Right,out vertices,out indices,out uv,true,sync,warp:warp,forSubdivision:true);
                    TestTrace.Count("paving.sourceClipHit",PavingMeshGeometry.SourceCacheHits-cacheHits);TestTrace.Count("paving.sourceClipMiss",PavingMeshGeometry.SourceCacheMisses-cacheMisses);
                    if(indices.Count==0)continue;
                    yield return 0;
                    using(TestTrace.Measure("Paving.Subdivide"))NodeSubdivisionPlan.SubdivideOwned(ref vertices,ref indices,ref uv);
                    if(record.HoverPreview==null){foreach(var step in MapPavingUVSteps(vertices,uv,uvPath,default,pieceMax-pieceMin,true,initial))yield return step;
                    PavingPattern.Map(vertices,uv,PavingPattern.CurbAnchor(uvPath.a,Geometry.Tangent(uvPath,0),pieceMax-pieceMin,reversed),PavingPattern.CurbAnchor(uvPath.d,Geometry.Tangent(uvPath,1),pieceMax-pieceMin,reversed),path.Length,initial,pieceMax-pieceMin,reversed,scale,world);}
                    yield return 0;
                    if(raise>0)ramps.Paving(ref vertices,ref indices,ref uv);
                    if(nodeCuts!=null)SideRoadCutGeometry.ClipSurface(nodeCuts,ref vertices,ref indices,ref uv);
                    StorePavingResult(key,vertices,indices,uv);
                }
                CreatePavingMesh(record,record.HoverPreview!=null?null:PavingMaterial(style),vertices,indices,uv,lift,false,key);
            }
            // Preserve the native curb; do not overlay a second synthetic lane.
        }
    }
}
