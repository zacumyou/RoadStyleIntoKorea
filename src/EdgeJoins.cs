using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea
{
    public partial class StyleSystem
    {
        sealed class EdgeBoundary
        {
            internal Bezier4x3 Curve;internal EdgeStyle Style;internal bool Left;internal int Boundary;
        }
        EdgeBoundary NearestBoundary(List<EdgeBoundary> paths,bool left,bool start,float3 node)
        {
            EdgeBoundary best=null;float distance=float.MaxValue;
            foreach(var path in paths)
            {
                if(path.Left!=left)continue;
                float candidate=math.distancesq(start?path.Curve.a:path.Curve.d,node);
                if(candidate<distance){distance=candidate;best=path;}
            }
            return best;
        }
        void JoinEdgeLines(Entity node,Record record,bool inspect=false)
        {foreach(var step in JoinEdgeLineSteps(node,record,inspect)){} }
        IEnumerable<int> JoinEdgeLineSteps(Entity node,Record record,bool inspect=false){
            using(var steps=JoinEdgeLinesCore(node,record,inspect).GetEnumerator())while(true){
                bool more;
                // Scope must not leak into unrelated owners while this iterator is suspended.
                using(inspect?null:BeginEdgeBundle(node,record,true))
                using(TestTrace.Measure("Analysis.JoinEdgeStep"))more=steps.MoveNext();
                if(!more)yield break;
                yield return 0;
            }
        }
        IEnumerable<int> JoinEdgeLinesCore(Entity node,Record record,bool inspect)
        {
            if(!SafeNode(node)||!EntityManager.HasComponent<Node>(node))yield break;
            var roads=new List<Entity>();
            foreach(var connection in EntityManager.GetBuffer<ConnectedEdge>(node,true))
            {
                if(!IsRoad(connection.m_Edge)){
                    bool pedestrian=PedestrianOnlyEdgeConnection(connection.m_Edge);
                    if(inspect)captureText.AppendLine($"EDGE_JOIN_CONNECTION node={node} edge={connection.m_Edge} prefab={assets.Name(Prefab(connection.m_Edge))} action={(pedestrian?"ignore-pedestrian":"block-non-road")}");
                    if(pedestrian)continue;
                    yield break;
                }
                if(!roads.Contains(connection.m_Edge))roads.Add(connection.m_Edge);
            }
            // A seam joins two road sections; never draw a shortcut through a three-way junction.
            if(inspect)captureText.AppendLine($"EDGE_JOIN_ROADS node={node} roads={roads.Count}");
            if(!roads.Exists(HasJunctionEdgeStyle))yield break;
            var nodeLanes=Lanes(node);
            JunctionMainline(node,roads,nodeLanes,out bool normalRamp);
            var traffic=JunctionTraffic(node,nodeLanes,roads,inspect,normalRamp);
            bool roundabout=RoundaboutNode(node);
            if(roads.Count>2&&!roundabout){
                var joined=new List<Geometry.Arc>();
                bool guideInterior=JunctionSeamPolicy.GuideInterior(roads.Count,normalRamp,roundabout,HasAutoGuideCleanup(node));
                foreach(var step in JoinJunctionEdges(node,record,roads,inspect,traffic,joined,guideInterior,normalRamp))yield return step;
                foreach(var step in ClipNativeNodeEdges(node,record,nodeLanes,traffic,inspect,joined,normalRamp,guideInterior,roads))yield return step;
                yield break;
            }
            foreach(var step in ClipNativeNodeEdges(node,record,nodeLanes,traffic,inspect))yield return step;
            if(roundabout){foreach(var step in RoundaboutEdgeSteps(node,record,roads,inspect,traffic))yield return step;yield break;}
            if(roads.Count==1){JoinDeadEnd(node,record,roads[0],false,inspect,traffic);yield break;}
            if(roads.Count!=2)yield break;
            var a=EntityManager.GetComponentData<Edge>(roads[0]);var b=EntityManager.GetComponentData<Edge>(roads[1]);
            bool aStart=a.m_Start==node,bStart=b.m_Start==node;
            // Test the ROAD angle. A bay taper's curb tangent is deliberately
            // diagonal even when the two road centerlines continue straight.
            var roadInto=Geometry.Tangent(CurveOf(roads[0]),aStart?0:1)*(aStart?-1:1);
            var roadAway=Geometry.Tangent(CurveOf(roads[1]),bStart?0:1)*(bStart?1:-1);
            // Native node lanes already encode the bend; no road-angle rejection here.
            var origin=EntityManager.GetComponentData<Node>(node).m_Position;
            var partsAtNode=new List<List<RoadRibbon>>{EdgeRoadRibbons(node)};foreach(var road in roads)partsAtNode.Add(EdgeRoadRibbons(road));var ribbons=JoinRibbons(node,partsAtNode,false);
            var tapers=new EdgeTaperPolicy(Geometry.Line(origin-roadInto*50,origin+roadInto*50));
            bool bay=false;
            foreach(var road in roads)foreach(var lane in Lanes(road))bay|=assets.Name(Prefab(lane)).IndexOf("Car Bay",System.StringComparison.OrdinalIgnoreCase)>=0;
            // Ordinary two-road width transitions must connect. Only bus-bay joins
            // inherit the user's widening/narrowing omission rule.
            if(bay){foreach(var ribbon in ribbons){tapers.Add(ribbon.Left);tapers.Add(ribbon.Right);}foreach(var boundary in EdgeClipBoundaries(node))tapers.Add(boundary);}
            else tapers=null;
            var aLanes=Lanes(roads[0]);var bLanes=Lanes(roads[1]);
            var aPaths=new List<EdgeBoundary>();var bPaths=new List<EdgeBoundary>();
            Edges(roads[0],record,aLanes,null,aPaths);Edges(roads[1],record,bLanes,null,bPaths);
            // Meet rendered endpoints, not untrimmed lane endpoints one metre beyond them.
            var aRaw=aPaths;var bRaw=bPaths;
            aPaths=VisibleJoinBoundaries(roads[0],aPaths,aLanes);yield return 0;
            bPaths=VisibleJoinBoundaries(roads[1],bPaths,bLanes);yield return 0;
            var usedSecond=new HashSet<int>();
            foreach(var raw in aRaw){
                bool left=raw.Left;var first=NearestBoundary(aPaths.FindAll(x=>x.Boundary==raw.Boundary),left,aStart,origin);bool rawFirst=first==null;if(first==null)first=raw;
                bool side=EdgeJoinPolicy.OtherSide(left,aStart,bStart);var position=aStart?raw.Curve.a:raw.Curve.d;
                var other=NearestBoundary(bRaw.FindAll(x=>!usedSecond.Contains(x.Boundary)),side,bStart,position);if(other==null)continue;
                var reciprocal=NearestBoundary(aRaw,left,aStart,bStart?other.Curve.a:other.Curve.d);if(reciprocal!=null&&reciprocal.Boundary!=raw.Boundary)continue;
                var second=NearestBoundary(bPaths.FindAll(x=>x.Boundary==other.Boundary),side,bStart,origin);bool rawSecond=second==null;if(second==null)second=other;usedSecond.Add(other.Boundary);
                if(inspect)captureText.AppendLine($"EDGE_JOIN_ANCHORS node={node} left={left} visibleFirst={aPaths.Count} visibleSecond={bPaths.Count} rawFirst={rawFirst} rawSecond={rawSecond} rawCandidatesFirst={aRaw.Count} rawCandidatesSecond={bRaw.Count} missingFirst={first==null} missingSecond={second==null}");
                if(first==null||second==null||first.Style==EdgeStyle.None||second.Style==EdgeStyle.None){continue;}
                var p=aStart?first.Curve.a:first.Curve.d;var q=bStart?second.Curve.a:second.Curve.d;
                var into=Geometry.Tangent(first.Curve,aStart?0:1)*(aStart?-1:1);
                var away=Geometry.Tangent(second.Curve,bStart?0:1)*(bStart?1:-1);
                // Fit the seam, then keep the road and sidewalk clearance checks.
                // Native curb masks cut the unsafe subranges after connection fitting.
                List<Bezier4x3> joins;
                if(NativeEdgeJoin(node,roads[0],roads[1],p,into,q,away,out var native))joins=EdgeJoinPolicy.NativeParts(native,p,into,q,away);
                else if(EdgeJoinPolicy.TryCurve(p,into,q,away,out var fallback))joins=new List<Bezier4x3>{fallback};
                else continue;
                float total=0;foreach(var part in joins)total+=new Geometry.Arc(part).Length;
                float distance=0;
                foreach(var join in joins){
                    var arc=new Geometry.Arc(join);float split=total*.5f-distance;
                    if(first.Style==second.Style||split>=arc.Length)PaintJoin(node,record,first.Style,join,ribbons,tapers,inspect,seam:true,traffic:traffic);
                    else if(split<=0)PaintJoin(node,record,second.Style,join,ribbons,tapers,inspect,seam:true,traffic:traffic);
                    else {
                        PaintJoin(node,record,first.Style,arc.Slice(0,split),ribbons,tapers,inspect,seam:true,traffic:traffic);
                        PaintJoin(node,record,second.Style,arc.Slice(split,arc.Length),ribbons,tapers,inspect,seam:true,traffic:traffic);
                    }
                    distance+=arc.Length;yield return 0;
                }
            }
        }
        // A footpath does not open the carriageway. Unknown networks and any
        // vehicle/rail access still block this exception; surface masks stay active.
        bool PedestrianRoadSeam(Entity node)
        {
            if(!EntityManager.HasBuffer<ConnectedEdge>(node))return false;
            int roads=0;bool pedestrian=false;
            foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true)){
                if(IsRoad(link.m_Edge)){roads++;continue;}
                if(!PedestrianOnlyEdgeConnection(link.m_Edge))return false;
                pedestrian=true;
            }
            return pedestrian&&roads==2;
        }
        bool PedestrianOnlyEdgeConnection(Entity edge)
        {
            if(!Live(edge)||!EntityManager.HasComponent<Edge>(edge)||EntityManager.HasComponent<Game.Prefabs.RoadData>(Prefab(edge)))return false;
            bool pedestrian=false;
            foreach(var lane in Lanes(edge)){
                if(EntityManager.HasComponent<CarLane>(lane)||EntityManager.HasComponent<TrackLane>(lane)||EntityManager.HasComponent<ParkingLane>(lane))return false;
                pedestrian|=EntityManager.HasComponent<PedestrianLane>(lane);
            }
            return pedestrian;
        }
        // Like SecondaryLaneSystem, derive markings from the game's connected node lane.
        bool NativeEdgeJoin(Entity node,Entity firstRoad,Entity secondRoad,float3 start,float3 into,float3 end,float3 away,out Bezier4x3 result)
        {
            result=default;float best=float.MaxValue;
            foreach(var lane in Lanes(node))
            {
                if(!EntityManager.HasComponent<CarLane>(lane)||EntityManager.HasComponent<MasterLane>(lane)||!EntityManager.HasComponent<Lane>(lane))continue;
                var flags=EntityManager.GetComponentData<CarLane>(lane).m_Flags;
                if((flags&(CarLaneFlags.UTurnLeft|CarLaneFlags.UTurnRight|CarLaneFlags.SideConnection|CarLaneFlags.Forbidden))!=0)continue;
                var link=EntityManager.GetComponentData<Lane>(lane);var curve=CurveOf(lane);
                int a=link.m_StartNode.GetOwnerIndex(),b=link.m_EndNode.GetOwnerIndex();
                if(a==secondRoad.Index&&b==firstRoad.Index)curve=Geometry.Reverse(curve);
                else if(a!=firstRoad.Index||b!=secondRoad.Index)continue;
                if(!EdgeJoinPolicy.NativeOffset(curve,start,into,end,away,out var candidate,out float score)||score>=best)continue;
                best=score;result=candidate;
            }
            return best<float.MaxValue;
        }
        List<EdgeBoundary> VisibleJoinBoundaries(Entity road,List<EdgeBoundary> candidates,List<Entity> lanes){
            var result=new List<EdgeBoundary>();var context=new EdgeClearanceContext{Owner=road,Ribbons=EdgeRoadRibbons(road)};
            var crossings=Crossings(road,lanes);
            foreach(var candidate in candidates){
                if(candidate.Style==EdgeStyle.None||candidate.Style==EdgeStyle.Original)continue;
                foreach(var part in EdgePaintParts(road,candidate.Style,candidate.Curve,crossings,context))
                    result.Add(new EdgeBoundary{Curve=part,Left=candidate.Left,Style=candidate.Style,Boundary=candidate.Boundary});
            }
            return result;
        }
        EdgeStyle JunctionEdgeStyle(Entity road,float3 point){
            var arc=new Geometry.Arc(CurveOf(road));float t=arc.Nearest(point);
            bool left=math.dot(point-Geometry.Position(arc.Curve,t),Geometry.Left(Geometry.Tangent(arc.Curve,t)))>0;
            return JunctionEdgeStyle(road,left);
        }
        EdgeStyle JunctionEdgeStyle(Entity road,bool left){
            var choice=EntityManager.HasComponent<EdgeChoice>(road)?EntityManager.GetComponentData<EdgeChoice>(road):default;
            int code=left?choice.Left:choice.Right;return code==0?(active?S.DefaultEdge:EdgeStyle.Original):(EdgeStyle)(code-1);
        }
        bool HasJunctionEdgeStyle(Entity road){
            var choice=EntityManager.HasComponent<EdgeChoice>(road)?EntityManager.GetComponentData<EdgeChoice>(road):default;
            return choice.Left>1||choice.Right>1||active&&S.DefaultEdge!=EdgeStyle.Original;
        }
        static bool IsNativeEdgeLine(string name)=>name.IndexOf("Car Edge Line",System.StringComparison.OrdinalIgnoreCase)>=0||
            name.IndexOf("Highway Edge Line",System.StringComparison.OrdinalIgnoreCase)>=0;

        void CollectOriginalJunctionBoundaries(Entity road,List<Entity> lanes,List<EdgeBoundary> paths){
            var arc=new Geometry.Arc(CurveOf(road));
            foreach(var lane in lanes){
                if(!EntityManager.HasComponent<SecondaryLane>(lane)||EntityManager.HasComponent<Game.Tools.Hidden>(lane)||
                   !IsNativeEdgeLine(assets.Name(Prefab(lane))))continue;
                var curve=CurveOf(lane);var point=Geometry.Position(curve,.5f);float t=arc.Nearest(point);
                var heading=Geometry.Tangent(arc.Curve,t);
                bool left=math.dot(point-Geometry.Position(arc.Curve,t),Geometry.Left(heading))>0;
                if(JunctionEdgeStyle(road,left)!=EdgeStyle.Original)continue;
                if(math.dot(Geometry.Tangent(curve,.5f),heading)<0)curve=Geometry.Reverse(curve);
                paths.Add(new EdgeBoundary{Curve=curve,Style=EdgeStyle.Original,Left=left,Boundary=paths.Count});
            }
        }

        sealed class NativeNodeEdge {
            internal Entity Lane,Prefab;
            internal Bezier4x3 Source;
            internal List<Bezier4x3> Parts;
            internal bool Published;
        }

        IEnumerable<int> ClipNativeNodeEdges(Entity node,Record record,List<Entity> lanes,JunctionObstacleIndex traffic,bool inspect,List<Geometry.Arc> joins=null,bool finishTips=false,bool guideInterior=false,List<Entity> arms=null){
            // Only ramps need to compare paired markings. Else publish each
            // independent result directly, as in the ordinary edge path.
            var plans=finishTips||arms?.Count==3?new List<NativeNodeEdge>():null;
            foreach(var lane in lanes){
                if(!EntityManager.HasComponent<SecondaryLane>(lane)||
                   EntityManager.HasComponent<IndividuallyRemovedPaint>(lane)||
                   EntityManager.HasComponent<Game.Tools.Hidden>(lane)&&!EntityManager.HasComponent<OriginalPaintHidden>(lane))continue;
                var prefab=Prefab(lane);
                if(!IsNativeEdgeLine(assets.Name(prefab))||!EntityManager.HasComponent<Game.Prefabs.NetLaneGeometryData>(prefab))continue;
                var curve=CurveOf(lane);
                var parts=new List<Bezier4x3>();
                Geometry.Arc source=joins?.Count>0?new Geometry.Arc(curve):null;
                var clipped=joins==null?traffic.Clip(curve,.10f):traffic.ClipNativeEdge(curve,.10f);
                if(guideInterior)clipped=JunctionSeamPolicy.EntireCurve(curve,clipped)?new[]{curve}:System.Array.Empty<Bezier4x3>();
                foreach(var kept in clipped){
                    if(source==null)parts.Add(kept);
                    else parts.AddRange(Geometry.ClearSlices(kept,p=>GoreTipPolicy.ClearOfReplacement(curve,p,joins,source)));
                }
                var plan=new NativeNodeEdge{Lane=lane,Prefab=prefab,Source=curve,Parts=parts};
                if(plans==null)PublishNativeNodeEdge(node,record,plan,inspect);
                else plans.Add(plan);
                yield return 0;
            }
            if(plans==null)yield break;
            if(finishTips&&plans.Count>1&&!EntityManager.HasBuffer<RemovedPaintChoice>(node))foreach(var step in FinishGoreTips(node,record,plans,traffic,joins,inspect))yield return step;
            if(arms?.Count==3&&plans.Count>1)FinishForkDivider(node,arms,lanes,plans,record,inspect);
            foreach(var plan in plans)if(!plan.Published){PublishNativeNodeEdge(node,record,plan,inspect);yield return 0;}
        }

        bool CurrentNativeNodeEdge(NativeNodeEdge plan)=>Live(plan.Lane)&&EntityManager.HasComponent<Curve>(plan.Lane)&&
            !EntityManager.HasComponent<IndividuallyRemovedPaint>(plan.Lane)&&Prefab(plan.Lane)==plan.Prefab&&
            CurveOf(plan.Lane).Equals(plan.Source);

        void PublishNativeNodeEdge(Entity node,Record record,NativeNodeEdge plan,bool inspect){
            var pieces=plan.Parts;
            if(!CurrentNativeNodeEdge(plan)||pieces.Count==1&&Geometry.SameCurve(pieces[0],plan.Source))return;
            if(inspect){
                captureText?.AppendLine($"EDGE_NATIVE_TRAFFIC_CLIP node={node} lane={plan.Lane} kept={pieces.Count}");
                foreach(var part in pieces)CaptureCurve("EDGE_NATIVE_KEPT",part);
                return;
            }
            int before=record.Paint.Count;
            foreach(var part in pieces)PaintLane(node,record,plan.Prefab,part);
            for(int i=before;i<record.Paint.Count;i++)record.EdgeJoins.Add(record.Paint[i]);
            Hide(plan.Lane,record);
            if(record.Hidden.Contains(plan.Lane))record.EdgeHidden.Add(plan.Lane);
        }

        IEnumerable<int> FinishGoreTips(Entity node,Record record,List<NativeNodeEdge> plans,JunctionObstacleIndex traffic,List<Geometry.Arc> joins,bool inspect){
            List<RoadRibbon> ribbons=null;SidewalkFootprint sidewalks=null;List<Entity> crossings=null;
            var used=new HashSet<Entity>();
            for(int i=0;i<plans.Count;i++)for(int j=i+1;j<plans.Count;j++){
                var a=plans[i];var b=plans[j];
                if(a.Parts.Count==0||b.Parts.Count==0||a.Prefab!=b.Prefab||used.Contains(a.Lane)||used.Contains(b.Lane)||
                   !GoreTipPolicy.Match(a.Source,b.Source,out bool firstStart,out bool lastStart))continue;
                int ai=GoreTipPolicy.Tail(a.Parts,firstStart?a.Source.a:a.Source.d,firstStart);
                int bi=GoreTipPolicy.Tail(b.Parts,lastStart?b.Source.a:b.Source.d,lastStart);
                if(ai<0||bi<0||!CurrentNativeNodeEdge(a)||!CurrentNativeNodeEdge(b))continue;
                if(ribbons==null){ribbons=ConnectedRibbons(node);sidewalks=EdgeSidewalks(node);crossings=NearbyCrossings(node);}
                bool Safe(float3 p){
                    // Match the existing native paint's boundary tolerance, but
                    // reject a cap that enters the body of any driving lane.
                    if(!traffic.Clear(p,.08f,.08f)||sidewalks.Overlaps(p,.12f))return false;
                    foreach(var ribbon in ribbons)if(ribbon.Surface.ContainsPoint(p))return true;
                    return false;
                }
                bool Uncovered(Bezier4x3 curve){
                    if(joins.Count==0)return true;
                    var source=new Geometry.Arc(curve);
                    for(int k=1;k<=3;k++)if(!GoreTipPolicy.ClearOfReplacement(curve,Geometry.Position(curve,k*.25f),joins,source))return false;
                    return true;
                }
                bool CrossingClear(Bezier4x3 curve){
                    foreach(var kept in ClearPaint(curve,crossings,S.PaintClearance))if(Geometry.SameCurve(kept,curve))return true;
                    return false;
                }
                bool closed;Bezier4x3 trimA,trimB,cap;
                using(TestTrace.Measure("Analysis.GoreTip"))closed=GoreTipPolicy.Close(a.Parts[ai],firstStart,b.Parts[bi],lastStart,Safe,
                    curve=>Uncovered(curve)&&CrossingClear(curve),out trimA,out trimB,out cap);
                if(closed){
                    a.Parts[ai]=trimA;b.Parts[bi]=trimB;used.Add(a.Lane);used.Add(b.Lane);
                    // Publish as part of the first original's ordinary paint
                    // plan, so source/cap ownership and retirement stay together.
                    a.Parts.Add(cap);
                    if(GoreTipPolicy.JoinRun(trimA,firstStart,joins,Safe,out var leadA)&&CrossingClear(leadA))a.Parts.Add(leadA);
                    if(GoreTipPolicy.JoinRun(trimB,lastStart,joins,Safe,out var leadB)&&CrossingClear(leadB))b.Parts.Add(leadB);
                    // Both branches and their cap use the same node record
                    // and are published together, before returning to Unity.
                    PublishNativeNodeEdge(node,record,a,inspect);
                    PublishNativeNodeEdge(node,record,b,inspect);
                    a.Published=b.Published=true;
                    if(inspect)CaptureCurve("EDGE_GORE_CAP",cap);
                    else TestTrace.Count("edge.goreCap");
                }
                yield return 0;
            }
        }

        IEnumerable<int> JoinJunctionEdges(Entity node,Record record,List<Entity> roads,bool inspect,JunctionObstacleIndex traffic,List<Geometry.Arc> joined,bool guideInterior,bool ramp){
            var ribbonParts=new List<List<RoadRibbon>>{EdgeRoadRibbons(node)};
            var raw=new Dictionary<int,List<EdgeBoundary>>();
            var visible=new Dictionary<int,List<EdgeBoundary>>();
            var starts=new Dictionary<int,bool>();
            var outward=new Dictionary<int,float2>();
            foreach(var road in roads){
                var lanes=Lanes(road);
                var paths=new List<EdgeBoundary>();
                Edges(road,record,lanes,null,paths);
                visible[road.Index]=VisibleJoinBoundaries(road,paths,lanes);
                CollectOriginalJunctionBoundaries(road,lanes,paths);
                raw[road.Index]=paths;
                starts[road.Index]=EntityManager.GetComponentData<Edge>(road).m_Start==node;
                bool start=starts[road.Index];
                outward[road.Index]=math.normalizesafe(Geometry.Tangent(CurveOf(road),start?0:1).xz)*(start?1:-1);
                ribbonParts.Add(EdgeRoadRibbons(road));
                yield return 0;
            }
            var ribbons=JoinRibbons(node,ribbonParts,false);
            var options=new Dictionary<(int,int,int,int),(Bezier4x3 Core,Bezier4x3 First,Bezier4x3 Last,bool StartFirst,bool StartLast,EdgeStyle StyleFirst,EdgeStyle StyleLast,float Score)>();
            EdgeBoundary Anchor(int road,float3 point,float3 heading,out float score){
                bool start=starts[road];score=float.MaxValue;EdgeBoundary best=null;
                foreach(var path in raw[road]){
                    var end=start?0:1;var tangent=Geometry.Tangent(path.Curve,end)*(start?-1:1);
                    float distance=JunctionSeamPolicy.AnchorScore(start?path.Curve.a:path.Curve.d,tangent,point,heading);
                    if(distance<score){score=distance;best=path;}
                }
                if(best==null)return null;
                return NearestBoundary(visible[road].FindAll(x=>x.Boundary==best.Boundary),best.Left,start,point)??best;
            }
            bool exteriorOnly=!ramp||JunctionSeamPolicy.LateralT(outward);
            bool WalkOffset(int road,float3 point,float3 heading,bool incoming,int side,out float best){
                best=0;float nearest=float.MaxValue;
                foreach(var path in raw[road]){
                    bool start=starts[road];var tip=start?path.Curve.a:path.Curve.d;
                    var tangent=Geometry.Tangent(path.Curve,start?0:1)*(start?-1:1)*(incoming?1:-1);
                    if(!JunctionSeamPolicy.CurbOffset(tip,tangent,point,heading,side,out var offset))continue;
                    float distance=math.distancesq(tip,point);
                    if(distance<nearest){nearest=distance;best=offset;}
                }
                return nearest<float.MaxValue;
            }
            foreach(var lane in Lanes(node)){
                yield return 0;
                if(!EntityManager.HasComponent<Lane>(lane)||!EntityManager.HasComponent<Curve>(lane))continue;
                bool walk=exteriorOnly&&EntityManager.HasComponent<PedestrianLane>(lane)&&
                    !EntityManager.HasComponent<MasterLane>(lane)&&!IsCrosswalk(lane);
                if(!walk){
                    if(!JunctionCar(lane))continue;
                    var flags=EntityManager.GetComponentData<CarLane>(lane).m_Flags;
                    if((flags&(CarLaneFlags.UTurnLeft|CarLaneFlags.UTurnRight|CarLaneFlags.SideConnection))!=0)continue;
                }
                var link=EntityManager.GetComponentData<Lane>(lane);
                int a=link.m_StartNode.GetOwnerIndex(),b=link.m_EndNode.GetOwnerIndex();
                if(a==b||!raw.ContainsKey(a)||!raw.ContainsKey(b))continue;
                if(walk&&math.dot(outward[a],outward[b])<-.85f)continue;
                var curve=CurveOf(lane);var widths=walk?default:DrivewayWidths(lane);
                var into=Geometry.Tangent(curve,0);var away=Geometry.Tangent(curve,1);
                foreach(int side in new[]{-1,1}){
                    if(exteriorOnly&&!JunctionSeamPolicy.ExteriorSector(outward,a,b,side))continue;
                    var offsets=new float2(EdgeTaperPolicy.OutsideOffset(widths.x,.08f,S.EdgeLaneGap),EdgeTaperPolicy.OutsideOffset(widths.y,.08f,S.EdgeLaneGap))*side;
                    if(walk&&(!WalkOffset(a,curve.a,into,true,side,out offsets.x)||
                              !WalkOffset(b,curve.d,away,false,side,out offsets.y)))continue;
                    var first=Anchor(a,curve.a+Geometry.Left(into)*offsets.x,into,out float firstScore);
                    var last=Anchor(b,curve.d+Geometry.Left(away)*offsets.y,-away,out float lastScore);
                    if(first==null||last==null||!JunctionSeamPolicy.CanJoinEdgeStyles((int)first.Style,(int)last.Style))continue;
                    var firstStyle=first.Style==EdgeStyle.Original?last.Style:first.Style;
                    var lastStyle=last.Style==EdgeStyle.Original?first.Style:last.Style;
                    float score=firstScore+lastScore+(walk?1000f:0); // Prefer a matching vehicle boundary.
                    var key=a<b?(a,first.Boundary,b,last.Boundary):(b,last.Boundary,a,first.Boundary);
                    if(options.TryGetValue(key,out var old)&&old.Score<=score)continue;
                    if(!walk)offsets=new float2(EdgeTaperPolicy.OutsideOffset(widths.x,EdgePaintHalfWidth(firstStyle),S.EdgeLaneGap),EdgeTaperPolicy.OutsideOffset(widths.y,EdgePaintHalfWidth(lastStyle),S.EdgeLaneGap))*side;
                    var core=NetUtils.OffsetCurveLeftSmooth(curve,offsets);
                    options[key]=(core,first.Curve,last.Curve,starts[a],starts[b],firstStyle,lastStyle,score);
                }
            }
            if(inspect)captureText.AppendLine($"EDGE_JOIN_TRAFFIC node={node} matchedBoundaries={options.Count} exteriorOnly={exteriorOnly}");
            foreach(var join in options.Values){
                var p=join.StartFirst?join.First.a:join.First.d;
                var q=join.StartLast?join.Last.a:join.Last.d;
                var into=Geometry.Tangent(join.First,join.StartFirst?0:1)*(join.StartFirst?-1:1);
                var away=Geometry.Tangent(join.Last,join.StartLast?0:1)*(join.StartLast?1:-1);
                var core=join.Core;
                float span=math.distance(core.a,core.d);
                if(exteriorOnly&&!guideInterior&&span>=1f&&span<=12f&&math.abs(math.dot(into,away))<.85f){
                    float radius=math.max(EdgePaintHalfWidth(join.StyleFirst),EdgePaintHalfWidth(join.StyleLast));
                    bool Whole(Bezier4x3 c)=>JunctionSeamPolicy.EntireCurve(c,RoadOnlyEdge(node,join.StyleFirst,c,ribbons,radius,unionSurface:true))&&
                        JunctionSeamPolicy.EntireCurve(c,traffic.Clip(c,radius));
                    if(!Whole(core)){
                        for(int attempt=0;attempt<4;attempt++){
                            var alt=EdgeJoinPolicy.CornerBend(core,attempt==0?.8f:attempt==1?1.2f:attempt==2?.6f:.4f);
                            if(!Whole(alt))continue;
                            if(inspect)CaptureCurve("EDGE_JOIN_REBENT",alt);
                            core=alt;break;
                        }
                    }
                }
                var parts=EdgeJoinPolicy.TrimmedJunctionParts(core,p,into,q,away);
                if(guideInterior){
                    float half=math.max(EdgePaintHalfWidth(join.StyleFirst),EdgePaintHalfWidth(join.StyleLast));
                    if(parts.Exists(part=>!JunctionSeamPolicy.EntireCurve(part,traffic.Clip(part,half))))continue;
                }
                foreach(var part in parts){
                    // Use actual crossing footprints. An extended crossing plane can
                    // otherwise erase the entire continuous curb on the opposite arm.
                    if(Geometry.SameCurve(part,core)&&join.StyleFirst!=join.StyleLast){
                        var arc=new Geometry.Arc(part);
                        PaintJoin(node,record,join.StyleFirst,arc.Slice(0,arc.Length/2),ribbons,inspect:inspect,seam:true,traffic:traffic,joined:joined);
                        PaintJoin(node,record,join.StyleLast,arc.Slice(arc.Length/2,arc.Length),ribbons,inspect:inspect,seam:true,traffic:traffic,joined:joined);
                    }
                    else {
                        var style=math.distance(part.a,core.d)<.001f?join.StyleLast:join.StyleFirst;
                        PaintJoin(node,record,style,part,ribbons,inspect:inspect,seam:true,traffic:traffic,joined:joined);
                    }
                    yield return 0;
                }
            }
            if(inspect)captureText.AppendLine($"EDGE_JOIN_TRAFFIC node={node} queries={traffic.Queries} candidates={traffic.Candidates} nearest={traffic.Nearest}");
        }
        void PaintJoin(Entity owner,Record record,EdgeStyle style,Bezier4x3 curve,List<RoadRibbon> ribbons=null,EdgeTaperPolicy tapers=null,bool inspect=false,bool seam=false,SidewalkFootprint overrideWalk=null,JunctionObstacleIndex traffic=null,List<Geometry.Arc> joined=null)
        {
            foreach(var untapered in tapers==null?new[]{curve}:Geometry.ClearSlices(curve,tapers.Clear))
            foreach(var roadPart in RoadOnlyEdge(owner,style,untapered,ribbons,unionSurface:true,overrideWalk:overrideWalk))
            foreach(var clear in seam?ClearPaint(roadPart,NearbyCrossings(owner),S.PaintClearance):BoundaryPaint(owner,roadPart,S.PaintClearance))
            foreach(var safe in traffic==null?new[]{clear}:traffic.Clip(clear,EdgePaintHalfWidth(style)))
            {
                if(inspect){CaptureCurve("EDGE_JOIN_ACCEPTED",safe);joined?.Add(new Geometry.Arc(safe));continue;}
                int before=record.Paint.Count;
                foreach(var part in nodeSideRoadCuts.ContainsKey(owner)?Geometry.ClearSlices(safe,p=>!InsideNodeOpening(owner,p,1.5f)):new[]{safe}){
                    int previous=record.Paint.Count;
                    PaintLane(owner,record,assets.Get(AssetCatalog.Edge(style)),part);
                    if(record.Paint.Count>previous)joined?.Add(new Geometry.Arc(part));
                }
                for(int i=before;i<record.Paint.Count;i++)record.EdgeJoins.Add(record.Paint[i]);
            }
        }
        void ClearEdgeJoins(Record record)
        {
            ClearEdgeBundle(record,true);
            if(record.EdgeJoins.Count>0){
                BeginPaintRetirement();
                try{
                    foreach(var entity in record.EdgeJoins){
                        RetirePaint(entity);
                        record.Paint.Remove(entity);
                    }
                }finally{EndPaintRetirement();}
                record.EdgeJoins.Clear();
            }
            foreach(var lane in record.EdgeHidden){
                RestoreHidden(lane,record);
                record.Hidden.Remove(lane);
            }
            record.EdgeHidden.Clear();
        }
        void ClearEdgePaint(Record record)
        {
            ClearEdgeBundle(record,false);
            ClearSideRoadMarks(record);
            foreach(var entity in record.EdgePaint)
            {
                if(EntityManager.Exists(entity)&&!EntityManager.HasComponent<Game.Common.Deleted>(entity))RetirePaint(entity);
                record.Paint.Remove(entity);
            }
            foreach(var entity in record.EdgeHidden)
            {
                RestoreHidden(entity,record);
                record.Hidden.Remove(entity);
            }
            record.EdgePaint.Clear();record.EdgeHidden.Clear();
        }
    }
}

