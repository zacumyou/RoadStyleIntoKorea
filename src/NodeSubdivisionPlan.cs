using System;
using System.Collections.Generic;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
    // Only connectivity crosses mesh boundaries. World lengths and exact coordinate
    // welding are evaluated for each owner, including coincident positions with distinct UVs.
    internal sealed class NodeSubdivisionPlan {
        readonly int[] sourceFaces, firstUse, orderedFaces;
        readonly int2[] edges;
        readonly int vertexCount;
        internal const int MaxVertices=4096, MaxIndices=12288;

        NodeSubdivisionPlan(List<int> faces,int count){
            vertexCount=count;sourceFaces=faces.ToArray();
            var used=new List<int>();var seen=new int[count];
            orderedFaces=new int[faces.Count];
            for(int i=0;i<faces.Count;i++){
                int source=faces[i];
                if(seen[source]==0){used.Add(source);seen[source]=used.Count;}
                orderedFaces[i]=seen[source]-1;
            }
            firstUse=used.ToArray();
            var unique=new HashSet<int>();var pairs=new List<int2>();
            for(int i=0;i<faces.Count;i+=3){
                AddEdge(faces[i],faces[i+1],unique,pairs);
                AddEdge(faces[i+1],faces[i+2],unique,pairs);
                AddEdge(faces[i+2],faces[i],unique,pairs);
            }
            edges=pairs.ToArray();
        }
        static void AddEdge(int a,int b,HashSet<int> unique,List<int2> pairs){
            int key=Math.Min(a,b)*MaxVertices+Math.Max(a,b);
            if(unique.Add(key))pairs.Add(new int2(a,b));
        }
        static bool Matches(int[] saved,List<int> faces){
            if(saved.Length!=faces.Count)return false;
            for(int i=0;i<saved.Length;i++)if(saved[i]!=faces[i])return false;
            return true;
        }
        sealed class Workspace {
            internal readonly NodeSubdivisionPlan[] Plans=new NodeSubdivisionPlan[4];
            int next,admit;
            readonly int4[] recent=new int4[4];
            internal readonly Dictionary<float3,int> Weld=new Dictionary<float3,int>();
            internal NodeEdgeSubdivision Splitter;
            internal float3[] Points;internal float2[] UV;internal int[] Remap;

            internal NodeSubdivisionPlan Find(List<int> faces,int count){
                foreach(var plan in Plans)
                    if(plan!=null&&plan.vertexCount==count&&Matches(plan.sourceFaces,faces))return plan;
                // The sample only admits candidates. Always compile from the current full
                // list and compare every index on reuse, even if two samples collide.
                var sample=new int4(count,faces.Count,faces[0],faces[faces.Count/2]);
                for(int i=0;i<recent.Length;i++)if(recent[i].Equals(sample)){
                    var plan=new NodeSubdivisionPlan(faces,count);
                    Plans[next]=plan;next=(next+1)%Plans.Length;recent[i]=default;
                    return plan;
                }
                recent[admit]=sample;admit=(admit+1)%recent.Length;
                return null;
            }
            internal void CopyInput(List<float3> points,List<float2> uv){
                if(Points==null||Points.Length<points.Count){
                    Points=new float3[points.Count];UV=new float2[points.Count];Remap=new int[points.Count];
                }
                points.CopyTo(Points);uv.CopyTo(UV);
            }
        }
        [ThreadStatic] static Workspace scratch;
        internal static void Clear(){scratch=null;}
#if NODE_PLAN_COUNTS
        internal static long FastMeshes,CheckedEdges,FirstUseLookups,FallbackFaces;
#endif
        // Inputs come directly from Build and are exclusively owned across its yield.
        // On fallback they are still untouched, so recursive splitting sees the original mesh.
        internal static void SubdivideOwned(ref List<float3> points,ref List<int> faces,ref List<float2> uv){
            if(points.Count<=MaxVertices&&faces.Count>=3&&faces.Count<=MaxIndices&&faces.Count%3==0){
                var work=scratch??(scratch=new Workspace());
                var plan=work.Find(faces,points.Count);
                if(plan!=null&&plan.CanUseUnsplit(points)){
                    plan.WeldOwned(work,points,faces,uv);
#if NODE_PLAN_COUNTS
                    FastMeshes++;FirstUseLookups+=plan.firstUse.Length;
#endif
                    return;
                }
                var splitter=work.Splitter??(work.Splitter=new NodeEdgeSubdivision());
                if(splitter.TryBuild(points,faces,uv))return;
            }
#if NODE_PLAN_COUNTS
            FallbackFaces+=faces.Count/3;
#endif
            PavingUVPolicy.SubdivideNode(ref points,ref faces,ref uv);
        }
        bool CanUseUnsplit(List<float3> points){
            for(int i=0;i<edges.Length;i++){
                var edge=edges[i];
#if NODE_PLAN_COUNTS
                CheckedEdges++;
#endif
                if(!(math.distancesq(points[edge.x],points[edge.y])<=16f)){
                    // A stretched template often fails on the same edge in the next piece.
                    // Change only the order of checks, never the output order.
                    edges[i]=edges[0];edges[0]=edge;
                    return false;
                }
            }
            return true;
        }
        void WeldOwned(Workspace work,List<float3> points,List<int> faces,List<float2> uv){
            work.CopyInput(points,uv);
            points.Clear();uv.Clear();work.Weld.Clear();
            foreach(int source in firstUse){
                var p=work.Points[source];
                if(!work.Weld.TryGetValue(p,out int index)){
                    index=points.Count;work.Weld.Add(p,index);points.Add(p);uv.Add(work.UV[source]);
                }
                work.Remap[source]=index;
            }
            if(points.Count==firstUse.Length){
                faces.Clear();faces.AddRange(orderedFaces);
            }else{
                for(int i=0;i<sourceFaces.Length;i++)faces[i]=work.Remap[sourceFaces[i]];
            }
        }
    }
}
