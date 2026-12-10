using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 internal sealed class JunctionObstacleIndex {
  struct Path {
   internal Geometry.Arc Arc;
   internal float2 Width, Min, Max, Across, Lateral, Height;
  }
  readonly List<Path> all=new List<Path>(),wide=new List<Path>();
  readonly Dictionary<(int,int),List<Path>> cells=new Dictionary<(int,int),List<Path>>();
  internal long Queries,Candidates,Nearest;
  long cellReferences;
  // Charge each retained arc for its lazy projection and distance tables too.
  internal long EstimatedBytes=>256+all.Count*1560L+wide.Count*88L+cells.Count*160L+cellReferences*104L;
  const float Cell=16, MaxPaintHalf=.35f, SameDeck=.75f;

  internal void Add(Bezier4x3 curve,float2 width){
   if(!math.all(math.isfinite(width))||!math.all(math.isfinite(curve.a))||!math.all(math.isfinite(curve.b))||
      !math.all(math.isfinite(curve.c))||!math.all(math.isfinite(curve.d)))return;
   width=math.max(.1f,width);
   float pad=math.cmax(width)*.5f+MaxPaintHalf;
   var min=math.min(math.min(curve.a.xz,curve.b.xz),math.min(curve.c.xz,curve.d.xz))-pad;
   var max=math.max(math.max(curve.a.xz,curve.b.xz),math.max(curve.c.xz,curve.d.xz))+pad;
   // A Bezier stays inside its control hull. Bound it across the
   // chord as well as in world X/Z before solving for a nearest point.
   var chord=curve.d.xz-curve.a.xz;
   var across=math.normalizesafe(new float2(-chord.y,chord.x));
   var offsets=new float4(0,math.dot(curve.b.xz-curve.a.xz,across),
     math.dot(curve.c.xz-curve.a.xz,across),math.dot(chord,across));
   var heights=new float4(curve.a.y,curve.b.y,curve.c.y,curve.d.y);
   var path=new Path{Arc=new Geometry.Arc(curve),Width=width,Min=min,Max=max,Across=across,
    Lateral=new float2(math.cmin(offsets),math.cmax(offsets)),
    Height=new float2(math.cmin(heights),math.cmax(heights))};
   all.Add(path);
   if(math.any(math.abs(min)>1000000)||math.any(math.abs(max)>1000000)){wide.Add(path);return;}
   var lo=(int2)math.floor(min/Cell);var hi=(int2)math.floor(max/Cell);
   if((long)(hi.x-lo.x+1)*(hi.y-lo.y+1)>1024){wide.Add(path);return;}
   for(int x=lo.x;x<=hi.x;x++)for(int z=lo.y;z<=hi.y;z++){
    var key=(x,z);
    if(!cells.TryGetValue(key,out var list))cells[key]=list=new List<Path>();
    list.Add(path);cellReferences++;
   }
  }

  bool Blocked(List<Path> paths,float3 point,float paintHalf,float centerInset,HashSet<Geometry.Arc> adjacent){
   foreach(var path in paths){
    Candidates++;
    float extra=math.max(0,paintHalf-MaxPaintHalf);
    if(math.any(point.xz<path.Min-extra)||math.any(point.xz>path.Max+extra))continue;
    if(point.y<path.Height.x-SameDeck-.002f||point.y>path.Height.y+SameDeck+.002f)continue;
    var curve=path.Arc.Curve;
    float offset=math.dot(point.xz-curve.a.xz,path.Across);
    // Bound with the largest possible radius and leave a float-rounding margin.
    float margin=math.cmax(path.Width)*.5f+paintHalf+.005f+
      math.cmax(math.max(math.abs(path.Min),math.abs(path.Max)))*.00001f;
    if(offset<path.Lateral.x-margin||offset>path.Lateral.y+margin)continue;
    Nearest++;
    float t=path.Arc.Nearest(point);
    var onLane=Geometry.Position(curve,t);
    if(math.abs(point.y-onLane.y)>SameDeck)continue;
    var delta=point.xz-onLane.xz;
    // A verified native edge line sits on its own lane's nominal boundary.
    // Only that lane gets the small overlap tolerance; crossing lanes retain full clearance.
    float inset=adjacent!=null&&adjacent.Contains(path.Arc)?paintHalf+.06f:centerInset;
    float radius=math.max(.10f,math.lerp(path.Width.x,path.Width.y,t)*.5f+paintHalf-inset-.015f);
    if(math.lengthsq(delta)>=radius*radius)continue;
    // Do not extend the lane past an actual terminus. Keep a paint-width lip.
    if((t<.001f||t>.999f)&&math.dot(delta,Geometry.Tangent(curve,t).xz)*(t<.001f?-1:1)>paintHalf+.025f)continue;
    return true;
   }
   return false;
  }

  internal bool Clear(float3 point,float paintHalf,float centerInset=0)=>Clear(point,paintHalf,centerInset,null);

  bool Clear(float3 point,float paintHalf,float centerInset,HashSet<Geometry.Arc> adjacent){
   Queries++;
   if(!math.all(math.isfinite(point)))return false;
   if(math.any(math.abs(point.xz)>1000000)||paintHalf>MaxPaintHalf)return !Blocked(all,point,paintHalf,centerInset,adjacent);
   var cell=(int2)math.floor(point.xz/Cell);
   return !(cells.TryGetValue((cell.x,cell.y),out var paths)&&Blocked(paths,point,paintHalf,centerInset,adjacent))&&
      !Blocked(wide,point,paintHalf,centerInset,adjacent);
  }

  static bool FollowsLaneEdge(Geometry.Arc paint,Path path){
   if(!paint.BoundsOverlap(path.Arc,math.cmax(path.Width)*.5f+.4f,SameDeck))return false;
   int steps=math.clamp((int)math.ceil(paint.Length/2),4,24);
   int side=0;
   for(int i=0;i<=steps;i++){
    float u=i/(float)steps;
    var p=Geometry.Position(paint.Curve,u);float t=path.Arc.Nearest(p);
    var delta=p-Geometry.Position(path.Arc.Curve,t);
    var forward=Geometry.Tangent(path.Arc.Curve,t);
    if(math.abs(delta.y)>SameDeck||math.abs(math.dot(delta.xz,forward.xz))>.55f||
       math.abs(math.dot(Geometry.Tangent(paint.Curve,u).xz,forward.xz))<.92f)return false;
    float offset=math.dot(delta,Geometry.Left(forward));
    float width=math.lerp(path.Width.x,path.Width.y,t)*.5f;
    if(math.abs(offset)<width-.22f||math.abs(offset)>width+.38f||math.abs(offset)<.25f)return false;
    int current=offset<0?-1:1;
    if(side!=0&&side!=current)return false;
    side=current;
   }
   return true;
  }

  internal IEnumerable<Bezier4x3> ClipNativeEdge(Bezier4x3 curve,float paintHalf){
   var paint=new Geometry.Arc(curve);
   HashSet<Geometry.Arc> adjacent=null;
   foreach(var lane in all)if(FollowsLaneEdge(paint,lane)){
    if(adjacent==null)adjacent=new HashSet<Geometry.Arc>();
    adjacent.Add(lane.Arc);
   }
   return adjacent==null?Clip(curve,paintHalf):Geometry.ClearSlices(curve,p=>Clear(p,paintHalf,0,adjacent));
  }

  internal IEnumerable<Bezier4x3> Clip(Bezier4x3 curve,float paintHalf,float centerInset=0){
   if(all.Count==0){yield return curve;yield break;}
   foreach(var part in Geometry.ClearSlices(curve,p=>Clear(p,paintHalf,centerInset)))yield return part;
  }
 }
}
