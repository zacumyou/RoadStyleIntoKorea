using System.Collections.Generic;
using System.Diagnostics;
using Colossal.Mathematics;
using Game;
using Game.Common;
using Game.Net;
using Game.Pathfind;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea
{
    public partial class StyleSystem
    {
        sealed class FlowCurve {internal Curve Original,Applied;}
        readonly Dictionary<Entity,FlowCurve> flowCurves=new Dictionary<Entity,FlowCurve>();
        readonly Dictionary<Entity,Dictionary<PathNode,float3>> flowPlans=new Dictionary<Entity,Dictionary<PathNode,float3>>();
        readonly RotationQueue<Entity> flowPlanCandidates=new RotationQueue<Entity>();
        readonly HashSet<Entity> flowPlanCandidateSet=new HashSet<Entity>();
        readonly HashSet<Entity> flowTouched=new HashSet<Entity>();
        readonly Dictionary<Entity,Curve> saveFlow=new Dictionary<Entity,Curve>();
        Bezier4x3 SourceCurve(Entity lane)
        {
            var current=WalkBase(lane,EntityManager.GetComponentData<Curve>(lane));
            if(flowCurves.TryGetValue(lane,out var value))
            {
                if(Geometry.SameCurve(current.m_Bezier,value.Applied.m_Bezier))return value.Original.m_Bezier;
                // Native reconstruction supersedes our snapshot, even if the entity was reused.
                flowCurves.Remove(lane);
            }
            return current.m_Bezier;
        }
        List<Entity> TrafficLanes(Entity node,bool allConnections=false)
        {
            var owners=new HashSet<Entity>{node};
            if(EntityManager.HasBuffer<ConnectedEdge>(node))foreach(var edge in EntityManager.GetBuffer<ConnectedEdge>(node,true))owners.Add(edge.m_Edge);
            var result=new List<Entity>();var seen=new HashSet<Entity>();
            foreach(var owner in owners)if(Live(owner)&&EntityManager.HasBuffer<SubLane>(owner))
                foreach(var item in EntityManager.GetBuffer<SubLane>(owner,true))
                {
                    var lane=item.m_SubLane;
                    if(Live(lane)&&!EntityManager.HasComponent<ManualUTurnRoute>(lane)&&seen.Add(lane)&&EntityManager.HasComponent<Lane>(lane)&&EntityManager.HasComponent<Curve>(lane)&&
                        (EntityManager.HasComponent<Game.Net.CarLane>(lane)||EntityManager.HasComponent<Game.Net.PedestrianLane>(lane)||allConnections&&(EntityManager.HasComponent<TrackLane>(lane)||EntityManager.HasComponent<ParkingLane>(lane)||EntityManager.HasComponent<ConnectionLane>(lane))))result.Add(lane);
                }
            return result;
        }
        bool ConnectedEndpoint(Entity node,PathNode key)
        {
            if(key.Equals(default(PathNode)))return false;
            int endpoints=0;
            foreach(var lane in TrafficLanes(node))
            {
                var link=EntityManager.GetComponentData<Lane>(lane);
                if(link.m_MiddleNode.Equals(key))return false; // cannot move an interior attachment as an endpoint
                if(link.m_StartNode.Equals(key))endpoints++;
                if(link.m_EndNode.Equals(key))endpoints++;
            }
            return endpoints>=2;
        }
        bool CanRelocateCrosswalk(Entity lane,Entity node)
        {
            if(!S.SyncTraffic)return true;
            if(!EntityManager.HasComponent<Lane>(lane))return false;
            var link=EntityManager.GetComponentData<Lane>(lane);
            if(!ConnectedEndpoint(node,link.m_StartNode)||!ConnectedEndpoint(node,link.m_EndNode))return false;
            foreach(var other in TrafficLanes(node))if(other!=lane&&IsCrosswalk(other)&&!MarkingPolicy.SameCrossing(CurveOf(lane),CurveOf(other)))
            {
                var next=EntityManager.GetComponentData<Lane>(other);
                if(link.m_StartNode.Equals(next.m_StartNode)||link.m_StartNode.Equals(next.m_EndNode)||link.m_EndNode.Equals(next.m_StartNode)||link.m_EndNode.Equals(next.m_EndNode))return false;
            }
            return true;
        }
        void PlanPoint(Entity node,PathNode key,float3 point)
        {
            if(StyleBlocked(node))return;
            if(!flowPlans.TryGetValue(node,out var plan)){flowPlans[node]=plan=new Dictionary<PathNode,float3>();CaptureFlowNetwork(node);}
            if(flowPlanCandidateSet.Add(node))flowPlanCandidates.Enqueue(node);
            plan[key]=point;
        }
        IEnumerable<Entity> FlowPlanWindow(){
            int scan=System.Math.Min(64,flowPlanCandidates.Count);
            while(scan-->0){var node=flowPlanCandidates.Dequeue();
                if(!flowPlans.ContainsKey(node)){flowPlanCandidateSet.Remove(node);continue;}
                flowPlanCandidates.Enqueue(node);yield return node;
            }
        }
        float3 AnchorCrosswalkToSidewalk(Entity node,Entity road,PathNode key,float3 original,float3 desired)
        {
            // Keep an inset crossing on the existing longitudinal sidewalk. Translating
            // its endpoint sideways also bends the entire connected pedestrian cubic.
            Entity found=Entity.Null;Bezier4x3 source=default;
            foreach(var lane in TrafficLanes(node))
            {
                if(!EntityManager.HasComponent<Game.Net.PedestrianLane>(lane)||IsCrosswalk(lane)||
                    !EntityManager.HasComponent<Owner>(lane)||EntityManager.GetComponentData<Owner>(lane).m_Owner!=road)continue;
                var link=EntityManager.GetComponentData<Lane>(lane);
                bool start=link.m_StartNode.Equals(key),end=link.m_EndNode.Equals(key);
                if(start==end)continue;
                var curve=SourceCurve(lane);
                // Shared PathNode is authoritative; vanilla crossing endpoints may
                // sit inside the broad sidewalk lane rather than at its centre.
                if(found!=Entity.Null){TestTrace.Event("WALK_ANCHOR","node="+node+" reason=ambiguous-sidewalk");return original;}
                found=lane;source=curve;
            }
            if(found==Entity.Null)return desired; // Node-only connectors retain their existing policy.
            var arc=new Geometry.Arc(source);float t=arc.Nearest(desired);
            var point=Geometry.Position(source,t);
            if(math.distance(point,original)>12f||math.distance(point,desired)>math.max(1f,Width(found)))
            {TestTrace.Event("WALK_ANCHOR","node="+node+" lane="+found+" reason=projection-out-of-range");return original;}
            TestTrace.Event("WALK_ANCHOR","node="+node+" road="+road+" lane="+found+" t="+t+" requested="+desired+" anchored="+point+" removedLateralXZ="+math.distance(point.xz,desired.xz));
            return point;
        }
        void PlanPedestrianFlow(Entity node,List<Entity> lanes)
        {
            if(!S.SyncTraffic||!EntityManager.HasComponent<Node>(node))return;
            foreach(var lane in lanes)if(IsCrosswalk(lane)&&EntityManager.HasComponent<Lane>(lane))
            {
                var target=CrosswalkCurve(lane);if(crossingTrafficPlans.TryGetValue(lane,out var pedestrian))target=pedestrian;var source=CurveOf(lane);
                if(Geometry.SameCurve(target,source)&&!flowCurves.ContainsKey(lane))continue;
                var link=EntityManager.GetComponentData<Lane>(lane);
                PlanPoint(node,link.m_StartNode,target.a);PlanPoint(node,link.m_EndNode,target.d);
            }
        }
        void PlanStopFlow(Entity edge,List<Entity> lanes,List<Drive> drives)
        {
            if(!StyleRoad(edge))return;
            if(!S.SyncTraffic)return;
            foreach(var drive in drives)
            {
                if(!Live(drive.End)||StyleBlocked(drive.End))continue;
                foreach(var lane in lanes)
                {
                    if(!EntityManager.HasComponent<Game.Net.CarLane>(lane)||!EntityManager.HasComponent<Lane>(lane)||EntityManager.HasComponent<MasterLane>(lane))continue;
                    var source=CurveOf(lane);if(math.distance(source.d,drive.Curve.d)>.05f)continue;
                    if(!drive.StopPainted&&!flowCurves.ContainsKey(lane))continue;
                    var key=EntityManager.GetComponentData<Lane>(lane).m_EndNode;
                    if(!ConnectedEndpoint(drive.End,key)){continue;}
                    PlanPoint(drive.End,key,drive.StopPainted?drive.Arc.At(drive.Stop):source.d);
                }
            }
        }
        void MarkTrafficUpdated(Entity lane)
        {
            if(!EntityManager.HasComponent<Updated>(lane))EntityManager.AddComponent<Updated>(lane);
            if(!EntityManager.HasComponent<PathfindUpdated>(lane))EntityManager.AddComponent<PathfindUpdated>(lane);
            DirtyBatch(lane);
            if(EntityManager.HasComponent<Owner>(lane))
            {
                var owner=EntityManager.GetComponentData<Owner>(lane).m_Owner;
                if(Live(owner))flowTouched.Add(owner); // Updating the owner rebuilds native lanes and undoes the stop point.
            }
        }
        internal void ApplyTrafficGeometry()
        {using(TestTrace.Measure("TrafficGeometry.ApplyTrafficGeometry")){
            flowTouched.Clear();
            using(var deleted=staleFlow.ToEntityArray(Allocator.Temp))foreach(var lane in deleted){flowCurves.Remove(lane);saveFlow.Remove(lane);walkCurves.Remove(lane);saveWalkCurves.Remove(lane);}
            if(saving||!ready||S==null)return;
            if(!S.Enabled||!S.SyncTraffic||restoreRequested||restoring||(!active&&records.Count==0&&approachRecords.Count==0)){RestoreFlow();return;}
            if(flowPlans.Count==0){flowPlanCandidates.Clear();flowPlanCandidateSet.Clear();return;}
            var timer=Stopwatch.StartNew();int count=0;bool synchronized=false;
            foreach(var node in FlowPlanWindow())
            {
                if(count>=(loadBatchActive?1:S.RoadsPerFrame)||timer.Elapsed.TotalMilliseconds>=S.Milliseconds)break;
                if(TrafficWorkPending(node))continue;
                bool waiting=false;
                if(EntityManager.HasBuffer<ConnectedEdge>(node))foreach(var edge in EntityManager.GetBuffer<ConnectedEdge>(node,true))if(TrafficWorkPending(edge.m_Edge)){waiting=true;break;}
                if(waiting)continue;
                var points=flowPlans[node];
                if(!SafeNode(node)||StyleBlocked(node)){DiscardFlowPlan(node);continue;}
                // One local snapshot and one validation pass; no city-wide scan.
                if(EntityManager.HasComponent<Updated>(node))continue;
                var lanes=TrafficLanes(node,true);
                if(!FlowNetworkMatches(node,lanes)){ReplanFlowNode(node);continue;}
                if(!synchronized){using(TestTrace.Measure("Sync.TrafficGeometry"))EntityManager.CompleteAllTrackedJobs();synchronized=true;}
                var edits=new List<FlowEdit>();
                bool valid=PrepareFlowEdits(lanes,points,edits);
                DiscardFlowPlan(node);count++;
                if(!valid){TestTrace.Event("FLOW_REJECTED",$"node={node} reason=connected-transaction");continue;}
                int changed=edits.Count;var changedOwners=new HashSet<Entity>();
                // No curve or height mutation happens until every member has passed.
                foreach(var edit in edits){
                    RestoreWalkLane(edit.Lane);
                    if(!flowCurves.TryGetValue(edit.Lane,out var snapshot))flowCurves[edit.Lane]=snapshot=new FlowCurve{Original=edit.Original};
                    snapshot.Applied=edit.Target;
                    EntityManager.SetComponentData(edit.Lane,edit.Target);
                    MarkTrafficUpdated(edit.Lane);
                    changedOwners.Add(EntityManager.GetComponentData<Owner>(edit.Lane).m_Owner);
                }
                // Native secondary paint can be regenerated by the overlap pass that follows.
                // Reclip those new visuals once, without recursively modifying the road topology.
                if(changed>0)foreach(var owner in changedOwners)EnqueueTrafficPaint(owner);
            }
        }}
        bool OwnTrafficUpdate(Entity lane)
        {
            if(!flowCurves.TryGetValue(lane,out var snapshot)||!EntityManager.HasComponent<Curve>(lane))return false;
            var owner=EntityManager.GetComponentData<Owner>(lane).m_Owner;
            return !EntityManager.HasComponent<Updated>(owner)&&Geometry.SameCurve(WalkBase(lane,EntityManager.GetComponentData<Curve>(lane)).m_Bezier,snapshot.Applied.m_Bezier);
        }
        bool TrafficWorkPending(Entity owner)=>pending.Contains(owner)||approachPending.Contains(owner)||approachStopsPending.Contains(owner)||(approachWork!=null&&approachOwner==owner)||AwaitingTopology(owner)||(deferredLoad.TryGetValue(owner,out int mask)&&LoadBudgetPolicy.ManualDependency(mask));
        void RestoreFlow()
        {
            foreach(var lane in new List<Entity>(flowCurves.Keys))RestoreWalkLane(lane);
            foreach(var pair in flowCurves)
                if(Live(pair.Key)&&Geometry.SameCurve(EntityManager.GetComponentData<Curve>(pair.Key).m_Bezier,pair.Value.Applied.m_Bezier))
                {EntityManager.SetComponentData(pair.Key,pair.Value.Original);
                 MarkTrafficUpdated(pair.Key);}
            flowCurves.Clear();flowPlans.Clear();flowNetworks.Clear();flowPlanCandidates.Clear();flowPlanCandidateSet.Clear();
            if(active&&S!=null&&S.Enabled&&!restoring&&!restoreRequested)foreach(var owner in flowTouched)Enqueue(owner);
        }
        void SuspendFlowForSave()
        {using(TestTrace.Measure("TrafficGeometry.SuspendFlowForSave")){
            saveFlow.Clear();
            foreach(var pair in flowCurves)if(Live(pair.Key)&&EntityManager.HasComponent<Curve>(pair.Key)&&Geometry.SameCurve(EntityManager.GetComponentData<Curve>(pair.Key).m_Bezier,pair.Value.Applied.m_Bezier))
            {saveFlow[pair.Key]=pair.Value.Applied;EntityManager.SetComponentData(pair.Key,pair.Value.Original);}
        }}
        void ResumeFlowAfterSave()
        {using(TestTrace.Measure("TrafficGeometry.ResumeFlowAfterSave")){
            // Another system can replace a lane curve while our adjustment is suspended.
            foreach(var pair in saveFlow)if(Live(pair.Key)&&EntityManager.HasComponent<Curve>(pair.Key)&&
                flowCurves.TryGetValue(pair.Key,out var saved)&&Geometry.SameCurve(EntityManager.GetComponentData<Curve>(pair.Key).m_Bezier,saved.Original.m_Bezier))
                EntityManager.SetComponentData(pair.Key,pair.Value);
            saveFlow.Clear();
        }}
    }
    // Execute after native LaneSystem, before overlaps, signals and pathfinding consume coordinates.
    public partial class TrafficGeometrySystem:GameSystemBase
    {protected override void OnUpdate(){var s=World.GetExistingSystemManaged<StyleSystem>();s?.ApplyTrafficGeometry();s?.ApplyWalkHeights();}}
}
