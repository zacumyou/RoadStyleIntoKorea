using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Mathematics;
namespace RoadStyleIntoKorea
{
    // Clip AFTER deformation: interpolating a clipped vertex on the Bezier would
    // put it below the original planar triangle at a change of grade.
    internal static class PavingMeshGeometry
    {
        struct Vertex { internal float X;internal float3 Position;internal float2 UV; }
        // Constant for every vertex at the same longitudinal coordinate. Preserve
        // the original arithmetic; cache only within this one immutable build.
        struct Section {
            internal float3 Left,Right;internal float Distance,T;
            internal float4 Target;internal float A,B,C,D,E,F;internal bool Sync;
            internal float Map(float x)=>!Sync?x:
                math.saturate((x-A)/(B-A))*Target.x+math.saturate((x-B)/(C-B))*(Target.y-Target.x)
                +math.saturate((x-C)/(D-C))*(Target.z-Target.y)+math.saturate((x-D)/(E-D))*(Target.w-Target.z)
                +math.saturate((x-E)/(F-E))*(1-Target.w);
        }
        static Section MakeSection(float s,Bezier4x3 a,Bezier4x3 b,Bezier4x3 c,Bezier4x3 d,Geometry.Arc first,Geometry.Arc second,bool node,NodeSurfaceSync sync){
            float t=s<=1?s:s-1;
            var value=new Section{T=t,Left=Geometry.Position(s<=1?a:c,t),Right=Geometry.Position(s<=1?b:d,t),Distance=(s<=1?first.Distance(t):first.Length+second.Distance(t))/8,Sync=node&&sync.Enabled};
            if(value.Sync){
                float start=math.distance(a.a.xz,b.a.xz),end=math.distance(a.d.xz,b.d.xz);
                float u=math.saturate(t*.5f),blend=2*u*u*(3-2*u);
                value.Target=math.lerp(sync.Source*start,sync.Target*end,blend)/math.max(.000001f,math.lerp(start,end,blend));
                value.C=math.min(sync.Source.z,sync.Source.y);value.D=math.max(value.C+.000001f,sync.Source.z);
                value.B=math.min(value.C-.000001f,sync.Source.x);value.E=math.max(value.D+.000001f,sync.Source.w);
                value.A=math.min(value.B-.000001f,0);value.F=math.max(value.E+.000001f,1);
            }
            return value;
        }
        // Source-space clipping depends on the prefab and section dimensions, not
        // world curves or target sync knots. Share this immutable preparation across
        // owners, but always deform/clip against the current road afterwards.
        readonly struct SourceKey:System.IEquatable<SourceKey>{
            readonly float3[] points;readonly int[] faces;readonly float3 offset;readonly float2 sign;
            readonly float4 dimensions,knots;readonly bool sync;
            internal SourceKey(float3[] p,int[] f,float3 o,float2 s,float length,float width,float min,float max,NodeSurfaceSync n){
                points=p;faces=f;offset=o;sign=s;dimensions=new float4(length,width,min,max);sync=n.Enabled;knots=sync?n.Source:default;
            }
            public bool Equals(SourceKey k)=>ReferenceEquals(points,k.points)&&ReferenceEquals(faces,k.faces)&&offset.Equals(k.offset)&&sign.Equals(k.sign)&&dimensions.Equals(k.dimensions)&&knots.Equals(k.knots)&&sync==k.sync;
            public override bool Equals(object o)=>o is SourceKey k&&Equals(k);
            public override int GetHashCode(){unchecked{return (((((points.GetHashCode()*397^faces.GetHashCode())*397^offset.GetHashCode())*397^sign.GetHashCode())*397^dimensions.GetHashCode())*397^knots.GetHashCode())*397^sync.GetHashCode();}}
        }
        sealed class PreparedSource{internal float3[] Points;internal int[] Faces;internal long Used;internal int Bytes;}
        static readonly Dictionary<SourceKey,PreparedSource> preparedSources=new Dictionary<SourceKey,PreparedSource>();
        static long sourceUse;static int sourceBytes;
        internal static int SourceCacheHits,SourceCacheMisses;
        internal static int SourceCacheBytes=>sourceBytes;
        internal static void ClearSourceCache(){preparedSources.Clear();sourceBytes=0;sourceUse=0;SourceCacheHits=SourceCacheMisses=0;}
        static void PrepareNodeSource(ref float3[] source,ref int[] triangles,float3 offset,float2 sign,float length,float width,float min,float max,NodeSurfaceSync sync){
            var key=new SourceKey(source,triangles,offset,sign,length,width,min,max,sync);
            if(preparedSources.TryGetValue(key,out var saved)){saved.Used=++sourceUse;source=saved.Points;triangles=saved.Faces;SourceCacheHits++;return;}
            int inputBytes=source.Length*12+triangles.Length*4;
            SourceCacheMisses++;ClipNodeSource(ref source,ref triangles,offset,sign,length,width,min,max,sync);
            int bytes=inputBytes+source.Length*12+triangles.Length*4;const int maximum=8*1024*1024;
            if(bytes>maximum)return;
            while(preparedSources.Count>=128||sourceBytes+bytes>maximum){
                SourceKey oldest=default;long used=long.MaxValue;
                foreach(var entry in preparedSources)if(entry.Value.Used<used){oldest=entry.Key;used=entry.Value.Used;}
                sourceBytes-=preparedSources[oldest].Bytes;preparedSources.Remove(oldest);
            }
            preparedSources.Add(key,new PreparedSource{Points=source,Faces=triangles,Bytes=bytes,Used=++sourceUse});sourceBytes+=bytes;
        }
        internal static void Build(float3[] source,int[] triangles,float3 offset,float2 sign,float length,float width,
            float min,float max,Bezier4x3 startLeft,Bezier4x3 startRight,Bezier4x3 endLeft,Bezier4x3 endRight,
            out List<float3> positions,out List<int> indices,out List<float2> uv,bool node=false,NodeSurfaceSync sync=default,List<float3> minBorder=null,List<float3> maxBorder=null,PavingNodeWarp warp=null)
        {
            positions=new List<float3>();indices=new List<int>();uv=new List<float2>();
            if(source.Length==0||length<=0||width<=0)return;
            if(node)PrepareNodeSource(ref source,ref triangles,offset,sign,length,width,min,max,sync);
            float top=float.MinValue;foreach(var p in source)top=math.max(top,p.y);
            float mid=.5f+(min+max)*.5f/width;
            var first=new Geometry.Arc(Lerp(startLeft,startRight,mid));var second=new Geometry.Arc(Lerp(endLeft,endRight,mid));
            var transformed=new Vertex[source.Length];
            var sections=new Dictionary<float,Section>();
            for(int i=0;i<source.Length;i++)
            {
                var local=source[i]*new float3(sign.x,1,sign.y)+offset;
                float s=math.clamp(1+local.z/(length*.5f),0,node?1:2);
                if(!sections.TryGetValue(s,out var section)){section=MakeSection(s,startLeft,startRight,endLeft,endRight,first,second,node,sync);sections.Add(s,section);}
                float x=section.Map(math.saturate(.5f+local.x/width));
                if(node&&warp!=null)x=warp.Map(x,section.T,startLeft,startRight,sync);
                var p=math.lerp(section.Left,section.Right,x)+new float3(0,local.y,0);
                transformed[i]=new Vertex{X=local.x,Position=p,UV=new float2((local.x-min)/8,section.Distance)};
            }
            // Reuse local scratch buffers; no per-triangle temporary allocations.
            var polygon=new List<Vertex>(6);var scratch=new List<Vertex>(6);
            for(int i=0;i+2<triangles.Length;i+=3)
            {
                int ia=triangles[i],ib=triangles[i+1],ic=triangles[i+2];
                if(ia<0||ib<0||ic<0||ia>=source.Length||ib>=source.Length||ic>=source.Length)continue;
                if(node&&(OutsideNode(source[ia].z,sign.y,offset.z,length)||OutsideNode(source[ib].z,sign.y,offset.z,length)||OutsideNode(source[ic].z,sign.y,offset.z,length)))continue;
                // Lower curb/bed faces are excluded in addition to the planted
                // material mask supplied by the caller (grass may be top-height).
                if(source[ia].y<top-.015f||source[ib].y<top-.015f||source[ic].y<top-.015f)continue;
                polygon.Clear();polygon.Add(transformed[ia]);polygon.Add(transformed[ib]);polygon.Add(transformed[ic]);
                Clip(polygon,scratch,min,true);Clip(scratch,polygon,max,false);
                if(polygon.Count<3)continue;
                // Export the already deformed AND clipped triangle edges. A new
                // Bezier evaluated at the clip coordinate does not follow these
                // edges around a node, even when source/target sync knots match.
                for(int j=0;j<polygon.Count;j++){
                    var a=polygon[j];var b=polygon[(j+1)%polygon.Count];
                    if(math.distancesq(a.Position,b.Position)<.00000001f)continue;
                    if(minBorder!=null&&math.abs(a.X-min)<.0001f&&math.abs(b.X-min)<.0001f){minBorder.Add(a.Position);minBorder.Add(b.Position);}
                    if(maxBorder!=null&&math.abs(a.X-max)<.0001f&&math.abs(b.X-max)<.0001f){maxBorder.Add(a.Position);maxBorder.Add(b.Position);}
                }
                int begin=positions.Count;
                foreach(var v in polygon){positions.Add(v.Position);uv.Add(v.UV);}
                for(int j=1;j+1<polygon.Count;j++)
                {
                    float y=math.cross(polygon[j].Position-polygon[0].Position,polygon[j+1].Position-polygon[0].Position).y;
                    if(!math.isfinite(y)||math.abs(y)<.000001f)continue;
                    indices.Add(begin);indices.Add(begin+(y>0?j:j+1));indices.Add(begin+(y>0?j+1:j));
                }
            }
        }
        // Clip in source space before nonlinear node synchronization. Preserve triangles
        // crossing the half-mesh boundary and evaluate clip edges through the shader map.
        static void ClipNodeSource(ref float3[] source,ref int[] triangles,float3 offset,float2 sign,float length,float width,float min,float max,NodeSurfaceSync sync){
            var points=new List<float3>();var faces=new List<int>();
            var xs=new List<float>{min,max};
            if(sync.Enabled)for(int k=0;k<4;k++){float x=(sync.Source[k]-.5f)*width;if(x>min+.0001f&&x<max-.0001f)xs.Add(x);}
            xs.Sort();
            for(int i=0;i+2<triangles.Length;i+=3){
                int a=triangles[i],b=triangles[i+1],c=triangles[i+2];if(a<0||b<0||c<0||a>=source.Length||b>=source.Length||c>=source.Length)continue;
                var polygon=new List<float3>{source[a]*new float3(sign.x,1,sign.y)+offset,source[b]*new float3(sign.x,1,sign.y)+offset,source[c]*new float3(sign.x,1,sign.y)+offset};
                polygon=ClipLocal(ClipLocal(polygon,-length*.5f,2,true),0,2,false);
                if(polygon.Count<3)continue;
                for(int x=0;x+1<xs.Count;x++){
                    var band=ClipLocal(ClipLocal(polygon,xs[x],0,true),xs[x+1],0,false);if(band.Count<3)continue;
                    float bandMin=float.MaxValue,bandMax=float.MinValue;
                    foreach(var vertex in band){bandMin=math.min(bandMin,vertex.z);bandMax=math.max(bandMax,vertex.z);}
                    for(int z=0;z<32;z++){
                        float lo=math.lerp(-length*.5f,0,z/32f),hi=math.lerp(-length*.5f,0,(z+1)/32f);
                        // A convex clipped band cannot intersect a cell beyond
                        // its vertex bounds. Keep touching cells for identical seams.
                        if(bandMax<lo||bandMin>hi)continue;
                        var cell=ClipLocal(ClipLocal(band,lo,2,true),hi,2,false);if(cell.Count<3)continue;
                        int first=points.Count;foreach(var v in cell)points.Add((v-offset)/new float3(sign.x,1,sign.y));
                        for(int j=1;j+1<cell.Count;j++){faces.Add(first);faces.Add(first+j);faces.Add(first+j+1);}
                    }
                }
            }
            // Exact duplicates share deformation work, without welding nearby points
            // or changing triangle order. Retain all unique points, including unused ones.
            var unique=new List<float3>();var lookup=new Dictionary<float3,int>();var remap=new int[points.Count];
            for(int i=0;i<points.Count;i++){
                var p=points[i];if(!lookup.TryGetValue(p,out int index)){index=unique.Count;lookup.Add(p,index);unique.Add(p);}
                remap[i]=index;
            }
            for(int i=0;i<faces.Count;i++)faces[i]=remap[faces[i]];
            source=unique.ToArray();triangles=faces.ToArray();
        }
        static List<float3> ClipLocal(List<float3> input,float limit,int axis,bool lower){
            var result=new List<float3>();if(input.Count==0)return result;var previous=input[input.Count-1];bool was=lower?previous[axis]>=limit:previous[axis]<=limit;
            foreach(var current in input){bool inside=lower?current[axis]>=limit:current[axis]<=limit;
                if(inside!=was)result.Add(math.lerp(previous,current,(limit-previous[axis])/(current[axis]-previous[axis])));
                if(inside)result.Add(current);previous=current;was=inside;
            }return result;
        }
        static bool OutsideNode(float z,float sign,float offset,float length){float local=z*sign+offset;return local>.01f||local<-length*.5f-.01f;}
        internal static float3 Deform(float3 source,float3 offset,float2 sign,float length,float width,Bezier4x3 startLeft,Bezier4x3 startRight,Bezier4x3 endLeft,Bezier4x3 endRight,bool node,NodeSurfaceSync sync=default,PavingNodeWarp warp=null)
        {
            var local=source*new float3(sign.x,1,sign.y)+offset;
            float x=math.saturate(.5f+local.x/width),s=math.clamp(1+local.z/(length*.5f),0,node?1:2),t=s<=1?s:s-1;
            if(node){x=sync.Map(x,t,startLeft,startRight);if(warp!=null)x=warp.Map(x,t,startLeft,startRight,sync);}
            return math.lerp(Geometry.Position(s<=1?startLeft:endLeft,t),Geometry.Position(s<=1?startRight:endRight,t),x)+new float3(0,local.y,0);
        }
        static Bezier4x3 Lerp(Bezier4x3 a,Bezier4x3 b,float t)=>new Bezier4x3(math.lerp(a.a,b.a,t),math.lerp(a.b,b.b,t),math.lerp(a.c,b.c,t),math.lerp(a.d,b.d,t));
        static void Clip(List<Vertex> input,List<Vertex> result,float limit,bool lower)
        {
            result.Clear();if(input.Count==0)return;
            var previous=input[input.Count-1];bool wasInside=lower?previous.X>=limit:previous.X<=limit;
            foreach(var current in input)
            {
                bool inside=lower?current.X>=limit:current.X<=limit;
                if(inside!=wasInside)
                {
                    float t=(limit-previous.X)/(current.X-previous.X);
                    result.Add(new Vertex{X=limit,Position=math.lerp(previous.Position,current.Position,t),UV=math.lerp(previous.UV,current.UV,t)});
                }
                if(inside)result.Add(current);previous=current;wasInside=inside;
            }
        }
    }
}
