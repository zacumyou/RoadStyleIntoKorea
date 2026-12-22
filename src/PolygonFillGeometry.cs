using System;
using System.Collections.Generic;
using Unity.Mathematics;
using RoadStyleIntoKorea.ThirdParty;
namespace RoadStyleIntoKorea {
 // Millimetre clipping, bounded to a local marking rather than a city-sized area.
 internal static partial class PolygonFillGeometry {
  const double Scale=1000;
  internal const float Width=.15f,Spacing=1.5f;
  internal const float MinWidth=.10f,MaxWidth=.60f;
  internal static float NormalizeWidth(float value)=>math.isfinite(value)&&value>0?math.clamp(math.round(value*20)/20,MinWidth,MaxWidth):Width;
  internal static float NormalizeAngle(float angle)=>math.isfinite(angle)?((math.round(angle/15)*15)%360+360)%360:0;
  internal static float2 HatchDirection(bool mirror,float angle){float radians=math.radians((mirror?-45:45)+NormalizeAngle(angle));return new float2(math.cos(radians),math.sin(radians));}
  internal static float Cross(float2 a,float2 b)=>a.x*b.y-a.y*b.x;
  internal static float Area(List<float2> p){float a=0;for(int i=0;i<p.Count;i++)a+=Cross(p[i],p[(i+1)%p.Count]);return a*.5f;}
  internal static bool Contains(List<float2> p,float2 q){bool inside=false;for(int i=0,j=p.Count-1;i<p.Count;j=i++)if((p[i].y>q.y)!=(p[j].y>q.y)&&q.x<(p[j].x-p[i].x)*(q.y-p[i].y)/(p[j].y-p[i].y)+p[i].x)inside=!inside;return inside;}
  internal static bool Valid(List<float2> p){
   if(p.Count<3||p.Count>1024||math.abs(Area(p))<.1f)return false;
   var min=p[0];var max=min;foreach(var v in p){if(!math.all(math.isfinite(v)))return false;min=math.min(min,v);max=math.max(max,v);}if(math.cmax(max-min)>128)return false;
   for(int i=0;i<p.Count;i++)for(int j=i+2;j<p.Count;j++){
    if(i==0&&j==p.Count-1)continue;var a=p[i];var b=p[(i+1)%p.Count];var c=p[j];var d=p[(j+1)%p.Count];
    float det=Cross(b-a,d-c);if(math.abs(det)<1e-7f)continue;float t=Cross(c-a,d-c)/det,u=Cross(c-a,b-a)/det;
    if(t>=0&&t<=1&&u>=0&&u<=1)return false;
   }return true;
  }
  internal static bool ValidFillContour(List<float2> boundary){
   if(Valid(boundary))return true;
   if(boundary.Count<3||boundary.Count>1024)return false;
   // At a nearly tangent join a Bezier can double back across its neighbour
   // just before the shared end. Drop only a paint-width sized local loop.
   var paths=Clipper.SimplifyPolygon(Path(boundary),PolyFillType.pftEvenOdd);
   if(paths.Count==0)return false;
   paths.Sort((a,b)=>Math.Abs(Clipper.Area(b)).CompareTo(Math.Abs(Clipper.Area(a))));
   for(int i=1;i<paths.Count;i++){
    var bounds=Clipper.GetBounds(new List<List<IntPoint>>{paths[i]});
    if(bounds.right-bounds.left>2*Scale||bounds.bottom-bounds.top>2*Scale||Math.Abs(Clipper.Area(paths[i]))>.15*Scale*Scale)return false;
   }
   var main=Points(paths[0]);
   if(!Valid(main)||math.abs(math.abs(Area(main))-math.abs(Area(boundary)))>.15f)return false;
   boundary.Clear();boundary.AddRange(main);return true;
  }  static List<IntPoint> Path(List<float2> p){var r=new List<IntPoint>();foreach(var v in p)r.Add(new IntPoint((long)Math.Round(v.x*Scale),(long)Math.Round(v.y*Scale)));if(!Clipper.Orientation(r))r.Reverse();return Clipper.CleanPolygon(r,2);}
  static List<float2> Points(List<IntPoint> p){var r=new List<float2>();foreach(var v in p)r.Add(new float2((float)(v.X/Scale),(float)(v.Y/Scale)));return r;}
  // The hatching band is intersected with the ORIGINAL boundary: zero padding.
  internal static List<List<float2>> Build(List<float2> boundary,int mode,float spacing=Spacing,bool mirror=false,float angle=0,float strokeWidth=Width)=>new List<List<float2>>(Bands(boundary,mode,spacing,mirror,angle,strokeWidth));
  internal static IEnumerable<List<float2>> Bands(List<float2> boundary,int mode,float spacing=Spacing,bool mirror=false,float angle=0,float strokeWidth=Width,float phase=0,bool continuous=false){
   if(!Valid(boundary)||mode<1||mode>3)yield break;
   spacing=math.isfinite(spacing)&&spacing>=.5f?math.clamp(spacing,.5f,6):Spacing;
   strokeWidth=NormalizeWidth(strokeWidth);
   var path=Path(boundary);
   if(mode==3){foreach(var band in Chevrons(Points(path),spacing,strokeWidth))yield return band;yield break;}
   if(mode==1){
    for(float distance=spacing;distance<128;distance+=spacing){
     var offset=new ClipperOffset();offset.AddPath(path,JoinType.jtMiter,EndType.etClosedPolygon);var tree=new PolyTree();offset.Execute(ref tree,-distance*Scale);
     var contours=Clipper.ClosedPathsFromPolyTree(tree);if(contours.Count==0)break;
     foreach(var contour in contours){var p=Points(contour);for(int i=0;i<p.Count;i++){
      var a=p[i];var b=p[(i+1)%p.Count];var prev=p[(i+p.Count-1)%p.Count];var next=p[(i+2)%p.Count];
      var n=Normal(b-a);var na=Miter(Normal(a-prev),n,strokeWidth);var nb=Miter(n,Normal(next-b),strokeWidth);
      var band=Path(new List<float2>{a-na,b-nb,b+nb,a+na});
      var clip=new Clipper();clip.AddPath(path,PolyType.ptSubject,true);clip.AddPath(band,PolyType.ptClip,true);
      var pieces=new List<List<IntPoint>>();clip.Execute(ClipType.ctIntersection,pieces);
      foreach(var piece in pieces)if(piece.Count>=3)yield return Points(piece);
     }}
    }
   }else{
    var direction=HatchDirection(mirror,angle);var normal=new float2(-direction.y,direction.x);float lo=float.MaxValue,hi=float.MinValue,alongLo=lo,alongHi=hi;
    foreach(var p in boundary){float d=math.dot(p,normal),u=math.dot(p,direction);lo=math.min(lo,d);hi=math.max(hi,d);alongLo=math.min(alongLo,u);alongHi=math.max(alongHi,u);}
    for(float d=(float)Math.Floor((lo-phase)/spacing)*spacing+phase;d<=hi+(continuous?strokeWidth*.5f:0);d+=spacing){
     var stripe=Path(new List<float2>{direction*(alongLo-1)+normal*(d-strokeWidth/2),direction*(alongHi+1)+normal*(d-strokeWidth/2),direction*(alongHi+1)+normal*(d+strokeWidth/2),direction*(alongLo-1)+normal*(d+strokeWidth/2)});
     var clip=new Clipper();clip.AddPath(path,PolyType.ptSubject,true);clip.AddPath(stripe,PolyType.ptClip,true);var result=new List<List<IntPoint>>();clip.Execute(ClipType.ctIntersection,result);
     foreach(var p in result)if(p.Count>=3)yield return Points(p);
    }
   }
  }
  // Use the same height probes as the 2 m strips. Merge only runs on one grade.
  internal static IEnumerable<(float3 Start,float3 End)> ContourRuns(float2 a,float2 b,Func<float2,float3> point){
   int steps=math.max(1,(int)math.ceil(math.distance(a,b)/2));
   var start=point(a);var last=point(math.lerp(a,b,1f/steps));float slopeStep=last.y-start.y;
   int run=1;
   for(int i=2;i<=steps;i++){
    var next=point(math.lerp(a,b,i/(float)steps));
    if(run>=4||math.abs(next.y-start.y-(run+1)*slopeStep)>.001f){
     yield return (start,last);start=last;slopeStep=next.y-start.y;run=0;
    }
    last=next;run++;
   }
   yield return (start,last);
  }
  internal static List<List<float2>> Contours(List<float2> boundary,float spacing){
   var output=new List<List<float2>>();if(!Valid(boundary))return output;
   spacing=math.isfinite(spacing)?math.clamp(spacing,.5f,6):Spacing;var path=Path(boundary);
   for(float d=spacing;d<128;d+=spacing){var offset=new ClipperOffset();offset.AddPath(path,JoinType.jtMiter,EndType.etClosedPolygon);var tree=new PolyTree();offset.Execute(ref tree,-d*Scale);var rings=Clipper.ClosedPathsFromPolyTree(tree);if(rings.Count==0)break;foreach(var ring in rings)output.Add(Points(ring));}return output;
  }
  // NetLane has square ends. Fill only the exposed wedge on the outside turn.
  internal static List<float2> CornerPatch(float2 before,float2 tip,float2 after){
   var incoming=math.normalizesafe(tip-before);
   var outgoing=math.normalizesafe(after-tip);
   float turn=Cross(incoming,outgoing);
   if(math.abs(turn)<.001f||math.dot(incoming,outgoing)>.995f)return null;
   var outer=-math.sign(turn);
   var left=Normal(incoming)*outer;var right=Normal(outgoing)*outer;
   var patch=new List<float2>{tip,tip+left*Width*.5f};
   var bisector=math.normalizesafe(left+right);
   float cosine=math.dot(bisector,left);
   if(cosine>=.25f)patch.Add(tip+bisector*(Width*.5f/cosine));
   else if(cosine>.0001f){
    // Cut the long miter across its bisector, leaving both shoulders on the
    // arm outlines. A simple chord between end caps would leave a blunt notch.
    var axis=math.normalizesafe(incoming-outgoing);
    float advance=(Width*2-math.dot(left*Width*.5f,axis))/math.max(.001f,math.dot(incoming,axis));
    patch.Add(tip+left*Width*.5f+incoming*advance);
    patch.Add(tip+right*Width*.5f-outgoing*advance);
   }
   patch.Add(tip+right*Width*.5f);
   return patch;
  }
  static float2 Normal(float2 v){v=math.normalizesafe(v);return new float2(-v.y,v.x);}
  static float2 Miter(float2 a,float2 b,float strokeWidth){var v=math.normalizesafe(a+b,b);return v*(strokeWidth*.5f/math.max(.25f,math.dot(v,b)));}
  internal static List<int> Triangles(List<float2> p){
   var result=new List<int>();var order=new List<int>();for(int i=0;i<p.Count;i++)order.Add(i);if(Area(p)<0)order.Reverse();
   while(order.Count>2){bool found=false;for(int k=0;k<order.Count;k++){
    int a=order[(k+order.Count-1)%order.Count],b=order[k],c=order[(k+1)%order.Count];if(Cross(p[b]-p[a],p[c]-p[b])<=1e-8f)continue;
    bool blocked=false;foreach(int j in order)if(j!=a&&j!=b&&j!=c&&Cross(p[b]-p[a],p[j]-p[a])>=0&&Cross(p[c]-p[b],p[j]-p[b])>=0&&Cross(p[a]-p[c],p[j]-p[c])>=0){blocked=true;break;}
    if(blocked)continue;result.Add(a);result.Add(b);result.Add(c);order.RemoveAt(k);found=true;break;
   }if(!found)return new List<int>();}return result;
  }
 }
}
