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
            if(RoundaboutNode(node)){foreach(var step in RoundaboutEdgeSteps(node,record,roads,inspect))yield return step;yield break;}
            if(roads.Count==1){JoinDeadEnd(node,record,roads[0],false,inspect);yield break;}
            if(roads.Count>2){foreach(var step in JoinJunctionEdges(node,record,roads,inspect))yield return step;yield break;}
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
                    if(first.Style==second.Style||split>=arc.Length)PaintJoin(node,record,first.Style,join,ribbons,tapers,inspect,seam:true);
                    else if(split<=0)PaintJoin(node,record,second.Style,join,ribbons,tapers,inspect,seam:true);
                    else {
                        PaintJoin(node,record,first.Style,arc.Slice(0,split),ribbons,tapers,inspect,seam:true);
                        PaintJoin(node,record,second.Style,arc.Slice(split,arc.Length),ribbons,tapers,inspect,seam:true);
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
            var choice=EntityManager.HasComponent<EdgeChoice>(road)?EntityManager.GetComponentData<EdgeChoice>(road):default;
            int code=left?choice.Left:choice.Right;return code==0?(active?S.DefaultEdge:EdgeStyle.Original):(EdgeStyle)(code-1);
        }
        IEnumerable<int> JoinJunctionEdges(Entity node,Record record,List<Entity> roads,bool inspect){
            var painted=new List<Bezier4x3>();var ribbonParts=new List<List<RoadRibbon>>{EdgeRoadRibbons(node)};
            var visible=new Dictionary<Entity,List<EdgeBoundary>>();
            var centers=new Dictionary<Entity,Geometry.Arc>();
            foreach(var road in roads){centers[road]=new Geometry.Arc(CurveOf(road));var lanes=Lanes(road);var paths=new List<EdgeBoundary>();Edges(road,record,lanes,null,paths);visible[road]=VisibleJoinBoundaries(road,paths,lanes);ribbonParts.Add(EdgeRoadRibbons(road));yield return 0;}
            var ribbons=JoinRibbons(node,ribbonParts,false);
            EdgeBoundary EndBoundary(Entity road,float3 point){var center=centers[road];float t=center.Nearest(point);bool left=math.dot(point-Geometry.Position(center.Curve,t),Geometry.Left(Geometry.Tangent(center.Curve,t)))>0;return NearestBoundary(visible[road],left,EntityManager.GetComponentData<Edge>(road).m_Start==node,point);}
            var nodeLanes=Lanes(node);var obstacles=new JunctionObstacleIndex();
            using(TestTrace.Measure("Analysis.JunctionObstacleBuild"))foreach(var other in nodeLanes)if(EntityManager.HasComponent<CarLane>(other)&&!EntityManager.HasComponent<MasterLane>(other))obstacles.Add(other.Index,CurveOf(other));
            foreach(var lane in nodeLanes){
                yield return 0;
                if(!EntityManager.HasComponent<CarLane>(lane)||EntityManager.HasComponent<MasterLane>(lane)||!EntityManager.HasComponent<Lane>(lane))continue;
                var flags=EntityManager.GetComponentData<CarLane>(lane).m_Flags;
                if((flags&CarLaneFlags.RightLimit)==0||(flags&(CarLaneFlags.UTurnLeft|CarLaneFlags.UTurnRight|CarLaneFlags.SideConnection|CarLaneFlags.Forbidden))!=0)continue;
                var c=CurveOf(lane);if(math.dot(Geometry.Tangent(c,0),Geometry.Tangent(c,1))<.94f)continue;
                var link=EntityManager.GetComponentData<Lane>(lane);Entity a=Entity.Null,b=Entity.Null;
                foreach(var road in roads){if(road.Index==link.m_StartNode.GetOwnerIndex())a=road;if(road.Index==link.m_EndNode.GetOwnerIndex())b=road;}
                if(a==Entity.Null||b==Entity.Null||a==b)continue;
                var first=JunctionEdgeStyle(a,c.a);var last=JunctionEdgeStyle(b,c.d);
                if(first==EdgeStyle.Original||last==EdgeStyle.Original||first==EdgeStyle.None||last==EdgeStyle.None)continue;
                var boundary=Geometry.Offset(c,-EdgeTaperPolicy.OutsideOffset(Width(lane),EdgePaintHalfWidth(first),S.EdgeLaneGap));
                if(painted.Exists(x=>Geometry.SameCurve(x,boundary)))continue;painted.Add(boundary);
                var startBoundary=EndBoundary(a,boundary.a);var endBoundary=EndBoundary(b,boundary.d);
                var joins=new List<Bezier4x3>{boundary};
                if(startBoundary!=null&&endBoundary!=null){
                    bool aStart=EntityManager.GetComponentData<Edge>(a).m_Start==node,bStart=EntityManager.GetComponentData<Edge>(b).m_Start==node;
                    var p=aStart?startBoundary.Curve.a:startBoundary.Curve.d;var q=bStart?endBoundary.Curve.a:endBoundary.Curve.d;
                    var into=Geometry.Tangent(startBoundary.Curve,aStart?0:1)*(aStart?-1:1);var away=Geometry.Tangent(endBoundary.Curve,bStart?0:1)*(bStart?1:-1);
                    // Keep the native junction curve, bridging the trimmed segment ends.
                    joins=EdgeJoinPolicy.TrimmedJunctionParts(boundary,p,into,q,away);
                    if(inspect)captureText.AppendLine($"EDGE_JOIN_ENDPOINT node={node} lane={lane} first={a} last={b} startGap={math.distance(p,boundary.a)} endGap={math.distance(q,boundary.d)}");
                }
                else if(inspect)captureText.AppendLine($"EDGE_JOIN_ENDPOINT node={node} lane={lane} missingVisibleStart={startBoundary==null} missingVisibleEnd={endBoundary==null}");
                // A road-surface union alone includes the branch mouth. Reject any
                // crossing of another driving path before drawing the boundary.
                var boundaryTangent=Geometry.Tangent(boundary,.5f);
                foreach(var joined in joins)
                foreach(var safe in Geometry.ClearSlices(joined,p=>obstacles.Clear(lane.Index,p,boundaryTangent))){
                    var arc=new Geometry.Arc(safe);if(!Geometry.SameCurve(joined,boundary))PaintJoin(node,record,math.distance(joined.a,boundary.d)<.001f?last:first,safe,ribbons,null,inspect);else if(first==last)PaintJoin(node,record,first,safe,ribbons,null,inspect);
                    else {PaintJoin(node,record,first,arc.Slice(0,arc.Length/2),ribbons,null,inspect);PaintJoin(node,record,last,arc.Slice(arc.Length/2,arc.Length),ribbons,null,inspect);}
                }
            }
            TestTrace.Count("analysis.junctionQueries",obstacles.Queries);TestTrace.Count("analysis.junctionCandidates",obstacles.Candidates);TestTrace.Count("analysis.junctionNearest",obstacles.Nearest);
        }
        void PaintJoin(Entity owner,Record record,EdgeStyle style,Bezier4x3 curve,List<RoadRibbon> ribbons=null,EdgeTaperPolicy tapers=null,bool inspect=false,bool seam=false,SidewalkFootprint overrideWalk=null)
        {
            foreach(var untapered in tapers==null?new[]{curve}:Geometry.ClearSlices(curve,tapers.Clear))
            foreach(var roadPart in RoadOnlyEdge(owner,style,untapered,ribbons,unionSurface:true,overrideWalk:overrideWalk))
            foreach(var clear in seam?ClearPaint(roadPart,NearbyCrossings(owner),S.PaintClearance):BoundaryPaint(owner,roadPart,S.PaintClearance))
            {
                if(inspect){CaptureCurve("EDGE_JOIN_ACCEPTED",clear);continue;}
                int before=record.Paint.Count;
                foreach(var part in nodeSideRoadCuts.ContainsKey(owner)?Geometry.ClearSlices(clear,p=>!InsideNodeOpening(owner,p,1.5f)):new[]{clear})PaintDrivewayEdgeCore(owner,record,style,part,Driveways(owner));
                for(int i=before;i<record.Paint.Count;i++)record.EdgeJoins.Add(record.Paint[i]);
            }
        }
        void ClearEdgeJoins(Record record)
        {
            ClearEdgeBundle(record,true);
            foreach(var entity in record.EdgeJoins)
            {
                if(EntityManager.Exists(entity)&&!EntityManager.HasComponent<Game.Common.Deleted>(entity))RetirePaint(entity);
                record.Paint.Remove(entity);
            }
            record.EdgeJoins.Clear();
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

