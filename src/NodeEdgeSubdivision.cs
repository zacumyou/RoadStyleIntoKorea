using System;
using System.Collections.Generic;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
    // Per-mesh vertex IDs include the source UV seam and the ancestry of new
    // midpoints. Two different corners may share a position without sharing a UV.
    internal sealed class NodeEdgeSubdivision {
        const int MaxVertices=16384,MaxOutputIndices=98304;
        struct Corner {
            internal float3 Point;
            internal float2 UV;
            internal int OutputPlusOne;
        }
        Corner[] corners=Array.Empty<Corner>();
        int count;
        readonly Dictionary<int,int> midpoints=new Dictionary<int,int>();
        readonly Dictionary<float3,int> weld=new Dictionary<float3,int>();
        readonly List<int> firstUse=new List<int>();
        readonly List<int> indices=new List<int>();

        // Work is staged until the whole mesh succeeds. Excessively large or
        // non-finite inputs can then use the original splitter with untouched lists.
        internal bool TryBuild(List<float3> points,List<int> faces,List<float2> uv){
            count=points.Count;
            if(count>MaxVertices||count==0)return false;
            midpoints.Clear();weld.Clear();firstUse.Clear();indices.Clear();
            if(corners.Length<count)Array.Resize(ref corners,math.ceilpow2(count));
            for(int i=0;i<count;i++){
                var p=points[i];var t=uv[i];
                if(!math.all(math.isfinite(p))||!math.all(math.isfinite(t)))return false;
                corners[i]=new Corner{Point=p,UV=t};
            }
            for(int i=0;i<faces.Count;i+=3){
                int a=faces[i],b=faces[i+1],c=faces[i+2];
                var pa=corners[a].Point;var pb=corners[b].Point;var pc=corners[c].Point;
                if(!Split(a,b,c,math.distancesq(pa,pb),math.distancesq(pb,pc),math.distancesq(pc,pa),0))return false;
            }
            // Transfer independently owned results once, with their final sizes known.
            points.Clear();uv.Clear();
            if(points.Capacity<firstUse.Count)points.Capacity=firstUse.Count;
            if(uv.Capacity<firstUse.Count)uv.Capacity=firstUse.Count;
            foreach(int id in firstUse){points.Add(corners[id].Point);uv.Add(corners[id].UV);}
            faces.Clear();
            if(faces.Capacity<indices.Count)faces.Capacity=indices.Count;
            faces.AddRange(indices);
            return true;
        }
        bool Split(int a,int b,int c,float ab,float bc,float ca,int depth){
            if(depth==8||!(math.max(ab,math.max(bc,ca))>16)){
                if(indices.Count+3>MaxOutputIndices)return false;
                Emit(a);Emit(b);Emit(c);return true;
            }
            // Keep longest-edge ties and depth-first terminal corner order identical to SplitLong.
            if(bc>ab&&bc>=ca){
                int oldA=a;a=b;b=c;c=oldA;
                bc=ca;ca=ab;
            }else if(ca>ab&&ca>bc){
                int oldC=c;c=b;b=a;a=oldC;
                ca=bc;bc=ab;
            }
            int mid=Midpoint(a,b);
            if(mid<0)return false;
            var p=corners[mid].Point;
            float am=math.distancesq(corners[a].Point,p),mb=math.distancesq(p,corners[b].Point),mc=math.distancesq(p,corners[c].Point);
            return Split(a,mid,c,am,mc,ca,depth+1)&&Split(mid,b,c,mb,bc,mc,depth+1);
        }
        int Midpoint(int a,int b){
            int key=math.min(a,b)*MaxVertices+math.max(a,b);
            bool found=midpoints.TryGetValue(key,out int mid);
#if MIDPOINT_COUNTS
            MidpointCounts.Visit(corners[a].Point,corners[b].Point,corners[a].UV,corners[b].UV,!found);
#endif
            if(found)return mid;
            if(count==MaxVertices)return -1;
            var p=(corners[a].Point+corners[b].Point)*.5f;
            var uv=(corners[a].UV+corners[b].UV)*.5f;
            if(!math.all(math.isfinite(p))||!math.all(math.isfinite(uv)))return -1;
            if(count==corners.Length)Array.Resize(ref corners,math.min(MaxVertices,corners.Length*2));
            mid=count++;corners[mid]=new Corner{Point=p,UV=uv};midpoints.Add(key,mid);return mid;
        }
        void Emit(int id){
            ref var corner=ref corners[id];
            int output=corner.OutputPlusOne-1;
            if(output<0){
                if(!weld.TryGetValue(corner.Point,out output)){
                    output=firstUse.Count;weld.Add(corner.Point,output);firstUse.Add(id);
                }
                corner.OutputPlusOne=output+1;
            }
            indices.Add(output);
        }
    }
}
