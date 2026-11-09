using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 // Per-junction snapshot. Cubic control hull is a conservative broad phase;
 // the previous nearest-point/distance/angle predicate remains the narrow phase.
 internal sealed class JunctionObstacleIndex {
  struct Path {internal int Owner;internal Geometry.Arc Arc;internal float2 Min,Max;}
  readonly List<Path> all=new List<Path>(),wide=new List<Path>();
  readonly Dictionary<(int,int),List<Path>> cells=new Dictionary<(int,int),List<Path>>();
  internal long Queries,Candidates,Nearest;
  const float Cell=16;
  internal void Add(int owner,Bezier4x3 curve){
   var min=math.min(math.min(curve.a.xz,curve.b.xz),math.min(curve.c.xz,curve.d.xz))-.76f;
   var max=math.max(math.max(curve.a.xz,curve.b.xz),math.max(curve.c.xz,curve.d.xz))+.76f;
   var path=new Path{Owner=owner,Arc=new Geometry.Arc(curve),Min=min,Max=max};all.Add(path);
   if(!math.all(math.isfinite(min))||!math.all(math.isfinite(max))||math.any(math.abs(min)>1000000)||math.any(math.abs(max)>1000000)){wide.Add(path);return;}
   var lo=(int2)math.floor(min/Cell);var hi=(int2)math.floor(max/Cell);
   if((long)(hi.x-lo.x+1)*(hi.y-lo.y+1)>1024){wide.Add(path);return;}
   for(int x=lo.x;x<=hi.x;x++)for(int z=lo.y;z<=hi.y;z++){var key=(x,z);if(!cells.TryGetValue(key,out var list))cells[key]=list=new List<Path>();list.Add(path);}
  }
  bool Blocked(List<Path> paths,int excluded,float3 point,float3 tangent){
   foreach(var path in paths){if(path.Owner==excluded)continue;Candidates++;
    if(math.any(point.xz<path.Min)||math.any(point.xz>path.Max))continue;
    Nearest++;float t=path.Arc.Nearest(point);
    if(math.distance(point.xz,Geometry.Position(path.Arc.Curve,t).xz)<.75f&&math.abs(math.dot(Geometry.Tangent(path.Arc.Curve,t),tangent))<.85f)return true;
   }return false;
  }
  internal bool Clear(int excluded,float3 point,float3 tangent){
   Queries++;if(!math.all(math.isfinite(point))||math.any(math.abs(point.xz)>1000000))return !Blocked(all,excluded,point,tangent);
   var cell=(int2)math.floor(point.xz/Cell);
   return !(cells.TryGetValue((cell.x,cell.y),out var paths)&&Blocked(paths,excluded,point,tangent))&&!Blocked(wide,excluded,point,tangent);
  }
 }
}
