using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Entities;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {public partial class StyleSystem {
 // A painted median opening has two separate rails. The regular graph can
 // close one gap, but these rails may continue past both ends on other owners.
 void AddMedianFill(Entity owner,List<JunctionFillGeometry.Lane> lanes,int arms,float limit){
  if(arms<2||arms>3||lanes.Count<2)return;
  // No median is possible when all traffic follows the same direction.
  bool opposing=false;
  var first=Geometry.Tangent(lanes[0].Curve,.5f);
  foreach(var lane in lanes)if(math.dot(first,Geometry.Tangent(lane.Curve,.5f))<.4f){opposing=true;break;}
  if(!opposing)return;
  var rails=new List<FillEdge>();var other=new List<FillEdge>();
  foreach(var edge in junctionFillSources){
   if(edge.Owner!=owner||edge.Fill!=0||edge.ManualBoundary)continue;
   if(edge.Style==1)rails.Add(edge);else other.Add(edge);
  }
  if(rails.Count>2||other.Count>32||RoundaboutNode(owner))return;
  foreach(var link in EntityManager.GetBuffer<Game.Net.ConnectedEdge>(owner,true))
   if(!IsRoad(link.m_Edge)||InvisibleStyleEdge(link.m_Edge))return;
  // Unstyled roads can expose white inner edge markings. Try only actual
  // edge lines with lane support, never the dashed lane dividers.
  if(rails.Count<2){
   var white=new List<FillEdge>();
   foreach(var e in other){
    if(e.Index>=0){white.Add(e);continue;}
    if(!Live(e.AutomaticSource))continue;
    var name=assets.Name(Prefab(e.AutomaticSource));
    if(IsNativeEdgeLine(name)||name==DrawnLinePolicy.Assets[0])white.Add(e);
   }
   if(white.Count+rails.Count<2||white.Count>12)return;
   int yellow=rails.Count;
   rails.AddRange(white);
   for(int i=0;i<rails.Count-1;i++){
    for(int j=i+1;j<rails.Count;j++){
     if(TryMedianPair(owner,lanes,arms,limit,rails[i],rails[j],other))return;
    }
    if(yellow==1)return;
   }
   return;
  }
  TryMedianPair(owner,lanes,arms,limit,rails[0],rails[1],other);
 }
 bool TryMedianPair(Entity owner,List<JunctionFillGeometry.Lane> lanes,int arms,float limit,FillEdge firstRail,FillEdge secondRail,List<FillEdge> other){
  var a=firstRail.Curve;var b=secondRail.Curve;
  if(math.distancesq(a.a.xz,b.d.xz)<math.distancesq(a.a.xz,b.a.xz))b=Geometry.Reverse(b);
  float span=math.distance(a.a.xz,a.d.xz);
  if(math.distance(a.a.xz,b.a.xz)>math.min(limit,12f)+.005f||span<1||span>128||!MedianTraffic(a,b,lanes,limit))return false;
  var rim=new List<FillEdge>();var sides=new List<Bezier4x3>{a};
  bool end=Cap(a.d,b.d);
  sides.Add(Geometry.Reverse(b));
  bool start=Cap(b.a,a.a);
  // Split carriageways need the visible nose of the island as a stop.
  if(arms==3&&!start&&!end)return false;
  // When yellow rails extend along the first and last straight pieces
  // of a rounded nose, following both strokes creates a backtracking loop.
  // Cut the rails at the actual curved part before tracing and saving.
  for(int i=sides.Count-1;i>=0&&sides.Count>4;i--){
   var piece=sides[i];float len=math.distance(piece.a,piece.d);
   if(len>4||math.dot(Geometry.Tangent(piece,0),Geometry.Tangent(piece,1))<.98f)continue;
   int prev=(i+sides.Count-1)%sides.Count,next=(i+1)%sides.Count;
   var p=sides[prev];var q=sides[next];
   float u=new Geometry.Arc(p).Nearest(piece.d);
   if(u>.45f&&math.distance(Geometry.Position(p,u),piece.d)<.12f){
    p=Geometry.Cut(p,0,u);p.d=piece.d;sides[prev]=p;sides.RemoveAt(i);continue;
   }
   u=new Geometry.Arc(q).Nearest(piece.a);
   if(u<.55f&&math.distance(Geometry.Position(q,u),piece.a)<.12f){
    q=Geometry.Cut(q,u,1);q.a=piece.a;sides[next]=q;sides.RemoveAt(i);
   }
  }
  var ring=new List<FillEdge>();
  foreach(var side in sides)ring.Add(new FillEdge{Owner=owner,Index=-1,Style=1,Curve=side,Spacing=LineFillSpacing,ManualBoundary=true});
  var regions=FillRegions(ring,FillRange);
  if(regions.Count!=1)return false;
  var region=regions[0];
  if(region.Opening.HasValue||!PolygonFillGeometry.Contains(region.Boundary,((Geometry.Position(a,.5f)+Geometry.Position(b,.5f))*.5f-region.Origin).xz))return false;
  region.JunctionRevision=toolRevision;
  // An extra marking across the opening can be an island rim.
  foreach(var edge in other){
   if(edge==firstRail||edge==secondRail||rim.Contains(edge))continue;
   for(int i=1;i<8;i++){
    var point=Geometry.Position(edge.Curve,i/8f);
    if(!PolygonFillGeometry.Contains(region.Boundary,point.xz-region.Origin.xz))continue;
    var arc=new Geometry.Arc(a);
    if(math.abs(Geometry.Position(a,arc.Nearest(point)).y-point.y)<.65f)return false;
   }
  }
  junctionFillPreview.Add(region);
  return true;

  bool Cap(float3 from,float3 to){
   // Follow the short white rim, including the two small end pieces
   // emitted by the edge-line tool. Never follow a branch down the road.
   var at=from;int first=sides.Count,offset=rim.Count;
   float budget=math.distance(from,to)*2.6f;
   for(int i=0;i<8;i++){
    Bezier4x3 next=default;int count=0;FillEdge selected=null;
    foreach(var edge in other){
     if(edge==firstRail||edge==secondRail||rim.Contains(edge))continue;
     var c=edge.Curve;
     if(FillContact(c.d,at))c=Geometry.Reverse(c);
     if(!FillContact(c.a,at)||sides.Count>first&&FillContact(c.d,sides[sides.Count-1].a))continue;
     next=c;selected=edge;count++;
    }
    if(count!=1)break;
    budget-=new Geometry.Arc(next).Length;
    if(budget<0)break;
    rim.Add(selected);next.a=at;
    if(FillContact(next.d,to)){next.d=to;sides.Add(next);return true;}
    sides.Add(next);at=next.d;
   }
   rim.RemoveRange(offset,rim.Count-offset);sides.RemoveRange(first,sides.Count-first);sides.Add(Geometry.Line(from,to));return false;
  }
 }

 static bool MedianTraffic(Bezier4x3 a,Bezier4x3 b,List<JunctionFillGeometry.Lane> lanes,float limit){
  var arcs=new List<Geometry.Arc>();
  foreach(var lane in lanes)arcs.Add(new Geometry.Arc(lane.Curve));
  int steps=math.clamp((int)math.ceil(new Geometry.Arc(a).Length),8,128);
  for(int i=0;i<=steps;i++){
   float t=i/(float)steps;
   var x=Geometry.Position(a,t);var y=Geometry.Position(b,t);
   var axis=Geometry.Tangent(a,t);var cross=y.xz-x.xz;float width=math.length(cross);
   if(!(width>=.8f&&width<=math.min(limit,12f)+.005f)||math.abs(x.y-y.y)>.65f||
      math.dot(axis,Geometry.Tangent(b,t))<.8f||math.abs(math.dot(axis.xz,cross))>.42f*width)return false;
   if(i==0||i==steps)continue;
   var mid=(x+y)*.5f;float left=0,right=0;
   for(int j=0;j<lanes.Count;j++){
    var c=lanes[j].Curve;
    // U-turn connectors return to the same mouth. They do not define a
    // longitudinal traffic lane in the opening.
    if(math.dot(Geometry.Tangent(c,0),Geometry.Tangent(c,1))<-.75f)continue;
    float u=arcs[j].Nearest(mid);var p=Geometry.Position(c,u);
    if(math.abs(p.y-mid.y)>.85f)continue;
    var delta=p.xz-mid.xz;float lateral=math.dot(delta,cross)/width;
    if(math.abs(math.dot(delta,axis.xz))>2f)continue;
    float room=math.abs(lateral)-lanes[j].Width*.5f-width*.5f;
    if(room<-.18f)return false;
    if(room>2.5f)continue;
    float along=math.dot(axis,Geometry.Tangent(c,u));
    if(math.abs(along)<.75f)return false;
    if(lateral<0)left=along;else right=along;
   }
   if(left*right>=0)return false;
  }
  return true;
 }
}}
