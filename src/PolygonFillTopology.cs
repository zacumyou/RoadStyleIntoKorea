using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  // In plan view two strokes may touch even when their authored heights differ
  // slightly. Keep the vertical gate separate so stacked roads stay separate.
  static bool FillContact(float3 a,float3 b) =>
   math.distancesq(a.xz,b.xz)<=.20f*.20f && math.abs(a.y-b.y)<=.45f;

  sealed class FillVertex {
   internal float3 Position;
   internal readonly List<FillSpan> Links=new List<FillSpan>();
  }
  sealed class FillSpan {
   internal FillVertex Start,End;
   internal FillEdge Source;
   internal Bezier4x3 Curve;
  }

  static List<FillRegion> FillRegions(List<FillEdge> edges){
   var result=new List<FillRegion>();
   // Boundary color does not change enclosure. Trace saved and unpainted strokes
   // separately so a neighbouring fill can never take a saved boundary away.
   var groups=new Dictionary<(int,long),List<FillEdge>>();
   foreach(var edge in edges){
    var key=(0,edge.Fill);
    if(!groups.TryGetValue(key,out var list))groups[key]=list=new List<FillEdge>();
    list.Add(edge);
   }
   foreach(var group in groups.Values)TraceFillGroup(group,result);
   return result;
  }

  const float FillReach=3f;
  sealed class LooseEnd {
   internal FillVertex Vertex;
   internal float3 Direction,Meeting;
   internal LooseEnd Partner;
   internal int Candidates;
  }

  static bool TryMeeting(LooseEnd first,LooseEnd second,out float3 meeting){
   meeting=default;
   var a=first.Vertex.Position;var b=second.Vertex.Position;
   var delta=b.xz-a.xz;
   float gap=math.length(delta);
   if(gap<.001f||gap>2*FillReach||math.abs(a.y-b.y)>.45f)return false;
   var u=first.Direction;var v=second.Direction;
   float det=PolygonFillGeometry.Cross(u.xz,v.xz);
   float forward,back;
   if(math.abs(det)<.02f){
    // Opposing strokes can bridge a short break in a straight painted side.
    if(gap>FillReach||math.dot(u.xz,delta/gap)<.995f||math.dot(v.xz,-delta/gap)<.995f)return false;
    forward=back=gap*.5f;
   }else{
    forward=PolygonFillGeometry.Cross(delta,v.xz)/det;
    back=PolygonFillGeometry.Cross(delta,u.xz)/det;
    if(forward<0||back<0||forward>FillReach||back>FillReach)return false;
   }
   var p=a+u*forward;var q=b+v*back;
   if(math.abs(p.y-q.y)>.45f)return false;
   meeting=(p+q)*.5f;return true;
  }

  static void CloseSmallGaps(List<FillVertex> vertices,List<FillSpan> spans){
   var cells=new Dictionary<int2,List<LooseEnd>>();
   var ends=new List<LooseEnd>();
   foreach(var vertex in vertices){
    if(vertex.Links.Count!=1)continue;
    var span=vertex.Links[0];
    var direction=span.Start==vertex?-Geometry.Tangent(span.Curve,0):Geometry.Tangent(span.Curve,1);
    float horizontal=math.length(direction.xz);
    if(horizontal<.001f)continue;
    var end=new LooseEnd{Vertex=vertex,Direction=direction/horizontal};
    var cell=(int2)math.floor(vertex.Position.xz/(2*FillReach));
    for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++){
     if(!cells.TryGetValue(cell+new int2(x,z),out var nearby))continue;
     foreach(var other in nearby){
      if(other.Vertex.Links[0].Source==span.Source||!TryMeeting(end,other,out var meeting))continue;
      end.Candidates++;other.Candidates++;
      end.Partner=other;other.Partner=end;end.Meeting=other.Meeting=meeting;
     }
    }
    if(!cells.TryGetValue(cell,out var bucket))cells[cell]=bucket=new List<LooseEnd>();
    bucket.Add(end);ends.Add(end);
   }
   void Join(FillVertex from,FillVertex to,FillEdge source){
    var link=new FillSpan{Start=from,End=to,Source=source,Curve=Geometry.Line(from.Position,to.Position)};
    from.Links.Add(link);to.Links.Add(link);spans.Add(link);
   }
   foreach(var end in ends){
    var partner=end.Partner;
    if(end.Candidates!=1||partner.Candidates!=1||end.Vertex.Links.Count!=1)continue;
    var a=end.Vertex;var b=partner.Vertex;
    if(FillContact(a.Position,end.Meeting)||FillContact(b.Position,end.Meeting)){
     Join(a,b,a.Links[0].Source);
    }else{
     var tip=new FillVertex{Position=end.Meeting};vertices.Add(tip);
     Join(a,tip,a.Links[0].Source);Join(tip,b,b.Links[0].Source);
    }
   }
  }
  static void TraceFillGroup(List<FillEdge> edges,List<FillRegion> result){
   var vertices=new List<FillVertex>();
   FillVertex Vertex(float3 p){
    foreach(var v in vertices)if(FillContact(v.Position,p))return v;
    var added=new FillVertex{Position=p};vertices.Add(added);return added;
   }
   var spans=new List<FillSpan>();
   foreach(var edge in edges){
    var curve=edge.Curve;
    var arc=new Geometry.Arc(curve);
    var cuts=new List<float>{0,1};
    var min=math.min(math.min(curve.a,curve.b),math.min(curve.c,curve.d));
    var max=math.max(math.max(curve.a,curve.b),math.max(curve.c,curve.d));
    void Contact(float3 p){
     if(math.any(p.xz<min.xz-.20f)||math.any(p.xz>max.xz+.20f)||p.y<min.y-.45f||p.y>max.y+.45f)return;
     if(FillContact(p,curve.a)||FillContact(p,curve.d))return;
     var t=arc.Nearest(p);
     if(FillContact(p,Geometry.Position(curve,t)))cuts.Add(t);
    }
    foreach(var other in edges)if(other!=edge){Contact(other.Curve.a);Contact(other.Curve.d);}
    cuts.Sort();var start=Vertex(curve.a);float from=0;
    for(int i=1;i<cuts.Count;i++){
     var end=Vertex(Geometry.Position(curve,cuts[i]));
     if(start==end)continue;
     var span=new FillSpan{Source=edge,Start=start,End=end,Curve=Geometry.Cut(curve,from,cuts[i])};
     start.Links.Add(span);end.Links.Add(span);spans.Add(span);
     start=end;from=cuts[i];
    }
   }

   CloseSmallGaps(vertices,spans);
   // A short opening in one otherwise continuous contour can face away from
   // its opposite end (notably where two strokes reach a crosswalk).
   var walked=new HashSet<FillSpan>();
   foreach(var start in vertices){
    if(start.Links.Count!=1)continue;
    var edge=start.Links[0];var at=start;int count=0;float perimeter=0;
    while(count<128 && walked.Add(edge)){
     count++;perimeter+=math.distance(edge.Curve.a.xz,edge.Curve.d.xz);
     at=edge.Start==at?edge.End:edge.Start;
     if(at.Links.Count!=2)break;
     edge=at.Links[0]==edge?at.Links[1]:at.Links[0];
    }
    if(count<3||at==start||at.Links.Count!=1)continue;
    var gap=math.distance(start.Position.xz,at.Position.xz);
    if(gap>math.min(2f,perimeter*.08f)||math.abs(start.Position.y-at.Position.y)>.45f)continue;
    float2 Heading(FillVertex vertex){
     var side=vertex.Links[0];
     return math.normalizesafe((side.Start==vertex?Geometry.Tangent(side.Curve,0):Geometry.Tangent(side.Curve,1)).xz);
    }
    if(math.abs(PolygonFillGeometry.Cross(Heading(start),Heading(at)))<.10f)continue;
    var cap=new FillSpan{Start=start,End=at,Source=start.Links[0].Source,Curve=Geometry.Line(start.Position,at.Position)};
    start.Links.Add(cap);at.Links.Add(cap);spans.Add(cap);
   }
   // Strip dangling continuations first. What remains is independent of the
   // drawing order and of which endpoint was drawn first.
   var leaves=new List<FillVertex>();
   foreach(var vertex in vertices)if(vertex.Links.Count==1)leaves.Add(vertex);
   for(int i=0;i<leaves.Count;i++){
    var vertex=leaves[i];if(vertex.Links.Count!=1)continue;
    var link=vertex.Links[0];var other=vertex==link.Start?link.End:link.Start;
    vertex.Links.Clear();other.Links.Remove(link);
    if(other.Links.Count==1)leaves.Add(other);
   }
   var visited=new HashSet<FillSpan>();
   foreach(var seed in spans){
    if(seed.Start.Links.Count!=2||!seed.Start.Links.Contains(seed)||visited.Contains(seed))continue;
    var region=new FillRegion{Origin=seed.Start.Position};
    var vertex=seed.Start;var span=seed;
    while(region.Sides.Count<128 && visited.Add(span)){
     var forward=span.Start==vertex;
     var side=forward?span.Curve:Geometry.Reverse(span.Curve);
     region.Sides.Add(side);
     if(!region.Edges.Contains(span.Source))region.Edges.Add(span.Source);
     var steps=math.clamp((int)math.ceil(new Geometry.Arc(side).Length/.5f),1,256);
     for(int i=0;i<steps;i++)region.Boundary.Add((Geometry.Position(side,i/(float)steps)-region.Origin).xz);
     vertex=forward?span.End:span.Start;
     if(vertex.Links.Count!=2)break;
     if(vertex==seed.Start){
      if(region.Edges.Count>=2&&PolygonFillGeometry.ValidFillContour(region.Boundary)){
       region.ChevronTip=PolygonFillGeometry.HasChevronTip(region.Boundary);result.Add(region);
      }
      break;
     }
     span=vertex.Links[0]==span?vertex.Links[1]:vertex.Links[0];
    }
   }
  }
 }
}
