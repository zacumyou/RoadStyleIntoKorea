using System.Collections.Generic;using Colossal.Mathematics;using Game.Net;using Unity.Entities;using Unity.Mathematics;
namespace RoadStyleIntoKorea { public partial class StyleSystem {
void JoinCenterEnds(Entity node,Record record,bool inspect=false){using(TestTrace.Measure("Analysis.JoinCenterEnds")){
 if(!SafeNode(node))return;
 var attached=new HashSet<Entity>();
 foreach(var e in EntityManager.GetBuffer<ConnectedEdge>(node,true))if(IsRoad(e.m_Edge))attached.Add(e.m_Edge);
 var roads=new List<Entity>(attached);
 if(!roads.Exists(road=>EntityManager.HasComponent<CenterChoice>(road)))return;
 var lanes=Lanes(node);
 var pair=JunctionMainline(node,roads,lanes,out bool normalRamp,centerOnly:true);
 var split=pair==null?SplitCarriageway(node,roads,lanes):null;
 if(split!=null){
  JoinSplitCenters(node,record,roads,lanes,split,inspect);
  return;
 }
 if(JunctionSeamPolicy.GuideInterior(roads.Count,normalRamp,RoundaboutNode(node),HasAutoGuideCleanup(node))){
  TraceCenterSeam(inspect,$"skip node={node} reason=auto-guide-interior");
  return;
 }
 bool throughSeam=ContinuousCenterSeam(node,roads,lanes)&&!RoundaboutNode(node);
 var traffic=JunctionTraffic(node,lanes,roads,inspect,normalRamp,throughSeam,centerOnly:roads.Count>=2&&!RoundaboutNode(node));
 if(roads.Count==2){JoinCenterSeam(node,record,roads,inspect,traffic,throughSeam);return;}
 if(pair!=null&&JoinMissingCenterSeam(node,record,pair,inspect,traffic,useNativeMarking:true,throughLaneSupport:true)){
  TraceCenterSeam(inspect,$"through node={node} roads={pair[0]},{pair[1]} oneWayBranches={normalRamp}");
  PaintApproachCenters(node,record,attached,inspect,traffic,pair);
  return;
 }
 PaintApproachCenters(node,record,attached,inspect,traffic);
 if(roads.Count==1)JoinDeadEnd(node,record,roads[0],true,inspect,traffic);
}}
void JoinSplitCenters(Entity node,Record record,List<Entity> roads,List<Entity> lanes,SplitCarriagewayPolicy split,bool inspect){
 var trunk=roads.Find(r=>r.Index==split.Trunk);
 if(!EntityManager.HasComponent<CenterChoice>(trunk))return;
 var centers=CenterEndpoints(trunk,node);
 if(centers.Count==0)return;
 var native=new List<Bezier4x3>();
 foreach(var lane in lanes)if(EntityManager.HasComponent<Curve>(lane)&&IsNativeEdgeLine(assets.Name(Prefab(lane))))native.Add(CurveOf(lane));
 var traffic=JunctionTraffic(node,lanes,roads,inspect,normalRamp:true,centerOnly:true);
 void Connect(int branch,Bezier4x3 inner){
  var center=ClosestCenterEndpoint(centers,inner.a);
  if(center==null||center.Code<=0)return;
  var road=roads.Find(r=>r.Index==branch);
  var roadLanes=Lanes(road);var paths=new List<EdgeBoundary>();
  Edges(road,record,roadLanes,null,paths);
  float best=36;Bezier4x3 join=default;
  foreach(var path in VisibleJoinBoundaries(road,paths,roadLanes)){
   var c=path.Curve;
   if(math.distancesq(inner.d,c.d)<math.distancesq(inner.d,c.a))c=Geometry.Reverse(c);
   float distance=math.distancesq(inner.d,c.a);
   if(distance>=best||!SplitCarriagewayPolicy.Fit(native,center.Point,center.Into,c.a,Geometry.Tangent(c,0),out var fit))continue;
   best=distance;join=SplitCarriagewayPolicy.BranchProfile(fit,inner);
  }
  if(best>=36)return;
  var style=(EdgeStyle)(center.Code-1);
  bool painted=PaintCenterChain(node,record,new List<Bezier4x3>{join},style,style,inspect,traffic,nativeMarking:join);
  TraceCenterSeam(inspect,$"split node={node} trunk={trunk} branch={road} painted={painted}");
 }
 Connect(split.Inbound,split.In);Connect(split.Outbound,split.Out);
}
void JoinDeadEnd(Entity node,Record record,Entity road,bool central,bool inspect,JunctionObstacleIndex traffic=null){
if(central&&(!CenterDivided(road)||!EntityManager.HasComponent<CenterChoice>(road)))return;
var centerChoice=EntityManager.HasComponent<CenterChoice>(road)?EntityManager.GetComponentData<CenterChoice>(road):default;
var edgeChoice=EntityManager.HasComponent<EdgeChoice>(road)?EntityManager.GetComponentData<EdgeChoice>(road):default;
var roadArc=new Geometry.Arc(CurveOf(road));var ribbons=EdgeRoadRibbons(node);
foreach(var lane in Lanes(node)){
if(!EntityManager.HasComponent<CarLane>(lane)||EntityManager.HasComponent<MasterLane>(lane))continue;
var flags=EntityManager.GetComponentData<CarLane>(lane).m_Flags;
if((flags&CarLaneFlags.UTurnLeft)==0||(flags&(central?CarLaneFlags.LeftLimit:CarLaneFlags.RightLimit))==0)continue;
var source=CurveOf(lane);float st=roadArc.Nearest(source.a),et=roadArc.Nearest(source.d);
bool startLeft=math.dot(source.a-Geometry.Position(roadArc.Curve,st),Geometry.Left(Geometry.Tangent(roadArc.Curve,st)))>=0;
bool endLeft=math.dot(source.d-Geometry.Position(roadArc.Curve,et),Geometry.Left(Geometry.Tangent(roadArc.Curve,et)))>=0;
for(int side=0;side<2;side++){
bool left=side==0?startLeft:endLeft;int code=central?CenterSeamChoice(road,side==0?source.a:source.d):(left?edgeChoice.Left:edgeChoice.Right);
var style=code==0?(central||!active?EdgeStyle.Original:S.DefaultEdge):(EdgeStyle)(code-1);if(style==EdgeStyle.None||style==EdgeStyle.Original)continue;
float half=central?CenterLinePolicy.HalfWidth((int)style):EdgePaintHalfWidth(style);float offset=central?math.max(0,Width(lane)*.5f-half-.05f):-EdgeTaperPolicy.OutsideOffset(Width(lane),half,S.EdgeLaneGap);
System.Func<float3,bool> fits=p=>{foreach(var ribbon in ribbons)if(ribbon.ContainsPaint(p,half+.08f))return true;return false;};
var sections=TurnBoundaryPolicy.Offset(source,offset,central?null:fits);
if(!central)JoinDeadEndEdgeGap(node,record,road,style,left,side==0?sections[0]:Geometry.Reverse(sections[7]),inspect,traffic);
for(int i=side*4;i<(side+1)*4;i++){
foreach(var safe in RoadOnlyEdge(node,style,sections[i],ribbons,paintHalf:half))foreach(var clear in BoundaryPaint(node,safe,S.PaintClearance))foreach(var allowed in traffic==null?new[]{clear}:traffic.Clip(clear,half,central?half*2+.05f:0)){
if(inspect){continue;}
int before=record.Paint.Count;if(central)PaintLane(node,record,assets.Get(CenterLinePolicy.Asset((int)style)),allowed);else PaintLane(node,record,assets.Get(AssetCatalog.Edge(style)),allowed);if(!central)for(int j=before;j<record.Paint.Count;j++)record.EdgeJoins.Add(record.Paint[j]);
}
}
}
}
}
void JoinDeadEndEdgeGap(Entity node,Record record,Entity road,EdgeStyle style,bool left,Bezier4x3 turn,bool inspect,JunctionObstacleIndex traffic){
 var lanes=Lanes(road);var paths=new List<EdgeBoundary>();Edges(road,record,lanes,null,paths);
 var crossings=Crossings(road,lanes);var context=new EdgeClearanceContext{Owner=road,Ribbons=EdgeRoadRibbons(road)};
 float best=64;Bezier4x3 join=default;bool found=false;
 foreach(var path in paths){
  if(path.Left!=left||path.Style!=style)continue;
  foreach(var visible in EdgePaintParts(road,style,path.Curve,crossings,context)){
   bool end=math.distancesq(visible.d,turn.a)<math.distancesq(visible.a,turn.a);var point=end?visible.d:visible.a;
   float distance=math.distancesq(point,turn.a);if(distance>=best||distance<.0009f)continue;
   var into=Geometry.Tangent(visible,end?1:0)*(end?1:-1);
   if(!EdgeJoinPolicy.TryCurve(point,into,turn.a,Geometry.Tangent(turn,0),out var candidate))continue;
   best=distance;join=candidate;found=true;
  }
 }
 if(found){
  // The bridge straddles the edge/node boundary. A node-only footprint rejects
  // the straight half of a valid join before it can become rendered paint.
  var surfaces=new List<RoadRibbon>(EdgeRoadRibbons(node));surfaces.AddRange(EdgeRoadRibbons(road));
PaintJoin(node,record,style,join,ribbons:surfaces,inspect:inspect,traffic:traffic);
 }
}
}}
