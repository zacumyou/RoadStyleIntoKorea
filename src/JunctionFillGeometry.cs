using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Mathematics;
using RoadStyleIntoKorea.ThirdParty;

namespace RoadStyleIntoKorea {
 // All clipping uses node-local millimetres. The same masks serve every lane pair.
 internal sealed class JunctionFillGeometry {
  internal readonly struct Lane {
   internal readonly Bezier4x3 Curve;
   internal readonly float Width;
   internal Lane(Bezier4x3 curve,float width){Curve=curve;Width=width;}
  }
  readonly float3 origin;
  readonly List<List<IntPoint>> traffic=new List<List<IntPoint>>();
  readonly List<List<IntPoint>> deck=new List<List<IntPoint>>();
  internal JunctionFillGeometry(float3 origin){this.origin=origin;}
  IntPoint Point(float3 p)=>new IntPoint((long)math.round((p.x-origin.x)*1000),(long)math.round((p.z-origin.z)*1000));
  static void Positive(List<IntPoint> p){if(!Clipper.Orientation(p))p.Reverse();}
  internal void Triangle(float3 a,float3 b,float3 c){
   var path=new List<IntPoint>{Point(a),Point(b),Point(c)};
   Positive(path);deck.Add(path);
  }
  static bool Straight(Bezier4x3 c)=>math.distancesq(c.b,math.lerp(c.a,c.d,1f/3))<1e-6f&&math.distancesq(c.c,math.lerp(c.a,c.d,2f/3))<1e-6f;
  static int Steps(Bezier4x3 c)=>math.clamp((int)math.ceil((math.distance(c.a,c.b)+math.distance(c.b,c.c)+math.distance(c.c,c.d))/1.5f),4,96);
  internal void MergeDeck(){
   var merged=Clip(deck,new List<List<IntPoint>>(),ClipType.ctUnion);
   deck.Clear();deck.AddRange(merged);
  }
  readonly List<(float3 A,float3 B)> markings=new List<(float3,float3)>();
  internal void Marking(Bezier4x3 c){
   var lo=math.min(math.min(c.a,c.b),math.min(c.c,c.d))-origin;
   var hi=math.max(math.max(c.a,c.b),math.max(c.c,c.d))-origin;
   if(math.any(lo.xz>128)||math.any(hi.xz< -128))return;
   int n=Straight(c)?1:Steps(c);var a=c.a;
   for(int i=1;i<=n;i++){var b=Geometry.Position(c,i/(float)n);markings.Add((a,b));a=b;}
  }
  float3 PaintedLimit(float3 edge,float3 outward,float3 forward,List<(float3 A,float3 B)> nearby){
   float extent=0;
   foreach(var mark in nearby){
    if(math.any(edge.xz<math.min(mark.A.xz,mark.B.xz)-.45f)||math.any(edge.xz>math.max(mark.A.xz,mark.B.xz)+.45f))continue;
    var delta=mark.B-mark.A;float len=math.lengthsq(delta.xz);
    if(len<.0001f||math.pow(math.dot(delta.xz,forward.xz),2)<.94f*len)continue;
    float t=math.saturate(math.dot((edge-mark.A).xz,delta.xz)/len);
    var offset=mark.A+t*delta-edge;
    if(math.abs(offset.y)>.45f||math.lengthsq(offset.xz)>.45f*.45f||math.abs(math.dot(offset.xz,forward.xz))>.08f)continue;
    extent=math.max(extent,math.dot(offset,outward));
   }
   return edge+outward*extent;
  }
  internal void Occupied(Lane lane){
   var c=lane.Curve;var nearby=new List<(float3 A,float3 B)>();
   var margin=lane.Width*.5f+.6f;
   var min=math.min(math.min(c.a,c.b),math.min(c.c,c.d)).xz-margin;
   var max=math.max(math.max(c.a,c.b),math.max(c.c,c.d)).xz+margin;
   foreach(var mark in markings)
    if(!math.any(math.max(mark.A.xz,mark.B.xz)<min)&&!math.any(math.min(mark.A.xz,mark.B.xz)>max))nearby.Add(mark);
   int n=nearby.Count==0&&Straight(c)?1:Steps(c);
   var p=new List<IntPoint>(2*n+2);
   for(int side=1;side>=-1;side-=2)for(int i=0;i<=n;i++){
    float t=(side==1?i:n-i)/(float)n;
    var forward=Geometry.Tangent(c,t);var outward=Geometry.Left(forward)*side;
    var edge=Geometry.Position(c,t)+outward*(lane.Width*.5f+.05f);
    p.Add(Point(nearby.Count==0?edge:PaintedLimit(edge,outward,forward,nearby)));
   }
   Positive(p);traffic.Add(p);
  }
  internal static bool Orient(Lane a,Lane b,float limit,out Bezier4x3 x,out Bezier4x3 y){
   x=a.Curve;y=b.Curve;
   float start=math.distance(x.a.xz,y.a.xz),end=math.distance(x.d.xz,y.d.xz);
   if(end<start){x=Geometry.Reverse(x);y=Geometry.Reverse(y);float tmp=end;end=start;start=tmp;}
   float half=(a.Width+b.Width)*.5f;
   if(start>half+.65f||end-start<1||end-half<1||math.abs(x.a.y-y.a.y)>.55f||math.abs(x.d.y-y.d.y)>1.25f)return false;
   var forward=math.normalizesafe((x.d-x.a+y.d-y.a).xz);
   var normal=new float2(-forward.y,forward.x);
   float gap=math.abs(math.dot((x.d-y.d).xz,normal))-half;
   return gap>=1&&gap<=limit&&math.dot(Geometry.Tangent(x,0),Geometry.Tangent(y,0))>.75f&&
    math.dot(Geometry.Tangent(x,1),Geometry.Tangent(y,1))>.55f&&math.distance(x.a.xz,x.d.xz)<=128&&math.distance(y.a.xz,y.d.xz)<=128;
  }
  static List<List<IntPoint>> Clip(List<List<IntPoint>> subject,List<List<IntPoint>> mask,ClipType op){
   var c=new Clipper();c.AddPaths(subject,PolyType.ptSubject,true);c.AddPaths(mask,PolyType.ptClip,true);
   var result=new List<List<IntPoint>>();c.Execute(op,result,PolyFillType.pftNonZero,PolyFillType.pftNonZero);return result;
  }
  internal List<float2> Region(Bezier4x3 x,Bezier4x3 y){
   var p=new List<IntPoint>();int n=Straight(x)&&Straight(y)?1:math.max(Steps(x),Steps(y));
   for(int i=0;i<=n;i++)p.Add(Point(Geometry.Position(x,i/(float)n)));
   for(int i=n;i>=0;i--)p.Add(Point(Geometry.Position(y,i/(float)n)));
   Positive(p);
   var paved=Clip(new List<List<IntPoint>>{p},deck,ClipType.ctIntersection);
   if(paved.Count==0)return null;
   var free=Clip(paved,traffic,ClipType.ctDifference);
   List<IntPoint> best=null;double area=0;
   foreach(var part in free){
    double size=Clipper.Area(part);
    if(size< -10000)return null; // Islands enclosed by a candidate require holes.
    if(size<500000)continue;
    if(best!=null)return null; // A crossing or gap divided the wedge.
    best=part;area=size;
   }
   if(best==null||area>4096e6)return null;
   var clean=Clipper.CleanPolygon(best,5);
   if(clean.Count>64)return null;
   var result=new List<float2>(clean.Count);
   foreach(var v in clean)result.Add(new float2(v.X*.001f,v.Y*.001f));
   return PolygonFillGeometry.Valid(result)?result:null;
  }
 }
}
