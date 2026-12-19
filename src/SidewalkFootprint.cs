using System.Collections.Generic;
using System.Security.Cryptography;
using Colossal.Mathematics;
using Unity.Mathematics;
namespace RoadStyleIntoKorea
{
    internal sealed class SidewalkFootprint
    {
        struct Triangle { internal float3 A,B,C;internal float2 Min,Max,U,V,HeightDelta;internal float Det; }
        internal readonly List<Bezier4x3> Boundaries=new List<Bezier4x3>();
        const float CellSize=4;
        // Preserve bucket insertion order for height ties and persisted fingerprints.
        readonly List<Triangle> triangles=new List<Triangle>();
        // Build only for the finished surface. Native mask parts are frequently
        // copied into an owner and never queried in isolation.
        CellIndex grid;
        readonly struct Bucket {
            readonly int[] packed;readonly List<int> sparse;readonly int start;
            internal readonly int Count;
            internal Bucket(int[] values,int first,int count){packed=values;sparse=null;start=first;Count=count;}
            internal Bucket(List<int> values){packed=null;sparse=values;start=0;Count=values.Count;}
            internal int this[int i]=>packed!=null?packed[start+i]:sparse[i];
        }
        sealed class CellIndex {
            readonly int2 origin,span;
            readonly int[] offsets,values;
            readonly Dictionary<long,List<int>> sparse;
            internal static bool UsePacked(int2 lo,int2 hi,long entries){
                long width=1L+hi.x-lo.x,depth=1L+hi.y-lo.y;
                return entries>0&&entries<=1048576&&width>0&&width<=8192&&depth>0&&depth<=8192&&width*depth<=8192&&width*depth<=entries*4+32;
            }
            internal CellIndex(List<Triangle> triangles,int2 lo,int2 hi,long entries){
                origin=lo;
                if(!UsePacked(lo,hi,entries)){
                    sparse=new Dictionary<long,List<int>>();
                    for(int i=0;i<triangles.Count;i++){
                        Range(triangles[i],out var a,out var b);
                        for(int x=a.x;x<=b.x;x++)for(int z=a.y;z<=b.y;z++){
                            long k=Key(x,z);
                            if(!sparse.TryGetValue(k,out var list))sparse[k]=list=new List<int>();
                            list.Add(i);
                        }
                    }
                    return;
                }
                span=hi-lo+1;
                int cells=span.x*span.y;
                var cursors=new int[cells];offsets=new int[cells+1];values=new int[(int)entries];
                for(int i=0;i<triangles.Count;i++){
                    Range(triangles[i],out var a,out var b);
                    for(int x=a.x;x<=b.x;x++)for(int z=a.y;z<=b.y;z++)cursors[Slot(x,z)]++;
                }
                for(int i=0;i<cells;i++){offsets[i+1]=offsets[i]+cursors[i];cursors[i]=offsets[i];}
                // Insert in original triangle order, including shared-edge height ties.
                for(int i=0;i<triangles.Count;i++){
                    Range(triangles[i],out var a,out var b);
                    for(int x=a.x;x<=b.x;x++)for(int z=a.y;z<=b.y;z++)values[cursors[Slot(x,z)]++]=i;
                }
            }
            int Slot(int x,int z)=>(x-origin.x)*span.y+z-origin.y;
            internal bool TryGet(int x,int z,out Bucket bucket){
                if(sparse!=null){
                    if(sparse.TryGetValue(Key(x,z),out var list)){bucket=new Bucket(list);return true;}
                }else if((uint)(x-origin.x)<(uint)span.x&&(uint)(z-origin.y)<(uint)span.y){
                    int i=Slot(x,z),count=offsets[i+1]-offsets[i];
                    if(count!=0){bucket=new Bucket(values,offsets[i],count);return true;}
                }
                bucket=default;return false;
            }
            internal List<long> SortedKeys(){
                var keys=sparse==null?new List<long>():new List<long>(sparse.Keys);
                if(sparse==null)for(int i=0;i<offsets.Length-1;i++)
                    if(offsets[i]!=offsets[i+1])keys.Add(Key(origin.x+i/span.y,origin.y+i%span.y));
                keys.Sort();return keys;
            }
        }
        static void Range(Triangle triangle,out int2 lo,out int2 hi){
            lo=(int2)math.floor(triangle.Min/CellSize);hi=(int2)math.floor(triangle.Max/CellSize);
        }
        CellIndex Grid=>grid??(grid=new CellIndex(triangles,(int2)math.floor(boundsMin/CellSize),(int2)math.floor(boundsMax/CellSize),triangleEntries));
        long triangleEntries;
        float2 boundsMin=new float2(float.PositiveInfinity),boundsMax=new float2(float.NegativeInfinity);
        string resultFingerprint;
        internal ulong HeightRevision {get;private set;}
        // Words are the legacy little-endian BinaryWriter layout. Stream complete
        // blocks to SHA without allocating a second set of buffers per footprint.
        sealed class FingerprintBlock {
            internal readonly int[] Words=new int[8192];
            readonly byte[] bytes=new byte[8192*4];
            internal int Count;
            internal void Flush(SHA256 sha){
                int size=Count*4;if(size==0)return;
                if(System.BitConverter.IsLittleEndian)System.Buffer.BlockCopy(Words,0,bytes,0,size);
                else for(int i=0;i<Count;i++){
                    uint v=(uint)Words[i];int n=i*4;
                    bytes[n]=(byte)v;bytes[n+1]=(byte)(v>>8);bytes[n+2]=(byte)(v>>16);bytes[n+3]=(byte)(v>>24);
                }
                sha.TransformBlock(bytes,0,size,bytes,0);Count=0;
            }
        }
        [System.ThreadStatic] static FingerprintBlock fingerprintBlock;
        internal string ResultFingerprint {
            get {
                if(resultFingerprint!=null)return resultFingerprint;
                var block=fingerprintBlock??(fingerprintBlock=new FingerprintBlock());
                var words=block.Words;block.Count=0;
                using(var sha=SHA256.Create()){
                    var indexGrid=Grid;var keys=indexGrid.SortedKeys();words[block.Count++]=keys.Count;
                    foreach(long key in keys){
                        if(block.Count>words.Length-3)block.Flush(sha);
                        indexGrid.TryGet((int)(key>>32),unchecked((int)key),out var bucket);
                        words[block.Count++]=unchecked((int)key);words[block.Count++]=(int)(key>>32);words[block.Count++]=bucket.Count;
                        for(int i=0;i<bucket.Count;i++){
                            int index=bucket[i];
                            if(block.Count>words.Length-9)block.Flush(sha);
                            var t=triangles[index];int n=block.Count;
                            words[n]=math.asint(t.A.x);words[n+1]=math.asint(t.A.y);words[n+2]=math.asint(t.A.z);
                            words[n+3]=math.asint(t.B.x);words[n+4]=math.asint(t.B.y);words[n+5]=math.asint(t.B.z);
                            words[n+6]=math.asint(t.C.x);words[n+7]=math.asint(t.C.y);words[n+8]=math.asint(t.C.z);
                            block.Count=n+9;
                        }
                    }
                    block.Flush(sha);sha.TransformFinalBlock(System.Array.Empty<byte>(),0,0);
                    return resultFingerprint=System.BitConverter.ToString(sha.Hash).Replace("-","");
                }
            }
        }
        static long Key(int x,int z)=>((long)x<<32)|(uint)z;
        internal bool RowOutside(float3 first,float3 last,float margin)=>
            math.any(math.max(first.xz,last.xz)<boundsMin-margin)||math.any(math.min(first.xz,last.xz)>boundsMax+margin);
        internal int JunctionTriangleCount=>triangles.Count;
        internal void VisitTriangles(System.Action<float3,float3,float3> visit){
            foreach(var t in triangles)visit(t.A,t.B,t.C);
        }
        internal bool IsEmpty=>triangles.Count==0;
        internal void Add(Bezier4x3 a,Bezier4x3 b)
        {
            // Collision masks do not need the renderer's fixed 25cm rows.
            // Subdivide both boundaries together, with <=2mm control-hull error
            // against their linear parameterization and <=8m cells on straights.
            resultFingerprint=null;HeightRevision++;
            var left=a.a;var right=b.a;
            AppendMask(a,b,ref left,ref right,0);
        }
        static bool Flat(Bezier4x3 c)=>math.distancesq(c.b,math.lerp(c.a,c.d,1f/3))<=.000004f&&math.distancesq(c.c,math.lerp(c.a,c.d,2f/3))<=.000004f;
        void AppendMask(Bezier4x3 a,Bezier4x3 b,ref float3 left,ref float3 right,int depth)
        {
            if(depth<11&&(!Flat(a)||!Flat(b)||math.distancesq(a.a,a.d)>64||math.distancesq(b.a,b.d)>64)){
                AppendMask(Geometry.Cut(a,0,.5f),Geometry.Cut(b,0,.5f),ref left,ref right,depth+1);
                AppendMask(Geometry.Cut(a,.5f,1),Geometry.Cut(b,.5f,1),ref left,ref right,depth+1);return;
            }
            AddTriangle(left,right,a.d);
            AddTriangle(right,b.d,a.d);
            left=a.d;right=b.d;
        }
        internal void Add(List<float3> points,List<int> indices)
        {
            FinishMesh();
            for(int i=0;i<indices.Count;i+=3)
                AddTriangle(points[indices[i]],points[indices[i+1]],points[indices[i+2]]);
        }
        internal void FinishMesh(){resultFingerprint=null;HeightRevision++;}
        internal void AddTriangle(float3 x,float3 y,float3 z)
        {
            if(math.abs(Cross(y.xz-x.xz,z.xz-x.xz))<.000001f)return;
            var triangle=new Triangle{A=x,B=y,C=z,Min=math.min(x.xz,math.min(y.xz,z.xz)),Max=math.max(x.xz,math.max(y.xz,z.xz)),U=y.xz-x.xz,V=z.xz-x.xz,HeightDelta=new float2(y.y-x.y,z.y-x.y),Det=Cross(y.xz-x.xz,z.xz-x.xz)};
            grid=null;triangles.Add(triangle);
            boundsMin=math.min(boundsMin,triangle.Min);boundsMax=math.max(boundsMax,triangle.Max);
            Range(triangle,out var lo,out var hi);
            triangleEntries+=(1L+hi.x-lo.x)*(1L+hi.y-lo.y);
        }
        internal long EstimatedBytes {
            get {
                long baseBytes=Boundaries.Capacity*48L+triangles.Capacity*80L+128;
                if(triangleEntries==0)return baseBytes;
                var lo=(int2)math.floor(boundsMin/CellSize);var hi=(int2)math.floor(boundsMax/CellSize);
                long width=1L+hi.x-lo.x,depth=1L+hi.y-lo.y;
                if(CellIndex.UsePacked(lo,hi,triangleEntries))return baseBytes+4L*(width*depth+1+triangleEntries);
                // A sparse footprint may occupy fewer buckets. Bound its future
                // resident size without forcing construction solely for accounting.
                long buckets=width>long.MaxValue/depth?triangleEntries:System.Math.Min(triangleEntries,width*depth);
                return baseBytes+buckets*112+triangleEntries*8;
            }
        }
        internal void ReserveParts(List<SidewalkFootprint> parts){
            int total=0,rims=0;
            foreach(var part in parts){total+=part.triangles.Count;rims+=part.Boundaries.Count;}
            triangles.Capacity=total;Boundaries.Capacity=rims;
        }
        internal void AppendCopy(SidewalkFootprint source){
            resultFingerprint=null;HeightRevision++;
            boundsMin=math.min(boundsMin,source.boundsMin);boundsMax=math.max(boundsMax,source.boundsMax);
            grid=null;triangles.AddRange(source.triangles);triangleEntries+=source.triangleEntries;
            Boundaries.AddRange(source.Boundaries);
        }
        internal void Raise(float dy){
            resultFingerprint=null;HeightRevision++;
            for(int i=0;i<triangles.Count;i++){var t=triangles[i];t.A.y+=dy;t.B.y+=dy;t.C.y+=dy;triangles[i]=t;}
            for(int i=0;i<Boundaries.Count;i++)Boundaries[i]=RenderReusePolicy.Raise(Boundaries[i],dy);
        }
        static float Cross(float2 a,float2 b)=>a.x*b.y-a.y*b.x;
        internal bool TryHeight(float3 p,out float height,float maxDistance=.6f)
        {
            height=p.y;float best=float.MaxValue;bool found=false;
            var cell=(int2)math.floor(p.xz/CellSize);
            if(!Grid.TryGet(cell.x,cell.y,out var bucket))return false;
            for(int i=0;i<bucket.Count;i++){
                var t=triangles[bucket[i]];
                var u=t.U;var v=t.V;var w=p.xz-t.A.xz;
                float det=t.Det;
                float b=Cross(w,v)/det,c=Cross(u,w)/det;
                if(b<-.0001f||c<-.0001f||b+c>1.0001f)continue;
                float y=t.A.y+b*t.HeightDelta.x+c*t.HeightDelta.y,distance=math.abs(y-p.y);
                if(distance>maxDistance||distance>=best)continue;
                height=y;best=distance;found=true;
            }
            return found;
        }
        static float Distance(float2 p,float2 a,float2 b)
        {var d=b-a;return math.distance(p,a+d*math.saturate(math.dot(p-a,d)/math.max(.000001f,math.lengthsq(d))));}
        // Nearby paint samples often stay inside the same triangle. A hint is
        // only a positive proof; a miss always takes the original grid path.
        int lastInterior=-1;
        static bool InsideTriangle(Triangle t,float3 p){
            float a=Cross(t.B.xz-t.A.xz,p.xz-t.A.xz),b=Cross(t.C.xz-t.B.xz,p.xz-t.B.xz),c=Cross(t.A.xz-t.C.xz,p.xz-t.C.xz);
            return (a>=0&&b>=0&&c>=0)||(a<=0&&b<=0&&c<=0);
        }
        internal bool Overlaps(float3 p,float margin)
        {
            if(math.any(p.xz<boundsMin-margin)||math.any(p.xz>boundsMax+margin))return false;
            if(lastInterior>=0&&margin>=0){
                var t=triangles[lastInterior];
                if(math.all(p.xz>=t.Min)&&math.all(p.xz<=t.Max)&&
                    p.y>=math.min(t.A.y,math.min(t.B.y,t.C.y))-1&&p.y<=math.max(t.A.y,math.max(t.B.y,t.C.y))+1&&InsideTriangle(t,p))return true;
            }
            var lo=(int2)math.floor((p.xz-margin)/CellSize);var hi=(int2)math.floor((p.xz+margin)/CellSize);
            var indexGrid=Grid;
            for(int x=lo.x;x<=hi.x;x++)for(int z=lo.y;z<=hi.y;z++)
            {
                if(!indexGrid.TryGet(x,z,out var bucket))continue;
                for(int i=0;i<bucket.Count;i++)
                {
                int index=bucket[i];
                var t=triangles[index];
                if(math.any(p.xz<t.Min-margin)||math.any(p.xz>t.Max+margin)||
                   p.y<math.min(t.A.y,math.min(t.B.y,t.C.y))-1||p.y>math.max(t.A.y,math.max(t.B.y,t.C.y))+1)continue;
                if(InsideTriangle(t,p)){lastInterior=index;return true;}
                if(Distance(p.xz,t.A.xz,t.B.xz)<=margin||Distance(p.xz,t.B.xz,t.C.xz)<=margin||Distance(p.xz,t.C.xz,t.A.xz)<=margin)return true;
                }
            }
            return false;
        }
    }
}
