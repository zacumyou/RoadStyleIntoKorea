using System;
using System.Collections.Generic;
using Colossal.IO.AssetDatabase;
using Colossal.Mathematics;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
namespace RoadStyleIntoKorea
{
    public partial class StyleSystem
    {
        readonly Dictionary<int,Material> pavingMaterials=new Dictionary<int,Material>();
        readonly List<TextureAsset> pavingTextures=new List<TextureAsset>();
        sealed class PavingSurfaceInstance
        {
            internal GameObject Object;internal Mesh Mesh;internal int Style;
            internal Material Material;internal float Lift;internal bool Hard;internal List<int> Indices;
            internal bool MissingGeometry=>Object==null||Mesh==null;
            internal void Dispose(){if(Object!=null){TestTrace.Count("paving.objectDestroyRequested");UnityEngine.Object.Destroy(Object);}if(Mesh!=null){TestTrace.Count("paving.meshDestroyRequested");UnityEngine.Object.Destroy(Mesh);}}
        }
        SurfaceAsset PavingSurfaceAsset(Entity entity,int depth=0)
        {
            if(depth>4||entity==Entity.Null||!EntityManager.Exists(entity))return null;
            var prefabs=World.GetExistingSystemManaged<PrefabSystem>();
            if(prefabs==null)return null;
            // TryGetPrefab<T> returns true for a registered prefab even when its
            // internal `as T` cast returns null. Check the actual runtime type.
            if(prefabs.TryGetPrefab<PrefabBase>(entity,out var prefab)&&prefab!=null)
            {
                if(prefab is RenderPrefab render)
                    foreach(var surface in render.surfaceAssets)if(surface!=null)return surface;
                if(prefab is NetLaneGeometryPrefab lane&&lane.m_Meshes!=null)
                    foreach(var info in lane.m_Meshes)
                        if(info.m_Mesh!=null)foreach(var surface in info.m_Mesh.surfaceAssets)if(surface!=null)return surface;
            }
            if(EntityManager.HasBuffer<SubMesh>(entity))foreach(var sub in EntityManager.GetBuffer<SubMesh>(entity,true))
            {var surface=PavingSurfaceAsset(sub.m_SubMesh,depth+1);if(surface!=null)return surface;}
            return null;
        }
        Material PavingMaterial(int style)
        {
            if(pavingMaterials.TryGetValue(style,out var existing))return existing;
            var surface=PavingSurfaceAsset(assets.Get(PavingPolicy.Asset(style,8)));
            var resource=World.GetExistingSystemManaged<PavingWarmupSystem>()?.Take(style,surface);
            using(TestTrace.Measure(resource==null?"PavingMaterial.LazyCreate":"PavingMaterial.WarmTransfer"))
            using(resource=resource??PreparedPavingMaterial.Create(surface,style)){
                var material=resource.TransferTo(pavingTextures);pavingMaterials.Add(style,material);return material;
            }
        }

