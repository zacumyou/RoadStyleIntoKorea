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
   internal bool AmbiguousEnd;
   internal int Order;
   internal readonly List<FillSpan> Links=new List<FillSpan>();
  }
  sealed class FillSpan {
   internal FillVertex Start,End;
   internal FillEdge Source;
   internal bool StoreOpening,StoreSeam;
   internal Bezier4x3 Curve;
   internal float3 Min,Max;
   internal int Steps;
   internal float PlanLength;
   internal FillSpan(FillVertex start,FillVertex end,FillEdge source,Bezier4x3 curve){
    Start=start;End=end;Source=source;Curve=curve;
    Min=math.min(math.min(curve.a,curve.b),math.min(curve.c,curve.d));
    Max=math.max(math.max(curve.a,curve.b),math.max(curve.c,curve.d));
    bool line=math.distancesq(curve.b,math.lerp(curve.a,curve.d,1f/3))<.00001f&&
              math.distancesq(curve.c,math.lerp(curve.a,curve.d,2f/3))<.00001f;
    float length=line?math.distance(curve.a,curve.d):new Geometry.Arc(curve).Length;
    Steps=line?1:math.clamp((int)math.ceil(length/.5f),2,256);
    if(line)PlanLength=math.distance(curve.a.xz,curve.d.xz);
    else{
     var previous=curve.a.xz;
     for(int i=1;i<=Steps;i++){
      var point=Geometry.Position(curve,i/(float)Steps).xz;
      PlanLength+=math.distance(previous,point);
      previous=point;
     }
    }
   }
  }

  static List<FillRegion> FillRegions(List<FillEdge> edges,int range=DefaultFillRange){
   var result=new List<FillRegion>();
   // Boundary color does not change enclosure. Trace saved and unpainted strokes
   // separately so a neighbouring fill can never take a saved boundary away.
   var groups=new Dictionary<long,List<FillEdge>>();
   foreach(var edge in edges){
    var key=edge.Fill;
    if(!groups.TryGetValue(key,out var list))groups[key]=list=new List<FillEdge>();
    list.Add(edge);
   }
   List<FillSpan> savedBoundaries=null;
   if(groups.Count>1&&groups.ContainsKey(0)){
    savedBoundaries=new List<FillSpan>();
    foreach(var edge in edges)if(edge.Fill!=0)savedBoundaries.Add(new FillSpan(null,null,edge,edge.Curve));
   }
   foreach(var group in groups){
    bool unsaved=group.Key==0;
    TraceFillGroup(group.Value,result,unsaved?savedBoundaries:null,FillOpeningLimit(unsaved?range:DefaultFillRange));
   }
   return result;
  }

  static void PrepareFillPicking(List<FillRegion> regions){
   foreach(var region in regions){
    region.Area=math.abs(PolygonFillGeometry.Area(region.Boundary));
    region.Min=region.Max=region.Boundary[0];region.Low=region.High=region.Origin.y;
    foreach(var p in region.Boundary){region.Min=math.min(region.Min,p);region.Max=math.max(region.Max,p);}
    foreach(var side in region.Sides){
     region.Low=math.min(region.Low,math.min(math.min(side.a.y,side.b.y),math.min(side.c.y,side.d.y)));
     region.High=math.max(region.High,math.max(math.max(side.a.y,side.b.y),math.max(side.c.y,side.d.y)));
    }
   }
   regions.Sort((a,b)=>{
    int area=a.Area.CompareTo(b.Area);
    return area!=0?area:(b.Edges[0].Fill!=0).CompareTo(a.Edges[0].Fill!=0);
   });
  }
  static FillRegion PickFillRegion(List<FillRegion> regions,float3 hit){
  foreach(var region in regions){
   var local=hit.xz-region.Origin.xz;
   if(hit.y<region.Low-1.5f||hit.y>region.High+1.5f||math.any(local<region.Min)||math.any(local>region.Max))continue;
   if(PolygonFillGeometry.Contains(region.Boundary,local)&&(region.ShoulderRails==null||math.abs(ShoulderHeight(region,hit)-hit.y)<=1.5f))return region;
  }
   return null;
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
   // Tiny offsets on adjacent drawn curves need not have an exact tangent intersection.
   if(first.Vertex.Links[0].Source.Fill==0&&gap<=1.5f&&math.dot(u.xz,v.xz)<-.94f&&
      math.dot(u.xz,delta/gap)>.90f&&math.dot(v.xz,-delta/gap)>.90f&&
      math.abs(PolygonFillGeometry.Cross(u.xz,delta))<=.35f&&math.abs(PolygonFillGeometry.Cross(v.xz,delta))<=.35f){
    meeting=(a+b)*.5f;return true;
   }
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

  static void CloseSmallGaps(List<FillVertex> vertices,List<FillSpan> spans,List<FillSpan> saved,float limit){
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
      if(other.Vertex.Links[0].Source==span.Source||math.distance(other.Vertex.Position.xz,vertex.Position.xz)>limit||!TryMeeting(end,other,out var meeting))continue;
      end.Candidates++;other.Candidates++;
      end.Partner=other;other.Partner=end;end.Meeting=other.Meeting=meeting;
     }
    }
    if(!cells.TryGetValue(cell,out var bucket))cells[cell]=bucket=new List<LooseEnd>();
    bucket.Add(end);ends.Add(end);
   }
   void Join(FillVertex from,FillVertex to,FillEdge source){
    var link=new FillSpan(from,to,source,Geometry.Line(from.Position,to.Position)){StoreSeam=source.Fill==0};
    from.Links.Add(link);to.Links.Add(link);spans.Add(link);
   }
   foreach(var end in ends){
    var partner=end.Partner;
    end.Vertex.AmbiguousEnd|=end.Candidates>1||partner!=null&&partner.Candidates>1;
    if(end.Candidates!=1||partner.Candidates!=1||end.Vertex.Links.Count!=1)continue;
    var a=end.Vertex;var b=partner.Vertex;
    if(FillContact(a.Position,end.Meeting)||FillContact(b.Position,end.Meeting)){
     if(OpeningBlocked(a,b,spans,saved)){a.AmbiguousEnd=b.AmbiguousEnd=true;continue;}
     Join(a,b,a.Links[0].Source);
    }else{
     var tip=new FillVertex{Position=end.Meeting};
     if(TipOccupied(tip.Position,a.Links[0],b.Links[0],spans)||TipOccupied(tip.Position,null,null,saved)||
        OpeningBlocked(a,tip,spans,saved)||OpeningBlocked(tip,b,spans,saved)){a.AmbiguousEnd=b.AmbiguousEnd=true;continue;}
     vertices.Add(tip);
     Join(a,tip,a.Links[0].Source);Join(tip,b,b.Links[0].Source);
    }
   }
  }
  // A cap is only a picking/rendering boundary. Never turn two disconnected
  // strokes into a polygon just because they face each other.
  const int DefaultFillRange=24;
  static float FillOpeningLimit(int range)=>math.clamp(range,1,48);
  static bool BlocksOpening(FillSpan span,FillVertex start,FillVertex end){
   var a=start.Position;var b=end.Position;
   if(math.any(span.Max<math.min(a,b)-new float3(.2f,.45f,.2f))||
      math.any(span.Min>math.max(a,b)+new float3(.2f,.45f,.2f)))return false;
   float2 delta=b.xz-a.xz;float length=math.length(delta);var axis=delta/length;
   var prev=span.Curve.a;
   for(int i=1;i<=span.Steps;i++){
    var next=i==span.Steps?span.Curve.d:Geometry.Position(span.Curve,i/(float)span.Steps);
    float2 p=prev.xz-a.xz,q=next.xz-a.xz;float side=PolygonFillGeometry.Cross(axis,p),other=PolygonFillGeometry.Cross(axis,q);
    float from=math.dot(axis,p),to=math.dot(axis,q);
    if(math.min(from,to)<length-.02f&&math.max(from,to)>.02f&&math.min(side,other)<=.12f&&math.max(side,other)>=-.12f){
     float t=math.abs(side-other)>.0001f?math.saturate(side/(side-other)):0;
     if(math.abs(side)<=.12f&&math.abs(other)<=.12f&&math.abs(to-from)>.001f)
      t=math.saturate((math.clamp((from+to)*.5f,.02f,length-.02f)-from)/(to-from));
     float along=math.lerp(from,to,t);
     if(along>.01f&&along<length-.01f&&math.abs(math.lerp(side,other,t))<=.12f&&
        math.abs(math.lerp(prev.y,next.y,t)-math.lerp(a.y,b.y,along/length))<=.45f)return true;
    }
    prev=next;
   }
   return false;
  }
  static bool TipOccupied(float3 point,FillSpan first,FillSpan second,List<FillSpan> spans){
   if(spans==null)return false;
   var margin=new float3(.2f,.45f,.2f);
   foreach(var span in spans){
    if(span==first||span==second||math.any(point<span.Min-margin)||math.any(point>span.Max+margin))continue;
    var arc=new Geometry.Arc(span.Curve);
    if(FillContact(point,Geometry.Position(span.Curve,arc.Nearest(point))))return true;
   }
   return false;
  }
  static bool OpeningBlocked(FillVertex start,FillVertex end,List<FillSpan> spans,List<FillSpan> saved){
   foreach(var span in spans)if(BlocksOpening(span,start,end))return true;
   if(saved!=null)foreach(var span in saved)if(BlocksOpening(span,start,end))return true;
   return false;
  }
  static void CloseOpenChains(List<FillVertex> vertices,List<FillSpan> spans,List<FillSpan> saved,float openingLimit){
   var walked=new HashSet<FillSpan>();
   var caps=new List<FillSpan>();
   foreach(var start in vertices){
    if(start.Links.Count!=1||walked.Contains(start.Links[0]))continue;
    var span=start.Links[0];var at=start;float length=0,perimeter=0;int count=0;
    while(count<127&&walked.Add(span)){
     count++;length+=span.PlanLength;
     if(span.Source.Fill!=0)perimeter+=math.distance(span.Curve.a.xz,span.Curve.d.xz);
     at=span.Start==at?span.End:span.Start;
     if(at.Links.Count!=2)break;
     span=at.Links[0]==span?at.Links[1]:at.Links[0];
    }
    // A single curved stock marking must not invent a chord across a bend.
    if(count==1&&start.Links[0].Source.Index<0)continue;
    if(at==start||at.Links.Count!=1||start.AmbiguousEnd||at.AmbiguousEnd)continue;
    float gap=math.distance(start.Position.xz,at.Position.xz);
    if(gap<.2f||gap>openingLimit||gap>length*.8f||math.abs(start.Position.y-at.Position.y)>.45f+.18f*math.min(gap,FillOpeningLimit(DefaultFillRange)))continue;
    bool stored=start.Links[0].Source.Fill!=0;
    if(stored){
     // Saved groups without an explicit closing side predate open fills. Do not
     // reconstruct a missing road after demolition as a new virtual side.
     if(count<3||gap>math.min(2f,perimeter*.08f)||math.abs(start.Position.y-at.Position.y)>.45f)continue;
     float2 Heading(FillVertex v){
      var link=v.Links[0];return math.normalizesafe(Geometry.Tangent(link.Curve,link.Start==v?0:1).xz);
     }
     if(math.abs(PolygonFillGeometry.Cross(Heading(start),Heading(at)))<.10f)continue;
    }
    if(!OpeningBlocked(start,at,spans,saved))
     caps.Add(new FillSpan(start,at,start.Links[0].Source,Geometry.Line(start.Position,at.Position)){StoreOpening=!stored});
   }
   // Decide all candidate conflicts before mutating the graph, independent of draw order.
   bool[] conflicts=null;
   for(int i=1;i<caps.Count;i++)for(int j=0;j<i;j++){
    var a=caps[i];var b=caps[j];
    if(!BlocksOpening(a,b.Start,b.End)&&!BlocksOpening(b,a.Start,a.End))continue;
    if(conflicts==null)conflicts=new bool[caps.Count];
    conflicts[i]=conflicts[j]=true;
   }
   for(int i=0;i<caps.Count;i++){
    if(conflicts!=null&&conflicts[i])continue;
    var cap=caps[i];
    cap.Start.Links.Add(cap);cap.End.Links.Add(cap);spans.Add(cap);
   }
  }
  // Split at true planar crossings and at unique forward projections of short T gaps.
  // Keep exact Bezier slices for persistence. Samples are only used to locate contacts.
  sealed class FillSegment {
   internal FillEdge Edge;
   internal float3 A,B;
   internal float T,Step,Left,Right;
  }
  sealed class FillJoin {
   internal FillEdge Source,Target;
   internal float3 A,B;
   internal float T;
  }
  static Dictionary<FillEdge,List<float>> FillIntersections(List<FillEdge> edges,List<FillJoin> joins){
   var cuts=new Dictionary<FillEdge,List<float>>();
   var segments=new List<FillSegment>();
   const float reach=1.5f;
   foreach(var edge in edges){
    var span=new FillSpan(null,null,edge,edge.Curve);
    int n=span.Steps;
    var a=edge.Curve.a;
    for(int i=0;i<n;i++){
     var b=Geometry.Position(edge.Curve,(i+1f)/n);
     segments.Add(new FillSegment{Edge=edge,A=a,B=b,T=i/(float)n,Step=1f/n,Left=math.min(a.x,b.x),Right=math.max(a.x,b.x)});
     a=b;
    }
   }
   void Cut(FillEdge e,float t){
    if(t<=0||t>=1)return;
    if(!cuts.TryGetValue(e,out var list))cuts[e]=list=new List<float>();
    list.Add(t);
   }
   segments.Sort((a,b)=>a.Left.CompareTo(b.Left));
   var tips=new Dictionary<(FillEdge,bool),FillJoin>();
   void Project(FillSegment s,float u,FillSegment target,float v){
    if(v<0||v>1)return;
    bool start=u<0;
    if(start?s.T!=0:u<=1||s.T+s.Step<.99999f)return;
    var a=start?s.A:s.B;var t=target.T+target.Step*v;
    var b=Geometry.Position(target.Edge.Curve,t);
    float gap=math.distance(a.xz,b.xz);
    if(gap<=.20f||gap>reach||math.abs(a.y-b.y)>.45f||
       FillContact(b,target.Edge.Curve.a)||FillContact(b,target.Edge.Curve.d))return;
    var key=(s.Edge,start);
    if(tips.TryGetValue(key,out var old)){
     if(old!=null&&!FillContact(old.B,b))tips[key]=null;
    }else tips[key]=new FillJoin{Source=s.Edge,Target=target.Edge,T=t,A=a,B=b};
   }
   int comparisons=0;
   for(int i=0;i<segments.Count;i++){
    var a=segments[i];var x=a.B.xz-a.A.xz;
    for(int j=i+1;j<segments.Count&&segments[j].Left<=a.Right+reach;j++){
     // Abandon the entire extra pass on pathological overlapping curves.
     if(++comparisons>2000000)return null;
     var b=segments[j];if(a.Edge==b.Edge||math.max(a.A.z,a.B.z)+reach<math.min(b.A.z,b.B.z)||math.max(b.A.z,b.B.z)+reach<math.min(a.A.z,a.B.z))continue;
     var y=b.B.xz-b.A.xz;var d=b.A.xz-a.A.xz;var det=PolygonFillGeometry.Cross(x,y);
     if(math.abs(det)<.00001f)continue;
     float u=PolygonFillGeometry.Cross(d,y)/det,v=PolygonFillGeometry.Cross(d,x)/det;
     if(u<0||u>1||v<0||v>1){
      if(det*det>.04f*math.lengthsq(x)*math.lengthsq(y)){Project(a,u,b,v);Project(b,v,a,u);}
      continue;
     }
     float t=a.T+u*a.Step,r=b.T+v*b.Step;
     var p=Geometry.Position(a.Edge.Curve,t);var q=Geometry.Position(b.Edge.Curve,r);
     if(!FillContact(p,q))continue;
     if(!FillContact(p,a.Edge.Curve.a)&&!FillContact(p,a.Edge.Curve.d))Cut(a.Edge,t);
     if(!FillContact(q,b.Edge.Curve.a)&&!FillContact(q,b.Edge.Curve.d))Cut(b.Edge,r);
    }
   }
   foreach(var join in tips.Values)if(join!=null){Cut(join.Target,join.T);joins.Add(join);}
   return cuts;
  }

  // Follow the clockwise neighbour of the reverse incoming direction to keep
  // the bounded face on the left. A shared divider belongs to both faces.
  static void FillFaces(List<FillSpan> spans,List<FillRegion> result){
   float Angle(FillSpan link,FillVertex v){
    var d=link.Start==v?Geometry.Tangent(link.Curve,0):-Geometry.Tangent(link.Curve,1);
    return math.atan2(d.z,d.x);
   }
   var seen=new HashSet<(FillSpan,FillVertex)>();
   void Walk(FillSpan first,FillVertex start){
    if(start.Links.Count<2||!start.Links.Contains(first)||seen.Contains((first,start)))return;
    var at=start;var link=first;bool fork=false;
    var region=new FillRegion{Origin=start.Position};
    while(region.Sides.Count<128&&seen.Add((link,at))){
     fork|=at.Links.Count>2;
     bool forward=link.Start==at;
     var side=forward?link.Curve:Geometry.Reverse(link.Curve);
     region.Sides.Add(side);
     region.Edges.Add(FillSnapshot(link.Source,side));
     for(int i=0;i<link.Steps;i++)region.Boundary.Add((Geometry.Position(side,i/(float)link.Steps)-region.Origin).xz);
     at=forward?link.End:link.Start;
     var angle=Angle(link,at);FillSpan next=null;float best=7;
     foreach(var option in at.Links)if(option!=link){
      float delta=angle-Angle(option,at);if(delta<=0)delta+=2*math.PI;
      if(delta<best){best=delta;next=option;}
     }
     if(next==null)return;
     link=next;
     if(at==start&&link==first){
      if(fork&&PolygonFillGeometry.Area(region.Boundary)>0&&PolygonFillGeometry.ValidFillContour(region.Boundary)){
       region.ChevronTip=PolygonFillGeometry.HasChevronTip(region.Boundary);result.Add(region);
      }
      return;
     }
    }
   }
   foreach(var s in spans){Walk(s,s.Start);Walk(s,s.End);}
  }
  static FillEdge FillSnapshot(FillEdge source,Bezier4x3 side)=>new FillEdge{
   Owner=source.Owner,Index=-1,Style=source.Style,Spacing=PolygonFillGeometry.Spacing,ManualBoundary=true,Original=source,Curve=side
  };
  static void TraceFillGroup(List<FillEdge> edges,List<FillRegion> result,List<FillSpan> saved,float openingLimit){
   if(edges.Count>0&&edges[0].Fill!=0&&edges[0].Shoulder){
    RestoreShoulder(edges,result);
    return; // A damaged strip must not be reinterpreted as an ordinary closed area.
   }
   // A clipped fork is saved as consecutive straight sides on one owner.
   // Restore exact closed rings before the 20 cm contact search can turn
   // a narrow tip into a false T junction. FillEdges sorts by colour.
   if(edges.Count>=3&&edges.Count<=128&&edges[0].Fill!=0&&edges.TrueForAll(e=>e.Owner==edges[0].Owner)){
    var ordered=new List<FillEdge>(edges);
    ordered.Sort((a,b)=>a.Index.CompareTo(b.Index));
    var ring=new FillRegion{Origin=ordered[0].Curve.a};
    for(int i=0;i<ordered.Count;i++){
     var e=ordered[i];var c=e.Curve;
     if(e.Index!=ordered[0].Index+i||math.distancesq(c.d,ordered[(i+1)%ordered.Count].Curve.a)>.000004f||
        math.distancesq(c.b,math.lerp(c.a,c.d,1f/3))>.00001f||math.distancesq(c.c,math.lerp(c.a,c.d,2f/3))>.00001f)break;
     ring.Edges.Add(e);ring.Sides.Add(c);ring.Boundary.Add((c.a-ring.Origin).xz);
    }
    if(ring.Edges.Count==edges.Count&&PolygonFillGeometry.Valid(ring.Boundary)){
     ring.ChevronTip=PolygonFillGeometry.HasChevronTip(ring.Boundary);result.Add(ring);return;
    }
   }
   var vertices=new List<FillVertex>();
   var buckets=edges.Count>=24?new Dictionary<int2,List<FillVertex>>():null;
   FillVertex Vertex(float3 p){
    if(buckets!=null){
     var cell=(int2)math.floor(p.xz);FillVertex first=null;
     var lo=(int2)math.floor(p.xz-.20f);var hi=(int2)math.floor(p.xz+.20f);
     for(int x=lo.x;x<=hi.x;x++)for(int z=lo.y;z<=hi.y;z++)
      if(buckets.TryGetValue(new int2(x,z),out var nearby))foreach(var v in nearby)
       if((first==null||v.Order<first.Order)&&FillContact(v.Position,p))first=v;
     if(first!=null)return first;
     var fresh=new FillVertex{Position=p,Order=vertices.Count};vertices.Add(fresh);
     if(!buckets.TryGetValue(cell,out var bucket))buckets[cell]=bucket=new List<FillVertex>();
     bucket.Add(fresh);return fresh;
    }
    foreach(var v in vertices)if(FillContact(v.Position,p))return v;
    var added=new FillVertex{Position=p};vertices.Add(added);return added;
   }
   var spans=new List<FillSpan>();
   var joins=new List<FillJoin>();
   var extra=edges.Count>1&&edges.Count<=256&&edges[0].Fill==0?FillIntersections(edges,joins):null;
   List<float3> endpoints=null;
   if(edges.Count>=24){
    endpoints=new List<float3>(edges.Count*2);
    foreach(var e in edges){endpoints.Add(e.Curve.a);endpoints.Add(e.Curve.d);}
    endpoints.Sort((a,b)=>a.x.CompareTo(b.x));
   }
   foreach(var edge in edges){
    var curve=edge.Curve;
    Geometry.Arc arc=null;
    var cuts=new List<float>{0,1};
    if(extra!=null&&extra.TryGetValue(edge,out var more))cuts.AddRange(more);
    var min=math.min(math.min(curve.a,curve.b),math.min(curve.c,curve.d));
    var max=math.max(math.max(curve.a,curve.b),math.max(curve.c,curve.d));
    void Contact(float3 p){
     if(math.any(p.xz<min.xz-.20f)||math.any(p.xz>max.xz+.20f)||p.y<min.y-.45f||p.y>max.y+.45f)return;
     if(FillContact(p,curve.a)||FillContact(p,curve.d))return;
     if(arc==null)arc=new Geometry.Arc(curve);
     var t=arc.Nearest(p);
     if(FillContact(p,Geometry.Position(curve,t)))cuts.Add(t);
    }
    if(endpoints==null){foreach(var other in edges)if(other!=edge){Contact(other.Curve.a);Contact(other.Curve.d);}}
    else{
     int lo=0,hi=endpoints.Count;float left=min.x-.20f,right=max.x+.20f;
     while(lo<hi){int mid=lo+(hi-lo)/2;if(endpoints[mid].x<left)lo=mid+1;else hi=mid;}
     for(int i=lo;i<endpoints.Count&&endpoints[i].x<=right;i++)Contact(endpoints[i]);
    }
    cuts.Sort();var start=Vertex(curve.a);float from=0;
    for(int i=1;i<cuts.Count;i++){
     var end=Vertex(Geometry.Position(curve,cuts[i]));
     if(start==end&&(from!=0||cuts[i]!=1||math.distance(curve.a.xz,curve.b.xz)+math.distance(curve.c.xz,curve.d.xz)<1))continue;
     var span=new FillSpan(start,end,edge,from==0&&cuts[i]==1?curve:Geometry.Cut(curve,from,cuts[i]));
     start.Links.Add(span);end.Links.Add(span);spans.Add(span);
     start=end;from=cuts[i];
    }
   }

   CloseSmallGaps(vertices,spans,saved,openingLimit);
   foreach(var join in joins){
    if(math.distance(join.A.xz,join.B.xz)>openingLimit)continue;
    var start=Vertex(join.A);var end=Vertex(join.B);
    if(start.Links.Count!=1||start.Links[0].Source!=join.Source||end.Links.Count!=2||
       !end.Links.Exists(s=>s.Source==join.Target)||OpeningBlocked(start,end,spans,saved)||TipOccupied(end.Position,null,null,saved))continue;
    var link=new FillSpan(start,end,join.Source,Geometry.Line(start.Position,end.Position));
    start.Links.Add(link);end.Links.Add(link);spans.Add(link);
   }
   CloseOpenChains(vertices,spans,saved,openingLimit);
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
   if(extra!=null&&vertices.Exists(v=>v.Links.Count>2))FillFaces(spans,result);
   bool maySlice=extra!=null&&extra.Count>0||spans.Exists(s=>s.StoreSeam);
   var visited=new HashSet<FillSpan>();
   foreach(var seed in spans){
    if(seed.Start.Links.Count!=2||!seed.Start.Links.Contains(seed)||visited.Contains(seed))continue;
    var region=new FillRegion{Origin=seed.Start.Position};
    var vertex=seed.Start;var span=seed;
    List<FillEdge> parts=maySlice?new List<FillEdge>():null;
    bool sliced=false;
    while(region.Sides.Count<128 && visited.Add(span)){
     var forward=span.Start==vertex;
     var side=forward?span.Curve:Geometry.Reverse(span.Curve);
     region.Sides.Add(side);
     if(parts!=null){
      parts.Add(FillSnapshot(span.Source,side));
      sliced|=span.StoreSeam||extra!=null&&extra.ContainsKey(span.Source);
     }
     if(span.StoreOpening)region.Opening=side;
     if(!region.Edges.Contains(span.Source))region.Edges.Add(span.Source);
     var steps=span.Steps;
     for(int i=0;i<steps;i++)region.Boundary.Add((Geometry.Position(side,i/(float)steps)-region.Origin).xz);
     vertex=forward?span.End:span.Start;
     if(vertex.Links.Count!=2)break;
     if(vertex==seed.Start){
      if(region.Edges.Count>=1&&PolygonFillGeometry.ValidFillContour(region.Boundary)){
       if(sliced){region.Edges=parts;region.Opening=null;}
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
