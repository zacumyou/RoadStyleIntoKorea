using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Rendering;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
    sealed class PavingHover {
        internal Entity Edge;
        internal List<PavingRegion> Regions;
        internal int Revision;
        internal IEnumerator<int> Work;
        internal readonly List<Mesh> Meshes=new List<Mesh>();
        // Keep only open edges. The native overlay outlines actual cuts and bends.
        internal readonly Dictionary<(int3,int3),Line3.Segment> Outline=new Dictionary<(int3,int3),Line3.Segment>();
        static bool Earlier(int3 a,int3 b)=>a.x!=b.x?a.x<b.x:a.z!=b.z?a.z<b.z:a.y<b.y;
        void Boundary(float3 a,float3 b){
            int3 x=(int3)math.round(a*1000),y=(int3)math.round(b*1000);
            if(x.Equals(y))return;
            var key=Earlier(x,y)?(x,y):(y,x);
            if(!Outline.Remove(key))Outline.Add(key,new Line3.Segment(a,b));
        }
        internal bool Contains(PavingRegion part)=>Regions.Exists(r=>r.Section==part.Section&&r.Kind==part.Kind&&r.Min==part.Min&&r.Max==part.Max);
        internal void Add(List<float3> positions,List<int> indices,float lift){
            if(indices.Count==0)return;
            var points=new List<Vector3>(positions.Count);
            foreach(var p in positions)points.Add((Vector3)(p+new float3(0,lift+.035f,0)));
            for(int i=0;i+2<indices.Count;i+=3){
                float3 a=points[indices[i]],b=points[indices[i+1]],c=points[indices[i+2]];
                Boundary(a,b);Boundary(b,c);Boundary(c,a);
            }
            var mesh=new Mesh{hideFlags=HideFlags.HideAndDontSave};
            try{
                if(RenderReusePolicy.WideIndices(points.Count))mesh.indexFormat=IndexFormat.UInt32;
                mesh.SetVertices(points);mesh.SetTriangles(indices,0);mesh.UploadMeshData(true);Meshes.Add(mesh);
            }catch{UnityEngine.Object.Destroy(mesh);throw;}
        }
    }
    PavingHover pavingHover;
    Material pavingHighlight;
    IEnumerable<int> BuildPavingHover(PavingHover h) {
        var record=new Record{HoverPreview=h};
        var shape=EntityManager.GetComponentData<EdgeGeometry>(h.Edge);
        var openings=SideRoadOpenings(h.Edge,false);
        var cells=openings.Count==0?null:SideRoadCutGeometry.Cells(openings);
        var ends=EntityManager.GetComponentData<Edge>(h.Edge);
        foreach(var region in h.Regions)
            foreach(var step in PaintNativePavingSteps(h.Edge,record,1,region,shape,cells,false,.125f,""))yield return step;
        foreach(var node in new[]{ends.m_Start,ends.m_End})
            foreach(var step in CornerPavingSteps(node,record))yield return step;
    }
    internal void ClearPavingHover(){
        if(pavingHover!=null){
            pavingHover.Work?.Dispose();foreach(var mesh in pavingHover.Meshes)UnityEngine.Object.Destroy(mesh);pavingHover=null;
        }
        if(pavingHighlight!=null){UnityEngine.Object.Destroy(pavingHighlight);pavingHighlight=null;}
    }
    internal void DrawPavingHover(Entity edge,PavingRegion selected) {
        if(pavingHover==null||pavingHover.Edge!=edge||pavingHover.Revision!=toolRevision||!pavingHover.Contains(selected)){
            if(pavingHover!=null){pavingHover.Work?.Dispose();foreach(var mesh in pavingHover.Meshes)UnityEngine.Object.Destroy(mesh);}
            pavingHover=new PavingHover{Edge=edge,Revision=toolRevision,Regions=PavingGroup(edge,selected)};
            pavingHover.Work=BuildPavingHover(pavingHover).GetEnumerator();
        }
        if(pavingHover.Work!=null){
            var timer=System.Diagnostics.Stopwatch.StartNew();
            do{if(!pavingHover.Work.MoveNext()){pavingHover.Work.Dispose();pavingHover.Work=null;break;}}while(timer.Elapsed.TotalMilliseconds<1.5);
        }
        if(pavingHover.Work==null&&pavingHover.Outline.Count>0){
            var overlay=World.GetOrCreateSystemManaged<OverlayRenderSystem>();var buffer=overlay.GetBuffer(out var writer);writer.Complete();
            var outline=S.Enabled?new Color(.28f,.85f,1,.85f):new Color(1,.3f,.2f,.85f);
            foreach(var line in pavingHover.Outline.Values)buffer.DrawLine(outline,line,.065f);
            overlay.AddBufferWriter(default);
        }
        if(pavingHighlight==null){
            var shader=Shader.Find("HDRP/Unlit");if(shader==null)return;
            pavingHighlight=new Material(shader){name="RSIK paving hover",hideFlags=HideFlags.HideAndDontSave};
            pavingHighlight.SetFloat("_SurfaceType",1);pavingHighlight.SetFloat("_BlendMode",0);
            pavingHighlight.SetFloat("_TransparentZWrite",0);pavingHighlight.renderQueue=(int)RenderQueue.Transparent;
            HDMaterial.ValidateMaterial(pavingHighlight);
        }
        pavingHighlight.SetColor("_UnlitColor",S.Enabled?new Color(.10f,.76f,1,.48f):new Color(1,.22f,.12f,.45f));
        foreach(var mesh in pavingHover.Meshes)Graphics.DrawMesh(mesh,Matrix4x4.identity,pavingHighlight,0,null,0,null,ShadowCastingMode.Off,false);
    }
 }
}