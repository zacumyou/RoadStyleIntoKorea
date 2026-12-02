using Colossal.Mathematics;
using Unity.Mathematics;
namespace RoadStyleIntoKorea
{
    internal sealed class RoadSurfaceFootprint
    {
        // Exact numeric geometry only; immutable results shared by all consumers.
        [System.ThreadStatic] static System.Collections.Generic.Dictionary<(Bezier4x3,Bezier4x3),RoadSurfaceFootprint> shared;
        [System.ThreadStatic] static long sharedBytes;
        internal static long CacheHits,CacheMisses;
        internal static void ClearCache(){shared=null;sharedBytes=0;CacheHits=CacheMisses=0;}
        internal static RoadSurfaceFootprint Shared(Bezier4x3 a,Bezier4x3 b){
            if(shared==null)shared=new System.Collections.Generic.Dictionary<(Bezier4x3,Bezier4x3),RoadSurfaceFootprint>();
            var key=(a,b);if(shared.TryGetValue(key,out var value)){CacheHits++;return value;}
            CacheMisses++;value=new RoadSurfaceFootprint(a,b);long bytes=value.surface.EstimatedBytes+4096;
            const long limit=64L*1024*1024;
            if(bytes<=limit){if(shared.Count>=4096||sharedBytes+bytes>limit){shared.Clear();sharedBytes=0;}shared.Add(key,value);sharedBytes+=bytes;}
            return value;
        }
        readonly SidewalkFootprint surface=new SidewalkFootprint();
        // A curve lies inside the convex hull of its controls. For diagonal roads the
        // world AABB is wide, while this chord-normal interval is often only millimetres.
        readonly struct Boundary {
            readonly Geometry.Arc arc;
            readonly float2 normal;
            readonly float lo,hi,padding;
            internal Boundary(Bezier4x3 c){
                arc=new Geometry.Arc(c);var d=c.d.xz-c.a.xz;
                normal=math.normalizesafe(new float2(-d.y,d.x));
                float a=math.dot(c.a.xz,normal),b=math.dot(c.b.xz,normal),v=math.dot(c.c.xz,normal),e=math.dot(c.d.xz,normal);
                lo=math.min(math.min(a,b),math.min(v,e));hi=math.max(math.max(a,b),math.max(v,e));
                var scale=math.max(math.max(math.abs(c.a.xz),math.abs(c.b.xz)),math.max(math.abs(c.c.xz),math.abs(c.d.xz)));
                // Leave room for rounded Bernstein weights, positions and dot products.
                padding=.001f+math.cmax(scale)*.00001f;
            }
            internal bool Clear(float3 p,float radius){
                if(!arc.MayBeNear(p,radius,float.MaxValue))return true;
                float q=math.dot(p.xz,normal),margin=radius*1.00001f+padding;
                if(q<lo-margin||q>hi+margin)return true;
                return math.distance(p.xz,Geometry.Position(arc.Curve,arc.Nearest(p)).xz)>=radius;
            }
        }
        readonly Boundary left,right;
        internal RoadSurfaceFootprint(Bezier4x3 a,Bezier4x3 b)
        {surface.Add(a,b);left=new Boundary(a);right=new Boundary(b);}
        internal bool ContainsPaint(float3 point,float halfWidth)
        {
            // Centerline projection misclassifies widened/narrowed ends when
            // the boundary and center tangents differ. Test the actual surface.
            if(!surface.Overlaps(point,.002f))return false;
            float clearance=halfWidth+.04f;
            return left.Clear(point,clearance)&&right.Clear(point,clearance);
        }
        internal bool TryHeight(float3 point,out float height)=>surface.TryHeight(point,out height);
        internal bool ContainsPoint(float3 point)=>surface.Overlaps(point,.002f);
        internal static System.Collections.Generic.IEnumerable<Bezier4x3> Clip<T>(Bezier4x3 curve,System.Collections.Generic.List<T> ribbons,System.Func<T,RoadSurfaceFootprint> surfaceOf,SidewalkFootprint sidewalks,float half,bool unionSurface){
            System.Collections.Generic.List<RoadSurfaceFootprint> union=null;
            Geometry.Arc arc=null;
            int lastRibbon=-1;
            return Geometry.ClearSlices(curve,point=>{
                if(sidewalks.Overlaps(point,half+.1f))return false;
                bool inside=(uint)lastRibbon<(uint)ribbons.Count&&surfaceOf(ribbons[lastRibbon]).ContainsPaint(point,half);
                if(!inside)for(int i=0;i<ribbons.Count;i++){
                    if(i==lastRibbon||!surfaceOf(ribbons[i]).ContainsPaint(point,half))continue;
                    lastRibbon=i;inside=true;break;
                }
                if(!inside&&unionSurface){
                    // A line contained by one ribbon never needs the rest of the junction's surfaces.
                    if(union==null){
                        union=new System.Collections.Generic.List<RoadSurfaceFootprint>(ribbons.Count);
                        foreach(var ribbon in ribbons)union.Add(surfaceOf(ribbon));
                        arc=new Geometry.Arc(curve);
                    }
                    inside=UnionContains(union,point,Geometry.Left(Geometry.Tangent(curve,arc.Nearest(point))),half);
                }
                return inside;
            });
        }
        internal static bool UnionContains(System.Collections.Generic.List<RoadSurfaceFootprint> surfaces,float3 point,float3 normal,float half)
        {
            int steps=math.max(2,(int)math.ceil((half+.04f)*2/.05f));
            for(int i=0;i<=steps;i++){
                var sample=point+normal*math.lerp(-half-.04f,half+.04f,(float)i/steps);bool inside=false;
                foreach(var surface in surfaces)if(surface.ContainsPoint(sample)){inside=true;break;}
                if(!inside)return false;
            }
            return true;
        }
    }
}
