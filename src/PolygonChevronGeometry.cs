using System;
using System.Collections.Generic;
using Unity.Mathematics;
using RoadStyleIntoKorea.ThirdParty;
namespace RoadStyleIntoKorea {
 internal static partial class PolygonFillGeometry {
  sealed class Rail {
   internal readonly List<float2> Points;internal readonly float[] Stations;internal float Length=>Stations[Stations.Length-1];
   internal Rail(List<float2> points){Points=points;Stations=new float[points.Count];for(int i=1;i<points.Count;i++)Stations[i]=Stations[i-1]+math.distance(points[i-1],points[i]);}
   internal float2 At(float station){station=math.clamp(station,0,Length);int i=Array.BinarySearch(Stations,station);if(i>=0)return Points[i];i=~i;return i==0?Points[0]:i>=Points.Count?Points[Points.Count-1]:math.lerp(Points[i-1],Points[i],(station-Stations[i-1])/math.max(.00001f,Stations[i]-Stations[i-1]));}
  }
  static float CornerDot(List<float2> p,int i){var a=math.normalizesafe(p[(i+p.Count-1)%p.Count]-p[i]);var b=math.normalizesafe(p[(i+1)%p.Count]-p[i]);return math.dot(a,b);}
  // Follow both authored sides from the acute tip to the next real corners.
  // Smooth curve samples do not become corners. Pairing side arc lengths keeps
  // the V spine inside a curved triangular gore instead of using a world axis.
  static bool ChevronRails(List<float2> p,out Rail left,out Rail right){
   left=right=null;if(p.Count<3)return false;int tip=0;float sharp=-1;float area=Area(p);
   for(int i=0;i<p.Count;i++){float d=CornerDot(p,i);bool convex=Cross(p[i]-p[(i+p.Count-1)%p.Count],p[(i+1)%p.Count]-p[i])*area>0;if(convex&&d>sharp){sharp=d;tip=i;}}
   if(sharp<.05f)return false; // No identifiable pointed end (e.g. a rectangle).
   List<float2> Side(int direction){var points=new List<float2>{p[tip]};for(int step=1;step<p.Count;step++){int index=(tip+direction*step+p.Count)%p.Count;points.Add(p[index]);if(CornerDot(p,index)>-.766f&&math.distance(p[index],p[tip])>.5f)break;}return points;}
   var a=Side(1);var b=Side(-1);if(a.Count<2||b.Count<2||math.distancesq(a[a.Count-1],b[b.Count-1])<.25f)return false;
   left=new Rail(a);right=new Rail(b);return left.Length>.5f&&right.Length>.5f;
  }
  internal static bool HasChevronTip(List<float2> p)=>ChevronRails(Points(Path(p)),out _,out _);
  internal static List<List<float2>> Chevrons(List<float2> boundary,float spacing){
   var output=new List<List<float2>>();if(!ChevronRails(boundary,out var left,out var right))return output;
   int samples=math.clamp((int)math.ceil(math.max(left.Length,right.Length)/.5f),4,512);var centers=new List<float2>();
   for(int i=0;i<=samples;i++){float u=i/(float)samples;centers.Add((left.At(left.Length*u)+right.At(right.Length*u))*.5f);}
   var spine=new Rail(centers);var clipPath=Path(boundary);
   float Fraction(float station){int i=Array.BinarySearch(spine.Stations,math.clamp(station,0,spine.Length));if(i>=0)return i/(float)samples;i=~i;return i<=0?0:i>samples?1:(i-1+(station-spine.Stations[i-1])/math.max(.00001f,spine.Stations[i]-spine.Stations[i-1]))/samples;}
   for(float station=spacing;station<spine.Length-Width;station+=spacing){
    float u=Fraction(station);var point=spine.At(station);float width=math.distance(left.At(left.Length*u),right.At(right.Length*u));
    // A wide V: its tails are a quarter of the local width farther from the tip.
    float tailStation=station+math.max(Width,width*.25f);if(tailStation>spine.Length)break;
    float tail=Fraction(tailStation);var a=left.At(left.Length*tail);var b=right.At(right.Length*tail);
    // Offset the whole open stroke before clipping. Both arms then share one
    // outline, with no material edge or doubled paint through the joint.
    var first=Normal(point-a);var second=Normal(b-point);
    var joint=Miter(first,second);var half=Width*.5f;
    var bandPath=Path(new List<float2>{
     a-first*half,point-joint,b-second*half,
     b+second*half,point+joint,a+first*half
    });
    var clip=new Clipper();clip.AddPath(clipPath,PolyType.ptSubject,true);
    clip.AddPath(bandPath,PolyType.ptClip,true);
    var result=new List<List<IntPoint>>();clip.Execute(ClipType.ctIntersection,result);
    foreach(var band in result)if(band.Count>=3)output.Add(Points(band));
   }return output;
  }
 }
}
