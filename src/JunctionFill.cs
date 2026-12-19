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
  var pairs=new List<(Bezier4x3 X,Bezier4x3 Y)>();
  for(int i=0;i<lanes.Count;i++)for(int j=i+1;j<lanes.Count;j++)
   if(JunctionFillGeometry.Orient(lanes[i],lanes[j],FillOpeningLimit(FillRange),out var x,out var y)){
    if(pairs.Count>=24)return;
    pairs.Add((x,y));
   }
  if(pairs.Count==0)return;
  var origin=isNode?EntityManager.GetComponentData<Node>(owner).m_Position:Geometry.Position(CurveOf(owner),.5f);
  var decks=new List<SidewalkFootprint>();CollectPlacementSurface(owner,decks,true);
  int triangles=0;foreach(var deck in decks)triangles+=deck.JunctionTriangleCount;
  if(triangles==0||triangles>8192)return;
  var mask=new JunctionFillGeometry(origin);
  foreach(var deck in decks)deck.VisitTriangles(mask.Triangle);
  mask.MergeDeck();
  foreach(var edge in junctionFillSources)
   if(edge.Fill==0&&!edge.ManualBoundary)mask.Marking(edge.Curve);
  foreach(var lane in lanes)mask.Occupied(lane);
  foreach(var pair in pairs){
   var boundary=mask.Region(pair.X,pair.Y);
   if(boundary==null)continue;
   var region=new FillRegion{Origin=origin,Boundary=boundary,JunctionRevision=toolRevision};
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
    if(!found)break;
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
 }
}}
