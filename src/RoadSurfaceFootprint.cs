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
        readonly Geometry.Arc left,right;
        internal RoadSurfaceFootprint(Bezier4x3 a,Bezier4x3 b)
        {surface.Add(a,b);left=new Geometry.Arc(a);right=new Geometry.Arc(b);}
        internal bool ContainsPaint(float3 point,float halfWidth)
        {
            // Centerline projection misclassifies widened/narrowed ends when
            // the boundary and center tangents differ. Test the actual surface.
            if(!surface.Overlaps(point,.002f))return false;
            float clearance=halfWidth+.04f;
            return (!left.MayBeNear(point,clearance,float.MaxValue)||math.distance(point.xz,Geometry.Position(left.Curve,left.Nearest(point)).xz)>=clearance)&&
                (!right.MayBeNear(point,clearance,float.MaxValue)||math.distance(point.xz,Geometry.Position(right.Curve,right.Nearest(point)).xz)>=clearance);
        }
        internal bool TryHeight(float3 point,out float height)=>surface.TryHeight(point,out height);
        internal bool ContainsPoint(float3 point)=>surface.Overlaps(point,.002f);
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
