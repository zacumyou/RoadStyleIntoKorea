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
  internal void Ribbon(Bezier4x3 left,Bezier4x3 right){
   var a=left.a;var b=right.a;
   for(int i=1;i<=32;i++){
    var c=Geometry.Position(left,i/32f);var d=Geometry.Position(right,i/32f);
    Triangle(a,b,d);Triangle(a,d,c);a=c;b=d;
   }
  }
  static bool Straight(Bezier4x3 c)=>math.distancesq(c.b,math.lerp(c.a,c.d,1f/3))<1e-6f&&math.distancesq(c.c,math.lerp(c.a,c.d,2f/3))<1e-6f;
  static int Steps(Bezier4x3 c)=>math.clamp((int)math.ceil((math.distance(c.a,c.b)+math.distance(c.b,c.c)+math.distance(c.c,c.d))/1.5f),4,96);
  // Two half-sections of an arm start together, then diverge towards
  // neighbouring arms. Only their inner seams can bound the central pavement.
  List<IntPoint> core;
  internal bool AddCore(List<(Bezier4x3 A,Bezier4x3 B)> arms,bool requireCenter=true){
   if(arms.Count<3||arms.Count>8)return false;
   bool Close(float3 a,float3 b)=>math.distancesq(a,b)<.05f*.05f;
   var path=new List<IntPoint>();var used=new bool[arms.Count];
   var first=arms[0].A.d;var end=first;
   void Append(Bezier4x3 c){
    for(int i=0;i<32;i++)path.Add(Point(Geometry.Position(c,i/32f)));
   }
   for(int k=0;k<arms.Count;k++){
    int next=-1;bool flip=false;
    for(int i=0;i<arms.Count;i++){
     if(used[i])continue;
     var pair=arms[i];
     if(!Close(pair.A.a,pair.B.a))return false;
     if(k==0&&i!=0)continue;
     if(!Close(pair.A.d,end)&&!Close(pair.B.d,end))continue;
     if(next!=-1)return false;
     next=i;flip=Close(pair.B.d,end);
    }
    if(next<0)return false;
    used[next]=true;
    var a=arms[next].A;var b=arms[next].B;
    Append(Geometry.Reverse(flip?b:a));Append(flip?a:b);
    end=flip?a.d:b.d;
   }
   if(!Close(end,first))return false;
   var clean=Clipper.CleanPolygon(path,2);
   var loop=clean.ConvertAll(p=>new float2(p.X*.001f,p.Y*.001f));
   if(!PolygonFillGeometry.Valid(loop)||(requireCenter&&!PolygonFillGeometry.Contains(loop,float2.zero)))return false;
   Positive(path);core=path;deck.Add(core);return true;
  }
  internal bool InCore(float2 p){
   if(core==null)return false;
   var at=new IntPoint((long)math.round(1000*p.x),(long)math.round(1000*p.y));
   return Clipper.PointInPolygon(at,core)!=0;
  }
  internal static bool PaintedPair(Bezier4x3 a,Bezier4x3 b,float limit,out Bezier4x3 x,out Bezier4x3 y){
   x=a;y=b;
   if(math.min(math.distancesq(a.d,b.a),math.distancesq(a.d,b.d))<
      math.min(math.distancesq(a.a,b.a),math.distancesq(a.a,b.d)))x=Geometry.Reverse(a);
   if(math.distancesq(x.a,b.d)<math.distancesq(x.a,b.a))y=Geometry.Reverse(b);
   if(math.distance(x.a.xz,y.a.xz)>.35f||math.abs(x.a.y-y.a.y)>.45f)return false;
   var d=x.d.xz-y.d.xz;float gap=math.length(d);
   if(gap<.55f||gap>limit||math.abs(x.d.y-y.d.y)>1.25f)return false;
   var u=x.d.xz-x.a.xz;var v=y.d.xz-y.a.xz;
   var axis=math.normalizesafe(u+v);
   if(math.abs(math.dot(axis,d))>gap*.7f||math.min(math.length(u),math.length(v))<2||
      math.max(math.length(u),math.length(v))>128||math.dot(math.normalizesafe(u),math.normalizesafe(v))<.60f)return false;
   float prev=0;int side=0;
   for(int i=1;i<=8;i++){
    var p=Geometry.Position(x,i/8f);var q=Geometry.Position(y,i/8f);
    float spread=PolygonFillGeometry.Cross(axis,p.xz-q.xz);
    if(math.abs(p.y-q.y)>1.25f||math.abs(spread)+.35f<prev)return false;
    if(math.abs(spread)>.2f){
     int sign=spread>0?1:-1;if(side!=0&&side!=sign)return false;
     side=sign;
    }
    prev=math.abs(spread);
   }
   return side!=0;
  }
  // Match the two painted sides to distinct travel lanes. Neither line
  // direction nor the order of lanes in the buffer indicates traffic flow.
  internal static bool MatchPaint(Bezier4x3 x,Bezier4x3 y,float wx,float wy,List<Bezier4x3> paint,out Bezier4x3 a,out Bezier4x3 b){
   a=x;b=y;
   if(paint.Count>48)return false;
   bool Adjacent(Bezier4x3 lane,Bezier4x3 mark,float half){
    var delta=Geometry.Position(lane,.5f)-Geometry.Position(mark,.5f);
    return math.abs(math.length(delta.xz)-half)<.75f&&math.abs(delta.y)<.55f&&
           math.abs(math.distance(lane.a.xz,mark.a.xz)-half)<.6f&&
           math.abs(math.distance(lane.d.xz,mark.d.xz)-half)<.6f&&
           math.abs(lane.a.y-mark.a.y)<.55f&&math.abs(lane.d.y-mark.d.y)<.55f;
   }
   float best=1.5f;bool found=false;
   foreach(var p in paint){
    var u=math.distancesq(p.a.xz,x.a.xz)<math.distancesq(p.d.xz,x.a.xz)?p:Geometry.Reverse(p);
    if(!Adjacent(x,u,wx*.5f))continue;
    foreach(var q in paint){
     var v=math.distancesq(q.a.xz,y.a.xz)<math.distancesq(q.d.xz,y.a.xz)?q:Geometry.Reverse(q);
     if(!Adjacent(y,v,wy*.5f)||!PaintedPair(u,v,128,out var left,out var right))continue;
     float error=math.abs(math.distance(left.d.xz,right.d.xz)-(math.distance(x.d.xz,y.d.xz)-(wx+wy)*.5f));
     if(error>=best)continue;
     best=error;a=left;b=right;found=true;
    }
   }
   return found;
  }
  internal bool FitsDeck(List<float2> outline){
   var path=outline.ConvertAll(p=>new IntPoint((long)math.round(p.x*1000),(long)math.round(p.y*1000)));
   Positive(path);
   var expanded=new ClipperOffset();expanded.AddPath(path,JoinType.jtRound,EndType.etClosedPolygon);
   var tree=new PolyTree();expanded.Execute(ref tree,400);var margin=Clipper.ClosedPathsFromPolyTree(tree);
   if(margin.Count!=1)return false;
   foreach(var outside in Clip(margin,deck,ClipType.ctDifference))
    if(System.Math.Abs(Clipper.Area(outside))>10000)return false;
   return true;
  }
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
  // Positive local X is driver-right, positive local Y is forward.
  // The hatch renderer adds its own 45 degrees to the stored rotation.
  internal static float? ForkRotation(Bezier4x3 a,Bezier4x3 b){
   var u=math.normalizesafe(Geometry.Tangent(a,.5f).xz);
   var v=math.normalizesafe(Geometry.Tangent(b,.5f).xz);
   if(math.dot(u,v)<.55f)return null;
   var forward=u+v;
   return PolygonFillGeometry.NormalizeAngle(math.degrees(math.atan2(-forward.x,forward.y)));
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
   // A four-way split shares the owner's 128 saved sides across three
   // wedges. Use 12 mm cleanup only for dense outlines, within the
   // 50 mm traffic allowance. Keep the original save limit.
   if(clean.Count>42)clean=Clipper.CleanPolygon(best,12);
   if(clean.Count>64)return null;
   var result=new List<float2>(clean.Count);
   foreach(var v in clean)result.Add(new float2(v.X*.001f,v.Y*.001f));
   return PolygonFillGeometry.Valid(result)?result:null;
  }
 }
}
