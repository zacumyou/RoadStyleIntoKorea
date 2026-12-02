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
            internal float3 Left,Right;internal float Distance;
            internal float4 Target;internal PavingNodeWarp.Row Warp;
        }
        readonly struct NodeRow {
            internal readonly float T,Blend;
            readonly float4 basis;
            internal NodeRow(float t){
                T=t;float u=1-t;
                basis=new float4(u*u*u,3*u*u*t,3*u*t*t,t*t*t);
                float v=math.saturate(t*.5f);Blend=2*v*v*(3-2*v);
            }
            internal float3 At(Bezier4x3 curve)=>basis.x*curve.a+basis.y*curve.b+basis.z*curve.c+basis.w*curve.d;
        }
        // Source knots and normalized X are invariant across owners of a prepared mesh.
        struct SyncWeights {
            float4 bands;float last;
            internal SyncWeights(float x,float4 source){
                float c=math.min(source.z,source.y),d=math.max(c+.000001f,source.z);
                float b=math.min(c-.000001f,source.x),e=math.max(d+.000001f,source.w);
                float a=math.min(b-.000001f,0),f=math.max(e+.000001f,1);
                bands=math.saturate((new float4(x)-new float4(a,b,c,d))/new float4(b-a,c-b,d-c,e-d));
                last=math.saturate((x-e)/(f-e));
            }
            internal float Map(float4 target)=>bands.x*target.x+bands.y*(target.y-target.x)
                +bands.z*(target.z-target.y)+bands.w*(target.w-target.z)+last*(1-target.w);
        }
        static Section RoadSection(float s,Bezier4x3 a,Bezier4x3 b,Bezier4x3 c,Bezier4x3 d,Geometry.Arc first,Geometry.Arc second){
            float t=s<=1?s:s-1;
            return new Section{Left=Geometry.Position(s<=1?a:c,t),Right=Geometry.Position(s<=1?b:d,t),Distance=first==null?0:(s<=1?first.Distance(t):first.Length+second.Distance(t))/8};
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
        struct LocalVertex { internal float X,Y,NormalizedX,U;internal int Row; }
        // A build is synchronous. Check the buffers out until the triangle sink has
        // returned; a nested build gets independent scratch and output lists always escape separately.
        sealed class BuildScratch {
            internal Vertex[] Vertices;
            internal Section[] Rows;
            internal float3[] FacePoints;
            internal float2[] FaceUV;
            internal int[] FaceIndices;
            float[] lengths;
            Bezier4x3 previous;
            internal float[] NodeDistances(Bezier4x3 curve){
                if(lengths!=null&&previous.a.Equals(curve.a)&&previous.b.Equals(curve.b)&&previous.c.Equals(curve.c)&&previous.d.Equals(curve.d))return lengths;
                if(lengths==null)lengths=new float[Geometry.Arc.Steps+1];
                Geometry.Arc.FillDistances(curve,lengths);previous=curve;return lengths;
            }
            internal readonly Dictionary<float,Section> RoadRows=new Dictionary<float,Section>();
            internal readonly List<Vertex> Polygon=new List<Vertex>(6),Clipped=new List<Vertex>(6);
            internal void Size(int vertices,int rows){
                if(Vertices==null||Vertices.Length<vertices)Vertices=new Vertex[vertices];
                if(rows>0&&(Rows==null||Rows.Length<rows))Rows=new Section[rows];
                RoadRows.Clear();
            }
        }
        [System.ThreadStatic] static BuildScratch spareScratch;
        sealed class PreparedSource{
            internal LocalVertex[] Local;internal SyncWeights[] Weights;internal NodeRow[] Rows;internal int[] Faces;
            internal bool Contained;internal long Used;internal int Bytes,IndexCapacity;
        }
        static readonly Dictionary<SourceKey,PreparedSource> preparedSources=new Dictionary<SourceKey,PreparedSource>();
        static long sourceUse;static int sourceBytes;
        internal static int SourceCacheHits,SourceCacheMisses;
        internal static int SourceCacheBytes=>sourceBytes;
        internal static void ClearSourceCache(){spareScratch=null;preparedSources.Clear();sourceBytes=0;sourceUse=0;SourceCacheHits=SourceCacheMisses=0;}
        static PreparedSource PrepareNodeSource(float3[] source,int[] triangles,float3 offset,float2 sign,float length,float width,float min,float max,NodeSurfaceSync sync){
            var key=new SourceKey(source,triangles,offset,sign,length,width,min,max,sync);
            if(preparedSources.TryGetValue(key,out var saved)){saved.Used=++sourceUse;SourceCacheHits++;return saved;}
            int inputBytes=source.Length*12+triangles.Length*4;
            SourceCacheMisses++;ClipNodeSource(ref source,ref triangles,offset,sign,length,width,min,max,sync);
            var plan=new PreparedSource{Local=new LocalVertex[source.Length],Contained=true,Used=++sourceUse};
            if(sync.Enabled)plan.Weights=new SyncWeights[source.Length];
            var rowMap=new Dictionary<float,int>();var rows=new List<float>();
            float top=float.MinValue;
            for(int i=0;i<source.Length;i++){
                var local=source[i]*new float3(sign.x,1,sign.y)+offset;
                float t=math.clamp(1+local.z/(length*.5f),0,1);
                if(!rowMap.TryGetValue(t,out int row)){row=rows.Count;rowMap.Add(t,row);rows.Add(t);}
                plan.Local[i]=new LocalVertex{Row=row,X=local.x,Y=local.y,NormalizedX=math.saturate(.5f+local.x/width),U=(local.x-min)/8};
                if(plan.Weights!=null)plan.Weights[i]=new SyncWeights(plan.Local[i].NormalizedX,sync.Source);
                plan.Contained&=local.x>=min&&local.x<=max;
                top=math.max(top,source[i].y);
            }
            plan.Rows=new NodeRow[rows.Count];
            for(int i=0;i<rows.Count;i++)plan.Rows[i]=new NodeRow(rows[i]);
            // ClipNodeSource returns a private face array. Compact the static exclusions
            // in place. World-space winding and degeneracy still depend on the owner.
            int count=0;
            for(int i=0;i<triangles.Length;i+=3){
                int ia=triangles[i],ib=triangles[i+1],ic=triangles[i+2];
                var a=source[ia];var b=source[ib];var c=source[ic];
                if(a.y<top-.015f||b.y<top-.015f||c.y<top-.015f||
                    OutsideNode(a.z,sign.y,offset.z,length)||OutsideNode(b.z,sign.y,offset.z,length)||OutsideNode(c.z,sign.y,offset.z,length))continue;
                triangles[count++]=ia;triangles[count++]=ib;triangles[count++]=ic;
                if(math.abs(math.cross(b-a,c-a).y)>.000001f)plan.IndexCapacity+=3;
            }
            if(count!=triangles.Length)System.Array.Resize(ref triangles,count);
            plan.Faces=triangles;
            int bytes=inputBytes+source.Length*(plan.Weights==null?20:40)+triangles.Length*4+plan.Rows.Length*24+128;const int maximum=8*1024*1024;
            if(bytes>maximum)return plan;
            while(preparedSources.Count>=128||sourceBytes+bytes>maximum){
                SourceKey oldest=default;long used=long.MaxValue;
                foreach(var entry in preparedSources)if(entry.Value.Used<used){oldest=entry.Key;used=entry.Value.Used;}
                sourceBytes-=preparedSources[oldest].Bytes;preparedSources.Remove(oldest);
            }
            plan.Bytes=bytes;preparedSources.Add(key,plan);sourceBytes+=bytes;return plan;
        }
        internal static void Build(float3[] source,int[] triangles,float3 offset,float2 sign,float length,float width,
            float min,float max,Bezier4x3 startLeft,Bezier4x3 startRight,Bezier4x3 endLeft,Bezier4x3 endRight,
            out List<float3> positions,out List<int> indices,out List<float2> uv,bool node=false,NodeSurfaceSync sync=default,List<float3> minBorder=null,List<float3> maxBorder=null,PavingNodeWarp warp=null,
            System.Action<float3,float3,float3> maskTriangle=null,bool forSubdivision=false,bool bordersOnly=false)
        {
            bool render=maskTriangle==null&&!bordersOnly;
            positions=render?new List<float3>():null;indices=render?new List<int>():null;uv=render?new List<float2>():null;
            if(source.Length==0||length<=0||width<=0)return;
            float mid=.5f+(min+max)*.5f/width;
            var first=render&&!node?new Geometry.Arc(Lerp(startLeft,startRight,mid)):null;
            var second=render&&!node?new Geometry.Arc(Lerp(endLeft,endRight,mid)):null;
            var plan=node?PrepareNodeSource(source,triangles,offset,sign,length,width,min,max,sync):null;
            int vertexCount=node?plan.Local.Length:source.Length,rowCount=node?plan.Rows.Length:0;
            bool retain=vertexCount<=4096&&rowCount<=512;
            var buffers=retain?spareScratch??new BuildScratch():new BuildScratch();
            if(retain)spareScratch=null;
            try{
                buffers.Size(vertexCount,rowCount);
                var transformed=buffers.Vertices;float top=float.MinValue;bool containedTemplate=false;
                if(node){
                    triangles=plan.Faces;containedTemplate=plan.Contained;
                    bool indexed=forSubdivision&&render&&containedTemplate&&minBorder==null&&maxBorder==null;
                    if(render){positions.Capacity=uv.Capacity=indexed?vertexCount:triangles.Length;indices.Capacity=plan.IndexCapacity;}
                    var lengths=render?buffers.NodeDistances(Lerp(startLeft,startRight,mid)):null;
                    var sections=buffers.Rows;
                    float start=0,end=0;float4 sourceTarget=default,endTarget=default;
                    if(sync.Enabled){
                        start=math.distance(startLeft.a.xz,startRight.a.xz);end=math.distance(startLeft.d.xz,startRight.d.xz);
                        sourceTarget=sync.Source*start;endTarget=sync.Target*end;
                    }
                    SyncWeights inner=default,outer=default;
                    if(warp!=null&&sync.Enabled){inner=new SyncWeights(warp.Inner,sync.Source);outer=new SyncWeights(warp.Outer,sync.Source);}
                    for(int i=0;i<rowCount;i++){
                        var row=plan.Rows[i];
                        var target=sync.Enabled?math.lerp(sourceTarget,endTarget,row.Blend)/math.max(.000001f,math.lerp(start,end,row.Blend)):default;
                        sections[i]=new Section{Left=row.At(startLeft),Right=row.At(startRight),
                            Distance=lengths==null?0:Geometry.Arc.Distance(lengths,row.T)/8,
                            Target=target,Warp=warp==null?default:warp.Prepare(row.T,sync.Enabled?inner.Map(target):warp.Inner,sync.Enabled?outer.Map(target):warp.Outer)};
                    }
                    for(int i=0;i<vertexCount;i++){
                        var local=plan.Local[i];var section=sections[local.Row];
                        float x=plan.Weights==null?local.NormalizedX:plan.Weights[i].Map(section.Target);
                        if(warp!=null)x=section.Warp.Map(x);
                        var p=math.lerp(section.Left,section.Right,x)+new float3(0,local.Y,0);
                        var tex=new float2(local.U,section.Distance);
                        if(indexed){positions.Add(p);uv.Add(tex);}
                        else transformed[i]=new Vertex{X=local.X,Position=p,UV=tex};
                    }
                    if(indexed){
                        // Subdivision reads triangle corners by index and welds in first-encounter order.
                        // Keep the same winding and UV for every corner without first expanding the mesh.
                        for(int i=0;i<triangles.Length;i+=3){
                            int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                            if(a==b||b==c||c==a)continue;
                            float y=math.cross(positions[b]-positions[a],positions[c]-positions[a]).y;
                            if(!math.isfinite(y)||math.abs(y)<.000001f)continue;
                            indices.Add(a);indices.Add(y>0?b:c);indices.Add(y>0?c:b);
                        }
                        return;
                    }
                }else{
                    var sections=buffers.RoadRows;
                    for(int i=0;i<source.Length;i++){
                        top=math.max(top,source[i].y);
                        var local=source[i]*new float3(sign.x,1,sign.y)+offset;
                        float s=math.clamp(1+local.z/(length*.5f),0,2);
                        if(!sections.TryGetValue(s,out var section)){section=RoadSection(s,startLeft,startRight,endLeft,endRight,first,second);sections.Add(s,section);}
                        float x=math.saturate(.5f+local.x/width);
                        transformed[i]=new Vertex{X=local.x,Position=math.lerp(section.Left,section.Right,x)+new float3(0,local.y,0),UV=new float2((local.x-min)/8,section.Distance)};
                    }
                }
                if(node&&render&&containedTemplate&&minBorder==null&&maxBorder==null&&triangles.Length>=96&&triangles.Length<=8192){
                    EmitPreparedFaces(buffers,triangles,positions,uv,indices);return;
                }
                // Reuse local scratch buffers; no per-triangle temporary allocations.
                var polygon=buffers.Polygon;var scratch=buffers.Clipped;
                for(int i=0;i+2<triangles.Length;i+=3)
                {
                    int ia=triangles[i],ib=triangles[i+1],ic=triangles[i+2];
                    if(!node){
                        if(ia<0||ib<0||ic<0||ia>=source.Length||ib>=source.Length||ic>=source.Length)continue;
                        if(source[ia].y<top-.015f||source[ib].y<top-.015f||source[ic].y<top-.015f)continue;
                    }
                    var va=transformed[ia];var vb=transformed[ib];var vc=transformed[ic];
                    if(!containedTemplate&&((va.X<min&&vb.X<min&&vc.X<min)||(va.X>max&&vb.X>max&&vc.X>max)))continue;
                    bool contained=containedTemplate||va.X>=min&&vb.X>=min&&vc.X>=min&&va.X<=max&&vb.X<=max&&vc.X<=max;
                    if(contained&&minBorder==null&&maxBorder==null){
                        if(bordersOnly)continue;
                        if(!render){AddMaskFace(maskTriangle,va.Position,vb.Position,vc.Position);continue;}
                        int firstVertex=positions.Count;
                        positions.Add(va.Position);positions.Add(vb.Position);positions.Add(vc.Position);
                        uv.Add(va.UV);uv.Add(vb.UV);uv.Add(vc.UV);
                        AddFace(indices,firstVertex,1,2,va.Position,vb.Position,vc.Position);
                        continue;
                    }
                    polygon.Clear();polygon.Add(va);polygon.Add(vb);polygon.Add(vc);
                    if(!contained){
                        Clip(polygon,scratch,min,true);Clip(scratch,polygon,max,false);
                    }
                    if(polygon.Count<3)continue;
                    // Export the already deformed AND clipped triangle edges. A new
                    // Bezier evaluated at the clip coordinate does not follow these
                    // edges around a node, even when source/target sync knots match.
                    if(minBorder!=null||maxBorder!=null)for(int j=0;j<polygon.Count;j++){
                        var a=polygon[j];var b=polygon[(j+1)%polygon.Count];
                        if(math.distancesq(a.Position,b.Position)<.00000001f)continue;
                        if(minBorder!=null&&math.abs(a.X-min)<.0001f&&math.abs(b.X-min)<.0001f){minBorder.Add(a.Position);minBorder.Add(b.Position);}
                        if(maxBorder!=null&&math.abs(a.X-max)<.0001f&&math.abs(b.X-max)<.0001f){maxBorder.Add(a.Position);maxBorder.Add(b.Position);}
                    }
                    if(bordersOnly)continue;
                    if(!render){
                        for(int j=1;j+1<polygon.Count;j++)AddMaskFace(maskTriangle,polygon[0].Position,polygon[j].Position,polygon[j+1].Position);
                        continue;
                    }
                    int begin=positions.Count;
                    foreach(var v in polygon){positions.Add(v.Position);uv.Add(v.UV);}
                    for(int j=1;j+1<polygon.Count;j++)
                        AddFace(indices,begin,j,j+1,polygon[0].Position,polygon[j].Position,polygon[j+1].Position);
                }
            }finally{if(retain)spareScratch=buffers;}
        }
        // The prepared face list is already clipped. Scatter its world vertices in
        // original order, then append contiguous ranges to the independently owned lists.
        static void EmitPreparedFaces(BuildScratch scratch,int[] faces,List<float3> points,List<float2> uv,List<int> indices){
            if(scratch.FacePoints==null||scratch.FacePoints.Length<faces.Length){
                scratch.FacePoints=new float3[faces.Length];scratch.FaceUV=new float2[faces.Length];scratch.FaceIndices=new int[faces.Length];
            }
            var p=scratch.FacePoints;var tex=scratch.FaceUV;var output=scratch.FaceIndices;var vertices=scratch.Vertices;
            int count=0;
            for(int i=0;i<faces.Length;i+=3){
                var a=vertices[faces[i]];var b=vertices[faces[i+1]];var c=vertices[faces[i+2]];
                p[i]=a.Position;p[i+1]=b.Position;p[i+2]=c.Position;tex[i]=a.UV;tex[i+1]=b.UV;tex[i+2]=c.UV;
                float y=math.cross(b.Position-a.Position,c.Position-a.Position).y;
                if(!math.isfinite(y)||math.abs(y)<.000001f)continue;
                output[count++]=i;output[count++]=i+(y>0?1:2);output[count++]=i+(y>0?2:1);
            }
            points.AddRange(new System.ArraySegment<float3>(p,0,faces.Length));
            uv.AddRange(new System.ArraySegment<float2>(tex,0,faces.Length));
            indices.AddRange(new System.ArraySegment<int>(output,0,count));
        }
        static void AddMaskFace(System.Action<float3,float3,float3> emit,float3 a,float3 b,float3 c){
            float y=math.cross(b-a,c-a).y;
            if(!math.isfinite(y)||math.abs(y)<.000001f)return;
            if(y>0)emit(a,b,c);else emit(a,c,b);
        }
        static void AddFace(List<int> indices,int first,int b,int c,float3 pa,float3 pb,float3 pc){
            float y=math.cross(pb-pa,pc-pa).y;
            if(!math.isfinite(y)||math.abs(y)<.000001f)return;
            indices.Add(first);indices.Add(first+(y>0?b:c));indices.Add(first+(y>0?c:b));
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
