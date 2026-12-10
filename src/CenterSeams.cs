using System.Collections.Generic;using Colossal.Mathematics;using Game.Net;using Unity.Entities;using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
static string SeamCurveText(Bezier4x3 c)=>$"a={c.a} b={c.b} c={c.c} d={c.d}";
void TraceCenterSeam(bool inspect,string text){
 if(inspect)captureText?.AppendLine("CENTER_SEAM "+text);
 else TestTrace.Event("CENTER_SEAM",text);
}
void TraceCenterSections(Entity node,Entity lane,List<Bezier4x3> sections,bool inspect){
 if(!inspect&&!TestTrace.Active)return;
 for(int i=0;i<sections.Count;i++){
  var c=sections[i];var chord=c.d-c.a;
  TraceCenterSeam(inspect,$"section node={node} lane={lane} part={i}/{sections.Count} {SeamCurveText(c)} chordLength={math.length(chord)} forwardStart={math.dot(math.normalizesafe(chord),Geometry.Tangent(c,0))} forwardEnd={math.dot(math.normalizesafe(chord),Geometry.Tangent(c,1))}");
 }
}
int CenterSeamChoice(Entity road,float3 point,List<CenterPath> paths=null){
if(!EntityManager.HasComponent<CenterChoice>(road))return 0;var choice=EntityManager.GetComponentData<CenterChoice>(road);if(!CenterDivided(road))return HasOpposingTraffic(road)?choice.Left:0;
float best=float.MaxValue;int code=0;foreach(var path in paths??CenterPaths(road,Lanes(road),EdgeStyle.YellowDouble)){
var arc=new Geometry.Arc(path.Curve);float d=math.distancesq(point,Geometry.Position(path.Curve,arc.Nearest(point)));if(d<best){best=d;code=CenterCode(road,path);}}
return code;
}
static float CenterSeamDistance(List<CenterPath> paths,float3 point){float best=float.MaxValue;foreach(var path in paths){best=math.min(best,math.min(math.distancesq(point,path.Curve.a),math.distancesq(point,path.Curve.d)));}return best;}
void PaintApproachCenters(Entity node,Record record,HashSet<Entity> roads,bool inspect,JunctionObstacleIndex traffic,List<Entity> continuous=null){
 var anchors=new List<CenterEndpoint>();var continuousAnchors=new List<CenterEndpoint>();
 foreach(var road in roads){
  var list=CenterEndpoints(road,node);
  if(continuous!=null&&continuous.Contains(road))continuousAnchors.AddRange(list);
  else anchors.AddRange(list);
 }
 foreach(var lane in Lanes(node)){
  if(!EntityManager.HasComponent<Game.Net.SecondaryLane>(lane)||EntityManager.HasComponent<CarLane>(lane)||!UTurnPolicy.CenterLine(assets.Name(Prefab(lane))))continue;
  var curve=CurveOf(lane);
  if(continuousAnchors.Count>0&&(ApproachCenterCode(continuousAnchors,curve.a,Geometry.Tangent(curve,0))!=0||
      ApproachCenterCode(continuousAnchors,curve.d,-Geometry.Tangent(curve,1))!=0)){
   if(!inspect)Hide(lane,record);
   continue;
  }
  var a=ApproachCenterCode(anchors,curve.a,Geometry.Tangent(curve,0));
  var b=ApproachCenterCode(anchors,curve.d,-Geometry.Tangent(curve,1));
  if(a==0&&b==0)continue;
  var first=(EdgeStyle)(MarkingPolicy.InheritCenter(a,b)-1);
  var second=(EdgeStyle)(MarkingPolicy.InheritCenter(b,a)-1);
  if((first!=EdgeStyle.None&&assets.Get(CenterLinePolicy.Asset((int)first))==Entity.Null)||(second!=EdgeStyle.None&&assets.Get(CenterLinePolicy.Asset((int)second))==Entity.Null))continue;
  int before=inspect?0:record.Paint.Count;
  PaintCenterChain(node,record,new List<Bezier4x3>{curve},first,second,inspect,traffic,nativeMarking:curve);
  if(!inspect&&(record.Paint.Count>before||(first==EdgeStyle.None&&second==EdgeStyle.None)))Hide(lane,record);
 }
}
static int ApproachCenterCode(List<CenterEndpoint> anchors,float3 point,float3 direction){
 float best=16f;int code=0;
 foreach(var anchor in anchors){
  float distance=math.distancesq(point,anchor.Point);
  if(distance>=best||math.dot(anchor.Into,direction)<.7f)continue;
  best=distance;code=anchor.Code;
 }
 return code;
}
void JoinCenterSeam(Entity node,Record record,List<Entity> roads,bool inspect,JunctionObstacleIndex traffic,bool throughSeam){
var native=new List<Entity>();foreach(var lane in Lanes(node))if(EntityManager.HasComponent<Game.Net.SecondaryLane>(lane)&&!EntityManager.HasComponent<CarLane>(lane)&&UTurnPolicy.CenterLine(assets.Name(Prefab(lane))))native.Add(lane);
TraceCenterSeam(inspect,$"context node={node} roads={roads[0]},{roads[1]} nativeCount={native.Count}");
if(native.Count==0){JoinMissingCenterSeam(node,record,roads,inspect,traffic,throughLaneSupport:throughSeam);return;}
var endpoints=new[]{CenterEndpoints(roads[0],node),CenterEndpoints(roads[1],node)};
bool canUseNativeSurface=throughSeam&&!CenterDivided(roads[0])&&!CenterDivided(roads[1]);
var painted=new List<Bezier4x3>();
var paths=new[]{CenterPaths(roads[0],Lanes(roads[0]),EdgeStyle.YellowDouble),CenterPaths(roads[1],Lanes(roads[1]),EdgeStyle.YellowDouble)};
foreach(var lane in native){var source=CurveOf(lane);var curve=source;bool duplicate=false;foreach(var done in painted)if(Geometry.SameCurve(curve,done)||Geometry.SameCurve(Geometry.Reverse(curve),done)){duplicate=true;break;}
if(duplicate){if(!inspect)Hide(lane,record);continue;}
int first=CenterSeamDistance(paths[0],curve.a)<=CenterSeamDistance(paths[1],curve.a)?0:1;
int start=CenterSeamChoice(roads[first],curve.a,paths[first]),end=CenterSeamChoice(roads[1-first],curve.d,paths[1-first]);if(start==0&&end==0)continue;
int a=MarkingPolicy.InheritCenter(start,end),b=MarkingPolicy.InheritCenter(end,start);
List<Bezier4x3> sections=null;
Bezier4x3? surfaceProof=null;
var styles=new[]{(EdgeStyle)(a-1),(EdgeStyle)(b-1)};bool valid=true;foreach(var style in styles)if(style!=EdgeStyle.None){var asset=assets.Get(CenterLinePolicy.Asset((int)style));if(asset==Entity.Null||!EntityManager.HasComponent<Game.Prefabs.NetLaneGeometryData>(asset))valid=false;}if(!valid)continue;
{
 var from=ClosestCenterEndpoint(endpoints[first],curve.a);var to=ClosestCenterEndpoint(endpoints[1-first],curve.d);
 if(from==null||to==null){sections=new List<Bezier4x3>{source};} else {
 TraceCenterSeam(inspect,$"selected node={node} lane={lane} firstRoad={roads[first]} secondRoad={roads[1-first]} from={from.Point} into={from.Into} to={to.Point} away={-to.Into} source={SeamCurveText(source)}");
 if(math.distance(from.Point,to.Point)<.05f){if(!inspect)Hide(lane,record);continue;}
 if(EdgeJoinPolicy.NativeOffset(source,from.Point,from.Into,to.Point,-to.Into,out var core,out _))
  sections=EdgeJoinPolicy.NativeParts(core,from.Point,from.Into,to.Point,-to.Into);
 else if(EdgeJoinPolicy.TryCurve(from.Point,from.Into,to.Point,-to.Into,out var adjusted))sections=new List<Bezier4x3>{adjusted};
 else continue;
 if(canUseNativeSurface&&math.isfinite(JunctionSeamPolicy.NativeCenterScore(source,from.Point,from.Into,to.Point,-to.Into)))surfaceProof=source;
}}
TraceCenterSections(node,lane,sections,inspect);
PaintCenterChain(node,record,sections,styles[0],styles[1],inspect,traffic,surfaceProof);
painted.Add(source);if(!inspect)Hide(lane,record);
}
}
bool PaintCenterChain(Entity node,Record record,List<Bezier4x3> sections,EdgeStyle first,EdgeStyle second,bool inspect,JunctionObstacleIndex traffic=null,Bezier4x3? nativeMarking=null){
 if((first==EdgeStyle.None||first==EdgeStyle.Original)&&(second==EdgeStyle.None||second==EdgeStyle.Original))return first==EdgeStyle.None&&second==EdgeStyle.None;
 bool painted=false;
 List<RoadRibbon> ribbons=null,proof=null;
 List<Entity> crossings=null;
 foreach(var part in CenterChainGeometry.Parts(sections,first==second)){
  var style=part.Second?second:first;
  if(style==EdgeStyle.None||style==EdgeStyle.Original)continue;
  var prefab=assets.Get(CenterLinePolicy.Asset((int)style));if(prefab==Entity.Null)continue;
  if(ribbons==null){ribbons=ConnectedRibbons(node,true);crossings=NearbyCrossings(node);}
  float half=CenterLinePolicy.HalfWidth((int)style);
  var roadParts=RoadOnlyEdge(node,style,part.Curve,ribbons,paintHalf:half,unionSurface:true);
  bool usedProof=false;
  if(nativeMarking.HasValue){
   bool complete=false;
   foreach(var roadPart in roadParts)if(Geometry.SameCurve(part.Curve,roadPart)){complete=true;break;}
   if(!complete){
    if(proof==null){
     var native=nativeMarking.Value;
     proof=new List<RoadRibbon>(ribbons){
      new RoadRibbon(Geometry.Offset(native,.4f),Geometry.Offset(native,-.4f))
     };
    }
    // Native markings or verified through lanes prove the center strip
    // only when the tessellated road surfaces did not already cover it.
    roadParts=RoadOnlyEdge(node,style,part.Curve,proof,paintHalf:half,unionSurface:true);
    usedProof=true;
   }
  }
  float surfaceLength=0,crosswalkLength=0,trafficLength=0;
  foreach(var safe in roadParts){
   if(inspect)surfaceLength+=new Geometry.Arc(safe).Length;
   foreach(var clear in ClearPaint(safe,crossings,S.PaintClearance)){
    if(inspect)crosswalkLength+=new Geometry.Arc(clear).Length;
    foreach(var allowed in traffic==null?new[]{clear}:traffic.Clip(clear,half,half*2+.05f)){
     painted=true;
     if(inspect){trafficLength+=new Geometry.Arc(allowed).Length;CaptureCurve("CENTER_JOIN_ACCEPTED",allowed);}
     else PaintLane(node,record,prefab,allowed);
    }
   }
  }
  if(inspect)TraceCenterSeam(true,$"mask node={node} requested={new Geometry.Arc(part.Curve).Length:F3} surface={surfaceLength:F3} afterCrosswalks={crosswalkLength:F3} afterTraffic={trafficLength:F3} surfaceProof={usedProof}");
 }
 return painted;
}
sealed class CenterEndpoint {internal float3 Point,Into;internal int Code;}
static CenterEndpoint ClosestCenterEndpoint(List<CenterEndpoint> endpoints,float3 point){CenterEndpoint best=null;float distance=float.MaxValue;foreach(var e in endpoints){float d=math.distancesq(point,e.Point);if(d<distance){best=e;distance=d;}}return best;}
List<CenterEndpoint> CenterEndpoints(Entity road,Entity node){
 var result=new List<CenterEndpoint>();var position=EntityManager.GetComponentData<Node>(node).m_Position;
 var lanes=Lanes(road);
 // A native center line can be split into multiple curves at the edge midpoint.
 // Collect one node-facing anchor per connected chain, not one per fragment.
 var paths=StyledCenterPaths(road,lanes);
 var groups=CenterPathGroups(paths);
 foreach(var group in groups){
  CenterEndpoint chainBest=null;float chainDistance=float.MaxValue;
  foreach(int index in group){var path=paths[index];
  var style=path.Code>1?(EdgeStyle)(path.Code-1):EdgeStyle.YellowSolid;
  CenterEndpoint best=null;float distance=float.MaxValue;
  foreach(var curve in CenterVisible(road,path,style,lanes)){
   bool end=math.distancesq(curve.d,position)<math.distancesq(curve.a,position);var point=end?curve.d:curve.a;
   float d=math.distancesq(point,position);if(d>=distance)continue;distance=d;
   best=new CenterEndpoint{Point=point,Into=Geometry.Tangent(curve,end?1:0)*(end?1:-1),Code=path.Code};
  }
  // A pedestrian seam still has a native center connection when the adjacent
  // short segment is entirely clipped by its crossing. The chain is masked below.
  if(best==null&&PedestrianRoadSeam(node)){
   var curve=path.Curve;bool end=math.distancesq(curve.d,position)<math.distancesq(curve.a,position);
   best=new CenterEndpoint{Point=end?curve.d:curve.a,Into=Geometry.Tangent(curve,end?1:0)*(end?1:-1),Code=path.Code};
  }
  if(best!=null){float d=math.distancesq(best.Point,position);if(d<chainDistance){chainDistance=d;chainBest=best;}}
  }
  if(chainBest!=null&&!result.Exists(e=>math.distance(e.Point,chainBest.Point)<.02f))result.Add(chainBest);
 }
 return result;
}
static List<List<int>> CenterPathGroups(List<CenterPath> paths){
 var groups=new List<List<int>>();var visited=new bool[paths.Count];
 for(int seed=0;seed<paths.Count;seed++){
  if(visited[seed])continue;var group=new List<int>{seed};visited[seed]=true;
  for(int at=0;at<group.Count;at++)for(int next=0;next<paths.Count;next++){
   if(visited[next])continue;
   var a=paths[group[at]].Curve;var b=paths[next].Curve;
   bool joined=false;
   for(int x=0;x<2&&!joined;x++)for(int y=0;y<2&&!joined;y++){
    var p=x==0?a.a:a.d;var q=y==0?b.a:b.d;
    // Close endpoints with a continuous tangent form one chain. Separate
    // median sides and branches remain independent even near a taper.
    joined=math.distancesq(p,q)<.0025f&&math.abs(math.dot(
     math.normalizesafe(Geometry.Tangent(a,x)),math.normalizesafe(Geometry.Tangent(b,y))))>.95f;
   }
   if(joined){visited[next]=true;group.Add(next);}
  }
  groups.Add(group);
 }
 return groups;
}
bool NativeMainlineMarking(Entity node,CenterEndpoint first,CenterEndpoint last,out Bezier4x3 result){
 result=default;float best=float.PositiveInfinity;
 foreach(var lane in Lanes(node)){
  if(!EntityManager.HasComponent<Game.Net.SecondaryLane>(lane)||EntityManager.HasComponent<CarLane>(lane)||
     !UTurnPolicy.CenterLine(assets.Name(Prefab(lane)))||IsCrosswalk(lane))continue;
  var curve=CurveOf(lane);
  if(math.distancesq(curve.d,first.Point)<math.distancesq(curve.a,first.Point))curve=Geometry.Reverse(curve);
  float score=JunctionSeamPolicy.NativeCenterScore(curve,first.Point,first.Into,last.Point,-last.Into);
  if(score>=best||!math.isfinite(score))continue;
  best=score;result=curve;
 }
 return math.isfinite(best);
}
bool ThroughCenterSupported(Entity node,Entity first,Entity second,Bezier4x3 guide){
 var forward=new List<(Geometry.Arc,float2)>();var reverse=new List<(Geometry.Arc,float2)>();
 foreach(var lane in Lanes(node)){
  if(!JunctionCar(lane)||!EntityManager.HasComponent<Lane>(lane))continue;
  var flags=EntityManager.GetComponentData<CarLane>(lane).m_Flags;
  if((flags&(CarLaneFlags.Unsafe|CarLaneFlags.UTurnLeft|CarLaneFlags.UTurnRight|CarLaneFlags.SideConnection))!=0)continue;
  var link=EntityManager.GetComponentData<Lane>(lane);
  int a=link.m_StartNode.GetOwnerIndex(),b=link.m_EndNode.GetOwnerIndex();
  if(a==first.Index&&b==second.Index)forward.Add((new Geometry.Arc(CurveOf(lane)),DrivewayWidths(lane)));
  if(a==second.Index&&b==first.Index)reverse.Add((new Geometry.Arc(CurveOf(lane)),DrivewayWidths(lane)));
 }
 return JunctionSeamPolicy.BetweenThroughLanes(guide,forward,reverse);
}
bool JoinMissingCenterSeam(Entity node,Record record,List<Entity> roads,bool inspect,JunctionObstacleIndex traffic=null,bool useNativeMarking=false,bool throughLaneSupport=false){
 if(!EntityManager.HasComponent<CenterChoice>(roads[0])&&!EntityManager.HasComponent<CenterChoice>(roads[1]))return false;
 var first=CenterEndpoints(roads[0],node);var second=CenterEndpoints(roads[1],node);var firstRoad=roads[0];var secondRoad=roads[1];
 // Both branches of a terminating median must reach the single undivided center.
 if(first.Count<second.Count){var swap=first;first=second;second=swap;firstRoad=roads[1];secondRoad=roads[0];}
 // Compare lateral order in a common travel direction, not world distance.
 // On the outgoing road Into points back towards this node, so reverse it.
 bool orderedPair=first.Count==2&&second.Count==2;
 if(orderedPair){
  var leftA=Geometry.Left(math.normalizesafe(first[0].Into+first[1].Into));
  var leftB=Geometry.Left(math.normalizesafe(-second[0].Into-second[1].Into));
  first.Sort((a,b)=>math.dot(a.Point-b.Point,leftA).CompareTo(0f));
  second.Sort((a,b)=>math.dot(a.Point-b.Point,leftB).CompareTo(0f));
  TraceCenterSeam(inspect,$"pairing node={node} mode=lateral-order firstRoad={firstRoad} secondRoad={secondRoad} leftA={leftA} leftB={leftB}");
 }
 bool painted=false;
 var used=new HashSet<CenterEndpoint>();
 foreach(var a in first){
  CenterEndpoint best=null;Bezier4x3 seam=default;Bezier4x3? native=null;float distance=float.MaxValue;
  foreach(var b in second){
   if(orderedPair&&second.IndexOf(b)!=first.IndexOf(a))continue;
   if(second.Count>1&&used.Contains(b))continue;
   // Two-road corners may turn sharply; the fitted curve still passes road/sidewalk masks.
   if(math.distancesq(a.Point,b.Point)>=distance)continue;
   Bezier4x3 candidate=default;
   bool hasMarking=useNativeMarking&&NativeMainlineMarking(node,a,b,out candidate);
   if(!hasMarking&&!NativeEdgeJoin(node,firstRoad,secondRoad,a.Point,a.Into,b.Point,-b.Into,out candidate)&&
      !EdgeJoinPolicy.TryCurve(a.Point,a.Into,b.Point,-b.Into,out candidate))continue;
   best=b;seam=candidate;native=hasMarking?(Bezier4x3?)candidate:null;distance=math.distancesq(a.Point,b.Point);
  }
  if(best==null)continue;used.Add(best);int x=a.Code,y=best.Code;if(x==0&&y==0)continue;
  int ca=MarkingPolicy.InheritCenter(x,y),cb=MarkingPolicy.InheritCenter(y,x);
  var chain=EdgeJoinPolicy.NativeParts(seam,a.Point,a.Into,best.Point,-best.Into);
  Bezier4x3? support=native;
  if(!support.HasValue&&throughLaneSupport&&!CenterDivided(firstRoad)&&!CenterDivided(secondRoad)&&ThroughCenterSupported(node,firstRoad,secondRoad,seam))support=seam;
  TraceCenterSeam(inspect,$"{(native.HasValue?"native-mainline":support.HasValue?"through-lane-support":"fallback")} node={node} firstRoad={firstRoad} secondRoad={secondRoad} from={a.Point} into={a.Into} to={best.Point} away={-best.Into}");
  TraceCenterSections(node,Entity.Null,chain,inspect);
  painted|=PaintCenterChain(node,record,chain,(EdgeStyle)(ca-1),(EdgeStyle)(cb-1),inspect,traffic,support);
 }
 return painted;
}
}}