        static bool IsPavingFinish(int style)=>style>=FirstSurfaceHandle||style>=1&&style<=PavingPolicy.StyleCount;
        float PaintPavingSurface(Record record,int style,Bezier4x3 a,Bezier4x3 b,float phase=0,bool curb=false,bool curbAtA=false,bool nativeRows=false,Entity owner=default,float scale=.125f,bool world=false,bool reverse=false)
        {
            var material=record.HoverPreview!=null?null:PavingMaterial(style);
            PavingSurfaceGeometry.Build(a,b,out var positions,out var indices,nativeRows?8:0);
            if(indices.Count==0)return phase;
            if(curb)
            {
                PaintCurbLane(owner,record,a,b,curbAtA);
            }
            // Preserve a physical curb/gutter band even where a corner narrows.
            if(curb)PavingSurfaceGeometry.Inset(positions,curbAtA,.6f);
            // Start corners end at edge phase zero, after the physical inset.
            if(float.IsNaN(phase)){var measured=PavingSurfaceGeometry.RibbonUV(positions);phase=-measured[measured.Count-1].y*8;}
            var textureUV=PavingSurfaceGeometry.RibbonUV(positions,phase);
            float end=textureUV[textureUV.Count-1].y*8;
            PavingPattern.Map(positions,textureUV,positions[reverse?1:0],positions[positions.Count-(reverse?1:2)],end-phase,phase,math.distance(positions[0],positions[1]),reverse,scale,world);
            CreatePavingMesh(record,material,positions,indices,textureUV);
            return end;
        }
        void CreatePavingMesh(Record record,Material material,List<float3> positions,List<int> indices,List<float2> textureUV,float lift=.012f,bool hardEdges=false,string resultKey=null)
        {
            if(record.HoverPreview!=null){record.HoverPreview.Add(positions,indices,lift);return;}
            if(record.BatchPaving){AppendPavingBatch(record,material,positions,indices,textureUV,lift,hardEdges,resultKey);return;}
            UploadPavingMesh(record,material,positions,indices,textureUV,lift,hardEdges);
        }
        void UploadPavingMesh(Record record,Material material,List<float3> positions,List<int> indices,List<float2> textureUV,float lift,bool hardEdges,string renderKey=null,PavingRenderData ready=null){
            foreach(var step in UploadPavingMeshSteps(record,material,positions,indices,textureUV,lift,hardEdges,renderKey,ready)){}
        }
        IEnumerable<int> UploadPavingMeshSteps(Record record,Material material,List<float3> positions,List<int> indices,List<float2> textureUV,float lift,bool hardEdges,string renderKey=null,PavingRenderData ready=null){
            using(var steps=UploadPavingMeshCore(record,material,positions,indices,textureUV,lift,hardEdges,renderKey,ready).GetEnumerator()){
                while(true){bool more;using(TestTrace.Measure("PavingSurface.CreatePavingMesh"))more=steps.MoveNext();if(!more)break;TestTrace.Count("paving.uploadSteps");yield return steps.Current;}
            }
        }
        IEnumerable<int> UploadPavingMeshCore(Record record,Material material,List<float3> positions,List<int> indices,List<float2> textureUV,float lift,bool hardEdges,string renderKey=null,PavingRenderData ready=null)
        {
            record.PavingRenderHistory=renderKey;
            if(indices.Count==0)yield break;
            var vertices=new List<Vector3>(positions.Count);var uv=new List<Vector2>(positions.Count);var triangles=new List<int>(indices.Count);
            var anchor=positions[0];
            for(int begin=0;begin<positions.Count;begin+=512){
                using(TestTrace.Measure("PavingUpload.Vertices"))for(int i=begin;i<Math.Min(begin+512,positions.Count);i++){vertices.Add((Vector3)(positions[i]-anchor));var tex=textureUV[i];uv.Add(new Vector2(tex.x,tex.y));}
                yield return 0;
            }
            if(record.PavingFaces==null)record.PavingFaces=new HashSet<PavingFaceKey>();
            int faceCursor=0;
            while(faceCursor+2<indices.Count){
                var faceWatch=System.Diagnostics.Stopwatch.StartNew();int examined=0,gcBefore=GC.CollectionCount(0);
                using(TestTrace.Measure("PavingUpload.Faces")){
                    do{
                        int i=faceCursor;faceCursor+=3;examined++;
                        var key=new PavingFaceKey(positions[indices[i]],positions[indices[i+1]],positions[indices[i+2]]);
                        bool added=record.PavingFaces.Add(key);
                        if(ready!=null||added){triangles.Add(indices[i]);triangles.Add(indices[i+1]);triangles.Add(indices[i+2]);}
                    }while(faceCursor+2<indices.Count&&examined<512&&(examined%16!=0||faceWatch.Elapsed.TotalMilliseconds<1));
                }
                if(GC.CollectionCount(0)!=gcBefore)TestTrace.Count("paving.faceSliceGc");
                TestTrace.Count("paving.facesExamined",examined);
                if(faceCursor+2<indices.Count&&examined<512)TestTrace.Count("paving.faceTimeYield");
                yield return 0;
            }
            if(triangles.Count==0)yield break;
            var normals=ready!=null||!hardEdges?new List<Vector3>(positions.Count):null;
            if(ready!=null){foreach(var n in ready.Normals)normals.Add((Vector3)n);}
            else if(!hardEdges)using(TestTrace.Measure("PavingRender.Normals")){
                var sums=new Dictionary<int3,float3>();
                for(int i=0;i<triangles.Count;i+=3){
                    var n=math.cross(positions[triangles[i+1]]-positions[triangles[i]],positions[triangles[i+2]]-positions[triangles[i]]);
                    for(int j=0;j<3;j++){var key=(int3)math.round(positions[triangles[i+j]]*1000);sums.TryGetValue(key,out var sum);sums[key]=sum+n;}
                }
                foreach(var point in positions){sums.TryGetValue((int3)math.round(point*1000),out var n);normals.Add((Vector3)math.normalizesafe(n,new float3(0,1,0)));}
            }
            yield return 0;
            int style=0;foreach(var pair in pavingMaterials)if(pair.Value==material){style=pair.Key;break;}
            var reused=TakePavingSurface(material,lift,hardEdges,IsPavingFinish(style));
            var mesh=reused?.Mesh??new Mesh{name="RSIK native sidewalk ribbon",hideFlags=HideFlags.HideAndDontSave};
            GameObject go=reused?.Object;bool committed=false;
            try
            {
                if(go!=null)go.SetActive(false);
                var format=RenderReusePolicy.WideIndices(vertices.Count)?IndexFormat.UInt32:IndexFormat.UInt16;
                bool sameTopology=reused!=null&&mesh.indexFormat==format&&mesh.vertexCount==vertices.Count&&RenderReusePolicy.SameIndices(reused.Indices,triangles);
                using(TestTrace.Measure("PavingUpload.MeshBuffers")){
                if(!sameTopology){mesh.Clear();if(mesh.indexFormat!=format)mesh.indexFormat=format;}
                mesh.SetVertices(vertices);mesh.SetUVs(0,uv);if(!sameTopology)mesh.SetTriangles(triangles,0,false);
                else TestTrace.Count("paving.topologyReused");
                }
                yield return 0;
                using(TestTrace.Measure("PavingUpload.NormalsTangents")){
                if(ready!=null){
                    mesh.SetNormals(normals);var tangents=new List<Vector4>(ready.Tangents.Count);foreach(var t in ready.Tangents)tangents.Add((Vector4)t);mesh.SetTangents(tangents);
                }else{using(TestTrace.Measure("PavingRender.UnityNormalsTangents")){if(hardEdges)mesh.RecalculateNormals();else mesh.SetNormals(normals);mesh.RecalculateTangents();}}
                mesh.RecalculateBounds();
                }
                yield return 0;
                if(ready==null&&renderKey!=null&&Mod.PavingRenders!=null){
                    // Only finalized, deduplicated output is committed. Bounds/Unity ownership stay live.
                    using(TestTrace.Measure("PavingBatch.Store")){
                        var baked=new PavingRenderData{Positions=positions,UV=textureUV,Indices=triangles,Normals=new List<float3>(),Tangents=new List<float4>()};
                        var ns=new List<Vector3>();var ts=new List<Vector4>();mesh.GetNormals(ns);mesh.GetTangents(ts);
                        foreach(var n in ns)baked.Normals.Add((float3)n);foreach(var t in ts)baked.Tangents.Add((float4)t);
                        try{Mod.PavingRenders.PutRaw(renderKey,baked.Encode());}catch(Exception error){TestTrace.Event("PAVING_RENDER_CACHE","store skipped: "+error.Message);}
                    }
                }
                yield return 0;
                using(TestTrace.Measure("PavingUpload.Register")){
                if(go==null)go=new GameObject("RSIK sidewalk surface"){hideFlags=HideFlags.HideAndDontSave};
                go.SetActive(false);
                go.transform.position=(Vector3)(anchor+new float3(0,lift,0));
                (go.GetComponent<MeshFilter>()??go.AddComponent<MeshFilter>()).sharedMesh=mesh;
                var renderer=go.GetComponent<MeshRenderer>()??go.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
                renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=true;
                }
                yield return 0;
                TestTrace.Count(reused==null?"paving.meshCreated":"paving.meshReused");TestTrace.Count("paving.verticesCreated",vertices.Count);TestTrace.Count("paving.trianglesCreated",triangles.Count/3);
                using(RuntimeCostTrace.Measure("WalkFootprint"))using(TestTrace.Measure("PavingUpload.WalkFootprint")){
                if(IsPavingFinish(style)){
                    if(record.WalkSurface==null)record.WalkSurface=new SidewalkFootprint();
                    var walkPoints=new List<float3>(positions.Count);foreach(var point in positions)walkPoints.Add(point+new float3(0,lift,0));
                    record.WalkSurface.Add(walkPoints,triangles);
                }
                }
                record.PavingSurfaces.Add(new PavingSurfaceInstance{Object=go,Mesh=mesh,Style=style,Material=material,Lift=lift,Hard=hardEdges,Indices=triangles});
                go.SetActive(true);committed=true;TestTrace.Count("paving.uploadCommitted");
            }
            finally{if(!committed){if(go!=null)UnityEngine.Object.Destroy(go);UnityEngine.Object.Destroy(mesh);TestTrace.Count("paving.uploadAborted");}}
        }
        void DisposePavingMaterials()
        {
            ClearPavingHover();PavingMeshGeometry.ClearSourceCache();
            NodeSubdivisionPlan.Clear();
            Geometry.Arc.ClearCache();
            roadAnalysis.Clear();outerRoadAnalysis.Clear();sidewalkMaskCache.Clear();assembledWalks.Clear();roadClipKey.Clear();walkProofFrame.Clear();RoadSurfaceFootprint.ClearCache();
            ClearPavingFingerprints();failedBundlePrefabs.Clear();bundleDiagnosticCounts.Clear();
            pavingUvJobsDisabled=false;pavingUvRoadChecks=pavingUvCornerChecks=0;
            pavingTemplates.Clear();redMaterialRetry=0;surfaceById.Clear();surfaceByKey.Clear();waitingForSurface.Clear();surfaceCatalogReady=false;SurfaceCatalog="[]";nextSurfaceHandle=FirstSurfaceHandle;
            foreach(var material in pavingMaterials.Values)UnityEngine.Object.Destroy(material);pavingMaterials.Clear();
            DisposeSideRoadMaterials();
            foreach(var texture in pavingTextures)texture.Unload();pavingTextures.Clear();
        }
    }
}
