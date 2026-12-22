using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 // The four or six boundary curves are stored inner-first, then the end
 // cap, the reversed outer edge and the start cap. No extra save buffer.
 static IEnumerable<FillRegion> ShoulderStrips(Entity owner,List<(Bezier4x3 Inner,Bezier4x3 Outer)> halves,int revision){
  var pieces=new List<(Bezier4x3 Inner,Bezier4x3 Outer)>();
  foreach(var pair in halves){
   float Hull(Bezier4x3 c)=>math.distance(c.a,c.b)+math.distance(c.b,c.c)+math.distance(c.c,c.d);
   int count=math.max(1,(int)math.ceil(math.max(Hull(pair.Inner),Hull(pair.Outer))/110));
   if(count>16)yield break;
   for(int i=0;i<count;i++){
    Bezier4x3 Piece(Bezier4x3 c)=>count==1?c:Geometry.Cut(c,i/(float)count,(i+1f)/count);
    pieces.Add((Piece(pair.Inner),Piece(pair.Outer)));
   }
  }
  for(int i=0;i<pieces.Count;i++){
   var a=pieces[i];var b=a;
   // Keep long or sharply folded runs inside the normal 128 m fill limit.
   bool join=i==0&&pieces.Count==2&&new Geometry.Arc(a.Inner).Length+new Geometry.Arc(pieces[1].Inner).Length<116&&
    new Geometry.Arc(a.Outer).Length+new Geometry.Arc(pieces[1].Outer).Length<116;
   if(join)b=pieces[++i];
   var r=new FillRegion{Origin=a.Inner.a,JunctionRevision=revision};
   void Side(Bezier4x3 c){
    r.Sides.Add(c);r.Edges.Add(new FillEdge{Owner=owner,Index=-1,ManualBoundary=true,Shoulder=true,Spacing=PolygonFillGeometry.Spacing,Curve=c});
   }
   Side(a.Inner);if(join)Side(b.Inner);
   Side(Geometry.Line(b.Inner.d,b.Outer.d));
   Side(Geometry.Reverse(b.Outer));if(join)Side(Geometry.Reverse(a.Outer));
   Side(Geometry.Line(a.Outer.a,a.Inner.a));
   if(ShoulderOutline(r))yield return r;
  }
 }
 static bool ShoulderOutline(FillRegion r){
  var s=r.Sides;
  if(s.Count!=4&&s.Count!=6)return false;
  int n=s.Count/2-1;
  for(int i=0;i<s.Count;i++)if(math.distance(s[i].d,s[(i+1)%s.Count].a)>.05f)return false;
  for(int i=0;i<s.Count;i++){
   var c=s[i];int steps=i==n||i==s.Count-1?1:math.clamp((int)math.ceil(new Geometry.Arc(c).Length),2,128);
   for(int j=0;j<steps;j++)r.Boundary.Add((Geometry.Position(c,j/(float)steps)-r.Origin).xz);
  }
  if(!PolygonFillGeometry.Valid(r.Boundary))return false;
  r.ShoulderRails=new Geometry.Arc[2*n];
  for(int i=0;i<n;i++){
   r.ShoulderRails[i]=new Geometry.Arc(s[i]);
   r.ShoulderRails[n+i]=new Geometry.Arc(s[n+1+i]);
  }
  return true;
 }
 static float ShoulderHeight(FillRegion r,float3 p){
  float best=float.MaxValue,height=r.Origin.y;
  foreach(var arc in r.ShoulderRails){
   var pos=Geometry.Position(arc.Curve,arc.Nearest(p));
   float d=math.distancesq(pos.xz,p.xz);
   if(d<best){height=pos.y;best=d;}
  }
  return height;
 }
 static bool RestoreShoulder(List<FillEdge> edges,List<FillRegion> result){
  if(edges.Count!=4&&edges.Count!=6||!edges.TrueForAll(e=>e.Shoulder&&e.Owner==edges[0].Owner))return false;
  var r=new FillRegion();r.Edges.AddRange(edges);r.Edges.Sort((a,b)=>a.Index.CompareTo(b.Index));
  foreach(var e in r.Edges)r.Sides.Add(e.Curve);
  r.Origin=r.Sides[0].a;
  if(!ShoulderOutline(r))return false;
  result.Add(r);return true;
 }
 // Develop the strip into metres along and across the road, then map
 // hatch vertices back through paired stations, including curved sections.
 // The rendered station axis always has the outside rail on its right.
 // Reflect right-hand shoulders so the forward end points into the road.
 static bool? ShoulderRight(FillRegion r,IEnumerable<Bezier4x3> drives){
  var rail=r.Sides[0];var p=Geometry.Position(rail,.5f);
  var outward=math.normalizesafe((Geometry.Position(r.Sides[r.Sides.Count-2],.5f)-p).xz);
  float best=float.MaxValue;bool? right=null;
  foreach(var curve in drives){
   var arc=new Geometry.Arc(curve);float t=arc.Nearest(p);
   var q=Geometry.Position(curve,t);
   float distance=math.distancesq(q,p);
   if(distance>=best||math.abs(q.y-p.y)>4||math.dot((q-p).xz,outward)>.1f)continue;
   var travel=math.normalizesafe(Geometry.Tangent(curve,t).xz);
   float side=PolygonFillGeometry.Cross(travel,outward);
   if(math.abs(side)<.65f)continue;
   best=distance;right=side<0;
  }
  return right;
 }
 static bool ReverseShoulder(FillRegion r)=>PolygonFillGeometry.Area(r.Boundary)>0;
 // Map road distance and signed distance from the shoulder centre to the two rails.
 static float ShoulderStations(FillRegion r,List<(float2 a,float2 b,float d)> rail=null){
  int n=r.Sides.Count/2-1;float length=0;float2 last=default;
  for(int i=0;i<n;i++){
   var inner=r.Sides[i];var outer=Geometry.Reverse(r.Sides[2*n-i]);
   int steps=math.clamp((int)math.ceil(r.ShoulderRails[i].Length*2),4,240);
   for(int k=i==0?0:1;k<=steps;k++){
    float t=k/(float)steps;
    var a=(Geometry.Position(inner,t)-r.Origin).xz;var b=(Geometry.Position(outer,t)-r.Origin).xz;
    var mid=(a+b)*.5f;
    if(k>0)length+=math.distance(last,mid);
    last=mid;rail?.Add((a,b,length));
   }
  }
  return length;
 }
 static IEnumerable<List<float2>> ShoulderBands(FillRegion r,float spacing,bool mirror,float angle,float stroke,double start=0,double scale=1){
  var rail=new List<(float2 a,float2 b,float d)>();
  float length=ShoulderStations(r,rail);
  if(length<.5f)yield break;
  bool reverseStation=ReverseShoulder(r);
  float2 MapPoint(float2 uv){
   uv.x=(float)(uv.x/scale);
   if(reverseStation)uv.x=length-uv.x;
   int lo=0,hi=rail.Count-1;
   while(hi-lo>1){int mid=(lo+hi)/2;if(rail[mid].d<uv.x)lo=mid;else hi=mid;}
   var l=rail[lo];var h=rail[hi];float f=math.saturate((uv.x-l.d)/math.max(.0001f,h.d-l.d));
   var a=math.lerp(l.a,h.a,f);var b=math.lerp(l.b,h.b,f);
   return math.lerp(a,b,math.saturate(.5f+uv.y/math.max(.001f,math.distance(a,b))));
  }
  var strip=new List<float2>(2*rail.Count);
  for(int pass=0;pass<2;pass++)for(int i=0;i<rail.Count;i++){
   var v=rail[(pass==0)!=reverseStation?i:rail.Count-1-i];
   float x=reverseStation?length-v.d:v.d;
   strip.Add(new float2((float)(scale*x),(pass==0?-.5f:.5f)*math.distance(v.a,v.b)));
  }
  // Bands are spaced perpendicular to the hatch, not along the road.
  var direction=PolygonFillGeometry.HatchDirection(mirror,angle);
  float phase=(float)((direction.y*start)%spacing);
  foreach(var band in PolygonFillGeometry.Bands(strip,2,spacing,mirror,angle,stroke,phase,true)){
   var polygon=new List<float2>();
   for(int k=0;k<band.Count;k++){
    var a=band[k];var b=band[(k+1)%band.Count];int steps=math.max(1,(int)math.ceil(math.abs(b.x-a.x)));
    // Keep the exact centre crossing even on tight bends or tapered shoulders.
    float crossing=a.y*b.y<0?a.y/(a.y-b.y):-1;
    for(int j=0;j<steps;j++){
     float t=j/(float)steps;
     polygon.Add(MapPoint(math.lerp(a,b,t)));
     if(crossing>t+.0001f&&crossing<(j+1f)/steps-.0001f)
      polygon.Add(MapPoint(new float2(math.lerp(a.x,b.x,crossing),0)));
    }
   }
   if(math.abs(PolygonFillGeometry.Area(polygon))>.002f)yield return polygon;
  }
 }
}}
