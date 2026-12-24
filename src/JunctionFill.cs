using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {public partial class StyleSystem {
 readonly List<FillRegion> junctionFillPreview=new List<FillRegion>();
 List<FillEdge> junctionFillSources;
 bool junctionFillSearched;
 void AddJunctionFillRegions(Entity owner){
  bool isNode=SafeNode(owner);
  if(isNode){
   var links=EntityManager.GetBuffer<ConnectedEdge>(owner,true);
   if(links.Length<2||links.Length>8)return;
  }else if(!LineRoad(owner)||InvisibleStyleEdge(owner))return;
  var lanes=new List<JunctionFillGeometry.Lane>();
  foreach(var lane in Lanes(owner)){
   if(!EntityManager.HasComponent<CarLane>(lane)||EntityManager.HasComponent<MasterLane>(lane))continue;
   var flags=EntityManager.GetComponentData<CarLane>(lane).m_Flags;
   if((flags&CarLaneFlags.Forbidden)!=0)continue;
   float width=Width(lane);
   if(!(width>.2f&&width<=16)||lanes.Count>=32)return;
   lanes.Add(new JunctionFillGeometry.Lane(CurveOf(lane),width));
  }
  var paint=new List<Bezier4x3>();
  if(isNode)foreach(var e in junctionFillSources)
   if(e.Owner==owner&&e.Fill==0&&!e.ManualBoundary)paint.Add(e.Curve);
  var pairs=new List<(Bezier4x3 X,Bezier4x3 Y,bool Painted,float? Angle)>();
  float limit=FillOpeningLimit(FillRange);
  if(isNode)AddMedianFill(owner,lanes,EntityManager.GetBuffer<ConnectedEdge>(owner,true).Length,limit);
  for(int i=0;i<lanes.Count;i++)for(int j=i+1;j<lanes.Count;j++)
   if(JunctionFillGeometry.Orient(lanes[i],lanes[j],128,out var x,out var y)){
    if(pairs.Count>=24)return;
    bool matched=JunctionFillGeometry.MatchPaint(x,y,lanes[i].Width,lanes[j].Width,paint,out var a,out var b);
    if(matched?math.distance(a.d.xz,b.d.xz)<=limit:JunctionFillGeometry.Orient(lanes[i],lanes[j],limit,out _,out _))
     pairs.Add((a,b,matched,JunctionFillGeometry.ForkRotation(lanes[i].Curve,lanes[j].Curve)));
   }
  if(pairs.Count==0)return;
  var origin=isNode?EntityManager.GetComponentData<Node>(owner).m_Position:Geometry.Position(CurveOf(owner),.5f);
  var decks=new List<SidewalkFootprint>();CollectPlacementSurface(owner,decks,true);
  int triangles=0;foreach(var deck in decks)triangles+=deck.JunctionTriangleCount;
  bool meshAvailable=triangles>0&&triangles<=8192;
  // Some highway nodes hide the inner edge paint and only expose lane
  // dividers. Only infer their centre on a single-flow three-arm junction.
  bool aligned=isNode&&paint.Count>=2&&lanes.TrueForAll(l=>
   math.dot(Geometry.Tangent(l.Curve,0),Geometry.Tangent(lanes[0].Curve,0))>.75f&&
   math.dot(Geometry.Tangent(l.Curve,1),Geometry.Tangent(lanes[0].Curve,1))>.75f)
   &&EntityManager.GetBuffer<ConnectedEdge>(owner,true).Length==3;
  bool useCore=(aligned||pairs.Exists(p=>p.Painted))&&!RoundaboutNode(owner);
  var mask=new JunctionFillGeometry(origin);
  bool useRibbons=false;
  if(useCore){
   var links=EntityManager.GetBuffer<ConnectedEdge>(owner,true);
   foreach(var link in links)if(!IsRoad(link.m_Edge)||InvisibleStyleEdge(link.m_Edge))useCore=false;
   if(useCore){
    var ribbons=EdgeRoadRibbons(owner);
    var arms=new List<(Bezier4x3,Bezier4x3)>();
    if(ribbons.Count==links.Length*2)for(int i=0;i<ribbons.Count;i+=2)arms.Add((ribbons[i].Right,ribbons[i+1].Left));
    useCore=mask.AddCore(arms);
    // A one-way fork has no crossing or central island. Match the diagnostic
    // replay even if the native template lacks road flags or is clipped.
    if(useCore&&aligned){
     foreach(var ribbon in ribbons)mask.Ribbon(ribbon.Left,ribbon.Right);
     useRibbons=true;
    }
   }
  }
  if(!useRibbons&&!meshAvailable)return;
  var standard=useCore&&!aligned&&pairs.Exists(p=>!p.Painted)?new JunctionFillGeometry(origin):mask;
  void Prepare(JunctionFillGeometry mask){
   if(!useRibbons)foreach(var deck in decks)deck.VisitTriangles(mask.Triangle);
   mask.MergeDeck();
   foreach(var edge in junctionFillSources)
    if(edge.Fill==0&&!edge.ManualBoundary)mask.Marking(edge.Curve);
   foreach(var lane in lanes)mask.Occupied(lane);
  }
  Prepare(mask);if(standard!=mask)Prepare(standard);
  int before=junctionFillPreview.Count;
  foreach(var pair in pairs){
   var active=pair.Painted?mask:standard;
   var boundary=active.Region(pair.X,pair.Y);
   if(boundary==null)continue;
   var region=new FillRegion{Origin=origin,Boundary=boundary,JunctionRevision=toolRevision,ForkAngle=pair.Angle};
   var points=new List<float3>(boundary.Count);
   for(int vertex=0;vertex<boundary.Count;vertex++){
    var local=boundary[vertex];
    var p=origin+new float3(local.x,0,local.y);
    var axis=(pair.X.d+pair.Y.d-pair.X.a-pair.Y.a)*.5f;
    float t=math.saturate(math.dot((p-(pair.X.a+pair.Y.a)*.5f).xz,axis.xz)/math.max(.01f,math.lengthsq(axis.xz)));
    p.y=math.lerp(Geometry.Position(pair.X,t).y,Geometry.Position(pair.Y,t).y,.5f);
    float best=.85f;bool found=false;float height=p.y;
    foreach(var deck in decks)if(deck.TryHeight(p,out float h,best)){height=h;best=math.abs(h-p.y);found=true;}
    if(!found){
     // Millimetre clipping can round an exact mesh-edge vertex just outside
     // its triangle. Probe toward the adjacent edges only to recover its Y.
     var prev=boundary[(vertex+boundary.Count-1)%boundary.Count];
     var next=boundary[(vertex+1)%boundary.Count];
     var inset=math.normalizesafe(math.normalizesafe(prev-local)+math.normalizesafe(next-local))*.015f;
     var probe=p+new float3(inset.x,0,inset.y);
     foreach(var deck in decks)if(deck.TryHeight(probe,out float h,best)){height=h;best=math.abs(h-p.y);found=true;}
    }
    // Only a verified inner seam loop can use the grade of the paired curves.
    if(!found&&!useRibbons&&!active.InCore(local))break;
    p.y=height;points.Add(p);
   }
   if(points.Count!=boundary.Count)continue;
   region.Origin.y=points[0].y;
   for(int i=0;i<points.Count;i++){
    var side=Geometry.Line(points[i],points[(i+1)%points.Count]);
    region.Sides.Add(side);region.Edges.Add(new FillEdge{Owner=owner,Index=-1,ManualBoundary=true,Spacing=LineFillSpacing,Curve=side});
   }
   region.ChevronTip=PolygonFillGeometry.HasChevronTip(boundary);
   junctionFillPreview.Add(region);
  }
  TestTrace.Event("FILL_JUNCTION",$"owner={owner} lanes={lanes.Count} paint={paint.Count} pairs={pairs.Count} mesh={triangles} ribbons={useRibbons} core={useCore} regions={junctionFillPreview.Count-before}");
 }
}}
