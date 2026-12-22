using System.Collections.Generic;
using Game;
using Game.Common;
using Game.Net;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
namespace RoadStyleIntoKorea
{
    public partial class StyleSystem
    {
        void QueueInheritedNodeLines(Entity node,bool center=true,bool edge=true){
            if(!SafeNode(node)||!EntityManager.HasBuffer<ConnectedEdge>(node))return;
            bool hasCenter=false,hasEdge=false;
            foreach(var connection in EntityManager.GetBuffer<ConnectedEdge>(node,true)){
                var road=connection.m_Edge;if(!IsRoad(road))continue;
                hasCenter|=EntityManager.HasComponent<CenterChoice>(road)||EntityManager.HasComponent<UTurnChoice>(road);
                hasEdge|=HasJunctionEdgeStyle(road)||EntityManager.HasComponent<EdgeChoice>(road);
            }
            if(center&&hasCenter)EnqueueCenterOnly(node);
            if(edge&&hasEdge)EnqueueEdgeOnly(node);
        }
        void EnqueueTrafficPaint(Entity owner)
        {
            bool visualOnly=!pending.Contains(owner)||trafficReclipOnly.Contains(owner);
            EnqueueCrossOnly(owner,false);
            if(visualOnly&&crossOnlyPending.Contains(owner))trafficReclipOnly.Add(owner);
            TestTrace.Event("TRAFFIC_RECLIP",$"owner={owner} visualOnly={visualOnly}");
        }
        void RefreshSecondaryPaint(Entity owner,Entity lane){
            // Native paint regeneration after our endpoint edits is not a road rebuild.
            var name=assets.Name(Prefab(lane));if(!EntityManager.HasComponent<GeneratedPaint>(lane)&&ColorGuideObstacleName(name,out _))QueueColorGuides(owner);
            if(EntityManager.HasComponent<Node>(owner)){
                bool center=name.IndexOf("Center Line",System.StringComparison.OrdinalIgnoreCase)>=0;
                bool edge=name.IndexOf("Edge Line",System.StringComparison.OrdinalIgnoreCase)>=0;
                if(center||edge)QueueInheritedNodeLines(owner,center,edge);
            }
            if(MarkingPolicy.IsNativeJunctionMark(name))QueueSecondaryBoundaryGuides(owner,lane,name);
            if(SafeNode(owner)&&EntityManager.HasBuffer<GuideChoice>(owner)&&MarkingPolicy.IsJunctionPaint(name)){QueueDerivedGuide(owner);return;}
            if(name.IndexOf("Stop Line",System.StringComparison.OrdinalIgnoreCase)>=0||MarkingPolicy.IsLaneDivider(name)){RequestApproachStops(owner,true);if(EntityManager.HasBuffer<ManualDecalChoice>(owner)||EntityManager.HasBuffer<DrawnLineChoice>(owner))manualDirty.Add(owner);if(name.IndexOf("Stop Line",System.StringComparison.OrdinalIgnoreCase)>=0)EnqueueTrafficPaint(owner);return;}
            if(name.IndexOf("Center Line",System.StringComparison.OrdinalIgnoreCase)>=0&&EntityManager.HasComponent<CenterChoice>(owner))EnqueueCenterOnly(owner);
            else if(name.IndexOf("Edge Line",System.StringComparison.OrdinalIgnoreCase)>=0&&EntityManager.HasComponent<EdgeChoice>(owner))EnqueueEdgeOnly(owner);
        }
        const CarLaneFlags VisualLaneFlags=RefreshPolicy.VisualFlags;
        void QueueSecondaryBoundaryGuides(Entity owner,Entity lane,string name){
            // A transverse stop/yield mark at one end cannot affect the opposite
            // intersection. Longitudinal marks still invalidate both ends.
            if(!IsRoad(owner)||name.IndexOf("Stop Line",System.StringComparison.OrdinalIgnoreCase)<0&&name.IndexOf("Yield Line",System.StringComparison.OrdinalIgnoreCase)<0){QueueBoundaryGuides(owner);return;}
            var edge=EntityManager.GetComponentData<Edge>(owner);var arc=new Geometry.Arc(CurveOf(owner));var curve=CurveOf(lane);
            bool a=arc.Nearest(curve.a)<.5f,d=arc.Nearest(curve.d)<.5f;
            if(a||d)QueueDerivedGuide(edge.m_Start,owner);
            if(!a||!d)QueueDerivedGuide(edge.m_End,owner);
            TestTrace.Count("refresh.endpointGuideScoped");
        }
        struct LaneRefreshStamp {internal Curve Curve;internal Entity Owner,Prefab;internal CarLaneFlags Flags;internal float Width;internal Unity.Mathematics.float2 ConnectionWidths;internal int Speed,Slot,LaneLimit;internal bool WalkSide,Main;}
        readonly Dictionary<Entity,LaneRefreshStamp> laneRefreshStamps=new Dictionary<Entity,LaneRefreshStamp>();
        readonly Dictionary<Entity,(int Speed,bool Notified)> refreshRoads=new Dictionary<Entity,(int,bool)>();
        readonly List<Entity> stampedLanes=new List<Entity>();
        int stampCursor,stampChecks,idleStampTick;
        void ForgetLaneStamp(Entity lane,LaneRefreshStamp previous){
            int last=stampedLanes.Count-1;
            if(previous.Slot!=last){
                var moved=stampedLanes[last];var stamp=laneRefreshStamps[moved];
                stampedLanes[previous.Slot]=moved;stamp.Slot=previous.Slot;laneRefreshStamps[moved]=stamp;
            }
            stampedLanes.RemoveAt(last);laneRefreshStamps.Remove(lane);
        }
        void RetireLaneStamp(Entity lane){
            if(!laneRefreshStamps.TryGetValue(lane,out var previous))return;
            if((previous.Flags&CarLaneFlags.SideConnection)!=0)changedDrivewayOwners.Add(previous.Owner);
            if(previous.WalkSide)changedWalkOwners.Add(previous.Owner);
            if(previous.Main)retiredMainOwners.Add(previous.Owner);
            ForgetLaneStamp(lane,previous);
        }
        // Deleted tags can be missed between collections. Probe full versioned IDs,
        // with a small idle budget and extra work only during lane churn.
        void SweepLaneStamps(){
            if(stampedLanes.Count==0){stampChecks=stampCursor=0;return;}
            if(stampChecks==0&&((++idleStampTick&15)!=0))return;
            int checks=stampChecks==0?System.Math.Min(16,2+stampedLanes.Count/4096):System.Math.Min(128,stampChecks);
            checks=System.Math.Min(stampedLanes.Count,checks);
            stampChecks=System.Math.Max(0,stampChecks-checks);
            while(checks-->0&&stampedLanes.Count!=0){
                if(stampCursor>=stampedLanes.Count)stampCursor=0;
                var lane=stampedLanes[stampCursor];
                if(!EntityManager.HasComponent<Lane>(lane)||!EntityManager.HasComponent<Owner>(lane))RetireLaneStamp(lane);
                else stampCursor++;
            }
        }
        bool LaneGeometryChanged(Entity lane,int? sampledSpeed=null){
            if(!Live(lane)||!EntityManager.HasComponent<Curve>(lane))return false;
            var owner=EntityManager.GetComponentData<Owner>(lane).m_Owner;
            bool known=laneRefreshStamps.TryGetValue(lane,out var old);
            return UpdateLaneStamp(lane,owner,sampledSpeed??RoadKmh(owner),known,old,out _);
        }
        bool UpdateLaneStamp(Entity lane,Entity owner,int speed,bool known,LaneRefreshStamp old,out LaneRefreshStamp current){
            var curve=EntityManager.GetComponentData<Curve>(lane);curve.m_Bezier=SourceCurve(lane);
            bool car=EntityManager.HasComponent<CarLane>(lane);
            var data=car?EntityManager.GetComponentData<CarLane>(lane):default;
            int laneLimit=car?RoadSignPolicy.LaneKmh(data.m_DefaultSpeedLimit):0;
            var prefab=Prefab(lane);var flags=data.m_Flags;float width=Width(lane);
            var connectionWidths=(flags&CarLaneFlags.SideConnection)!=0?DrivewayWidths(lane):default;
            bool walkSide=SidePedestrianConnection(lane);
            if(!known){
                old.Slot=stampedLanes.Count;stampedLanes.Add(lane);
                stampChecks=System.Math.Min(stampedLanes.Count*2,stampChecks+4);
            }
            bool changed=known&&(old.WalkSide!=walkSide||old.Owner!=owner||old.Prefab!=prefab||(old.Flags&VisualLaneFlags)!=(flags&VisualLaneFlags)||old.Width!=width||!old.ConnectionWidths.Equals(connectionWidths)||old.Speed!=speed||old.LaneLimit!=laneLimit||!Geometry.SameCurve(old.Curve.m_Bezier,curve.m_Bezier));
            if(changed)TestTrace.Event("LANE_DIFF",$"lane={lane} owner={owner} prefabChanged={old.Prefab!=prefab} curveChanged={!Geometry.SameCurve(old.Curve.m_Bezier,curve.m_Bezier)} flagsBefore={old.Flags} flagsAfter={flags} widthBefore={old.Width} widthAfter={width} speedBefore={old.Speed} speedAfter={speed} laneLimitBefore={old.LaneLimit} laneLimitAfter={laneLimit} walkSideBefore={old.WalkSide} walkSideAfter={walkSide}");
            old.Main=!walkSide&&(flags&CarLaneFlags.SideConnection)==0&&(car||EntityManager.HasComponent<PedestrianLane>(lane));
            old.WalkSide=walkSide;old.Curve=curve;old.Owner=owner;old.Prefab=prefab;old.Flags=flags;old.Width=width;old.ConnectionWidths=connectionWidths;old.Speed=speed;old.LaneLimit=laneLimit;current=old;laneRefreshStamps[lane]=old;return changed;
        }
        readonly HashSet<Entity> topologyDirty=new HashSet<Entity>();
        internal bool TrackedStyleOwner(Entity owner)=>ownerShapes.ContainsKey(owner)||records.ContainsKey(owner)||approachRecords.ContainsKey(owner)||approachStopRecords.ContainsKey(owner)||manualRecords.ContainsKey(owner)||curbRecords.ContainsKey(owner)||guideRecords.ContainsKey(owner);
        bool topologyUrgent;
        float dirtySince=-1,dirtyLast;
        EntityQuery changedNodes,changedLanes,staleFlow;
        void CreateRefreshQueries()
        {
            staleFlow=GetEntityQuery(ComponentType.ReadOnly<Lane>(),ComponentType.ReadOnly<Deleted>());
            changedNodes=GetEntityQuery(new EntityQueryDesc{All=new[]{ComponentType.ReadOnly<Node>()},Any=new[]{ComponentType.ReadOnly<Created>(),ComponentType.ReadOnly<Updated>()},None=new[]{ComponentType.ReadOnly<Temp>()}});
            changedLanes=GetEntityQuery(new EntityQueryDesc{All=new[]{ComponentType.ReadOnly<Lane>(),ComponentType.ReadOnly<Owner>()},Any=new[]{ComponentType.ReadOnly<Created>(),ComponentType.ReadOnly<Updated>()},None=new[]{ComponentType.ReadOnly<Temp>(),ComponentType.ReadOnly<GeneratedPaint>(),ComponentType.ReadOnly<ManualUTurnRoute>()}});
        }
        void NoteTopology(Entity owner)
        {
            if((!active&&!pavingActive&&!targetedActive)||owner==Entity.Null||!TrackedStyleOwner(owner)||EntityManager.HasComponent<Temp>(owner)||flowTouched.Contains(owner))return;
            float now=UnityEngine.Time.realtimeSinceStartup;
            TestTrace.Count("topology.notices");if(topologyDirty.Contains(owner))TestTrace.Count("topology.repeatedNotices");
            CancelOwnerWork(owner);CancelApproachWork(owner);
            foreach(var neighbor in TopologyNeighbors(owner)){CancelOwnerWork(neighbor);CancelApproachWork(neighbor);}
            InvalidateFlowNetwork(owner);
            if(topologyDirty.Count==0)dirtySince=now;
            if(topologyDirty.Add(owner)){TestTrace.Event("TOPOLOGY_QUEUED",$"owner={owner}");ClearLinePlans();InvalidateToolPreview();}dirtyLast=now;
        }
        IEnumerable<Entity> DirectRefreshNeighbors(Entity owner){
            if(!EntityManager.Exists(owner))yield break;
            if(EntityManager.HasComponent<Edge>(owner)){var edge=EntityManager.GetComponentData<Edge>(owner);yield return edge.m_Start;yield return edge.m_End;}
            else if(EntityManager.HasBuffer<ConnectedEdge>(owner)){var edges=new List<Entity>();foreach(var e in EntityManager.GetBuffer<ConnectedEdge>(owner,true))if(IsRoad(e.m_Edge))edges.Add(e.m_Edge);foreach(var edge in edges)yield return edge;}
        }
        bool AwaitingTopology(Entity owner){
            if(HoldingMove(owner))return true;
            if(topologyDirty.Count==0||S==null||!S.UpdateEditedRoads)return false;
            if(topologyDirty.Contains(owner))return true;
            foreach(var neighbor in DirectRefreshNeighbors(owner))if(topologyDirty.Contains(neighbor))return true;
            return false;
        }
        readonly HashSet<Entity> changedDrivewayOwners=new HashSet<Entity>(),changedWalkOwners=new HashSet<Entity>();
        readonly HashSet<Entity> retiredMainOwners=new HashSet<Entity>(),newLaneOwners=new HashSet<Entity>(),notifiedOwners=new HashSet<Entity>();
        readonly HashSet<Entity> inspectedTopologyOwners=new HashSet<Entity>();
        void CollectTopology(bool finishMove=false)
        {using(TestTrace.Measure("NetworkRefresh.CollectTopology")){{
            if((!active&&!pavingActive&&!targetedActive)||S==null||!S.UpdateEditedRoads){if(moveHeld)ClearMoveBatch();return;}
            bool ended=PollMoveItDrag(finishMove);
            inspectedTopologyOwners.Clear();retiredMainOwners.Clear();newLaneOwners.Clear();notifiedOwners.Clear();
            void NotifyOnce(Entity owner){if(notifiedOwners.Add(owner))NoteTopology(owner);}
            bool ChangedOnce(Entity owner)=>!HoldingMove(owner)&&ownerShapes.ContainsKey(owner)&&inspectedTopologyOwners.Add(owner)&&OwnerGeometryChanged(owner);
            if(ended)foreach(var owner in moveScope)if(ChangedOnce(owner))NotifyOnce(owner);
            using(var a=dirty.ToEntityArray(Allocator.Temp))foreach(var e in a)if(ChangedOnce(e))NotifyOnce(e);
            using(var a=changedNodes.ToEntityArray(Allocator.Temp))foreach(var e in a)if(ChangedOnce(e))NotifyOnce(e);
            changedDrivewayOwners.Clear();changedWalkOwners.Clear();
            using(var dead=staleFlow.ToEntityArray(Allocator.Temp))foreach(var e in dead){
                if(moveHeld||ended){moveLanes.Remove(e);moveCreated.Remove(e);}
                RetireLaneStamp(e);
            }
            SweepLaneStamps();
            if(refreshRoads.Count!=0)refreshRoads.Clear();
            void VisitLane(Entity e){
                if(!Live(e)||!EntityManager.HasComponent<Owner>(e))return;
                var currentOwner=EntityManager.GetComponentData<Owner>(e).m_Owner;
                bool known=laneRefreshStamps.TryGetValue(e,out var previous);
                if(HoldingMove(currentOwner)||known&&HoldingMove(previous.Owner)){
                    if(known||ownerShapes.ContainsKey(currentOwner)){
                        moveLanes.Add(e);if(!known&&EntityManager.HasComponent<Created>(e))moveCreated.Add(e);
                    }
                    return;
                }
                bool wasSide=known&&(previous.Flags&CarLaneFlags.SideConnection)!=0;
                bool moved=known&&previous.Owner!=currentOwner;
                // Invalidate the old street even when a building now owns the lane.
                if(moved){
                    if(previous.Main)retiredMainOwners.Add(previous.Owner);
                    if(wasSide)changedDrivewayOwners.Add(previous.Owner);
                    if(previous.WalkSide)changedWalkOwners.Add(previous.Owner);
                }
                if(!ownerShapes.ContainsKey(currentOwner)){
                    if(moved)ForgetLaneStamp(e,previous);
                    return;
                }
                // Sample once per road in this collection, never across frames.
                if(!refreshRoads.TryGetValue(currentOwner,out var sample)){
                    sample=(RoadKmh(currentOwner),false);refreshRoads.Add(currentOwner,sample);
                }
                if(!EntityManager.HasComponent<Curve>(e))return;
                bool changed=UpdateLaneStamp(e,currentOwner,sample.Speed,known,previous,out var current);
                bool side=(current.Flags&CarLaneFlags.SideConnection)!=0,walk=current.WalkSide;
                if(!known||changed){
                    if(side||wasSide&&!moved)changedDrivewayOwners.Add(currentOwner);
                    if(EntityManager.HasComponent<PedestrianLane>(e)||known&&previous.WalkSide&&!moved)changedWalkOwners.Add(currentOwner);
                }
                // A rebuilt road may have only lane notifications. Check it once.
                if((!known&&current.Main||known&&(previous.Main!=current.Main||moved&&current.Main))&&ChangedOnce(currentOwner))
                    NotifyOnce(currentOwner);
                if(walk){TestTrace.Count("refresh.building-walk-local");return;}
                if(side)return;
                if(!known&&(EntityManager.HasComponent<Created>(e)||ended&&moveCreated.Contains(e))){
                    if(current.Main){
                        if(newLaneOwners.Add(currentOwner)){RequestApproachStops(currentOwner);EnqueueCrossOnly(currentOwner,false);}
                    }else RefreshSecondaryPaint(currentOwner,e);
                }
                if(!changed||OwnTrafficUpdate(e))return;
                var owner=currentOwner;
                if(current.Main){
                    bool shapeChanged=ChangedOnce(owner);
                    bool semantics=(previous.Flags&VisualLaneFlags)!=(current.Flags&VisualLaneFlags);
                    bool full=semantics||previous.Speed!=sample.Speed;
                    if(previous.Speed!=sample.Speed&&!sample.Notified)FlagUpgradeSigns(owner);
                    if(shapeChanged||full){
                        if(full&&changedOwnerEnds.TryGetValue(owner,out var ends)&&EntityManager.HasComponent<Edge>(owner)){
                            var edge=EntityManager.GetComponentData<Edge>(owner);ends.Add(edge.m_Start);ends.Add(edge.m_End);
                        }
                        if(!sample.Notified){
                            refreshRoads[owner]=(sample.Speed,true);
                            TestTrace.Event("REFRESH_LANE",$"owner={owner} lane={e}");NotifyOnce(owner);
                        }
                    }else TestTrace.Count("refresh.normalizedLaneSkipped");
                }
                else {
                    if(known&&(previous.Owner!=owner||previous.Prefab!=Prefab(e))&&!EntityManager.HasComponent<GeneratedPaint>(e)&&ColorGuideObstacleName(assets.Name(previous.Prefab),out _))QueueColorGuides(previous.Owner);
                    RefreshSecondaryPaint(owner,e);
                }
            }
            using(var a=changedLanes.ToEntityArray(Allocator.Temp))foreach(var e in a){if(ended)moveLanes.Remove(e);VisitLane(e);}
            if(ended){
                foreach(var e in moveLanes)if(EntityManager.HasComponent<Lane>(e))VisitLane(e);
                changedDrivewayOwners.UnionWith(moveDriveways);changedWalkOwners.UnionWith(moveWalks);
                topologyUrgent|=moveScope.Count>0&&topologyDirty.Count>0;ClearMoveBatch();
            }
            foreach(var owner in retiredMainOwners)if(ChangedOnce(owner))NotifyOnce(owner);
            foreach(var owner in changedDrivewayOwners){if(HoldingMove(owner))moveDriveways.Add(owner);else QueueDrivewayEdge(owner);}
            foreach(var owner in changedWalkOwners){if(HoldingMove(owner))moveWalks.Add(owner);else QueueWalkHeight(owner);}
            TickDrivewayEdges();
            float now=UnityEngine.Time.realtimeSinceStartup;
            if(topologyDirty.Count==0||!MarkingPolicy.RefreshDue(now,dirtySince,dirtyLast,topologyUrgent))return;
            var affected=RefreshPolicy.DirectScope(topologyDirty,TopologyNeighbors);
            // A neighbor may receive its geometry before its Updated notification.
            // Preserve such real changes; only unchanged neighbors retain paving.
            bool grew=false;
            foreach(var neighbor in affected)
                if(!HoldingMove(neighbor)&&IsRoad(neighbor)&&!topologyDirty.Contains(neighbor)&&OwnerGeometryChanged(neighbor))grew|=topologyDirty.Add(neighbor);
            if(grew)affected=RefreshPolicy.DirectScope(topologyDirty,TopologyNeighbors);
            ScopeTopologyGuides(affected);
            RefreshTopologyFills(affected);
            TestTrace.Count("topology.flushes");TestTrace.Count("topology.sourceOwners",topologyDirty.Count);
            foreach(var owner in affected)
            {
                if(drawnWork!=null&&drawnWorkOwner==owner){ReleaseManual(owner,"topology-refresh");manualDirty.Add(owner);}
                TestTrace.Count("topology.affectedOwners");TestTrace.Event("TOPOLOGY_SCOPE",$"owner={owner} source={topologyDirty.Contains(owner)}");
                if(!Live(owner)){guideDirty.Remove(owner);ReleaseGuides(owner);}
                else if(EntityManager.HasBuffer<GuideChoice>(owner))guideDirty.Add(owner);
                // Node visuals inherit edge choices: records remain authoritative after those edges vanish.
                if(Live(owner)&&(curbRecords.ContainsKey(owner)||EntityManager.HasBuffer<CurbChoice>(owner)||EntityManager.HasBuffer<GutterChoice>(owner)))EnqueueCurb(owner);
                if(upgradeSignRoads.Contains(owner))manualDirty.Add(owner);
                bool refreshPaving=topologyDirty.Contains(owner)||!IsRoad(owner);
                if(active){if(refreshPaving)Enqueue(owner);else EnqueueMarkings(owner);}
                else if(EntityManager.Exists(owner)){
                    // Nodes inherit choices from connected roads even when a removed
                    // crossing left no generated record to use as a refresh hint.
                    QueueInheritedNodeLines(owner);QueueDetailJoins(owner);
                    if(records.TryGetValue(owner,out var previous)){
                        if(refreshPaving&&(previous.PavingPaint.Count>0||previous.PavingSurfaces.Count>0))EnqueuePaving(owner);
                        if(previous.CenterPaint.Count>0||previous.CenterHidden.Count>0)EnqueueCenterOnly(owner);
                        if(HasEdgeBundles(previous)||previous.EdgePaint.Count>0||previous.EdgeJoins.Count>0||previous.EdgeHidden.Count>0)EnqueueEdgeOnly(owner);
                        if(previous.CrossPaint.Count>0||previous.CrossHidden.Count>0)EnqueueCrossOnly(owner);
                    }
                    if(EntityManager.HasBuffer<ManualDecalChoice>(owner)||EntityManager.HasBuffer<DrawnLineChoice>(owner))manualDirty.Add(owner);
                    if(EntityManager.HasComponent<ApproachChoice>(owner)&&EntityManager.GetComponentData<ApproachChoice>(owner).Enabled)approachPending.Add(owner);
                    if(EntityManager.HasComponent<CenterChoice>(owner)||EntityManager.HasComponent<UTurnChoice>(owner))EnqueueCenterOnly(owner);
                    if(EntityManager.HasComponent<EdgeChoice>(owner))EnqueueEdgeOnly(owner);
                    if(EntityManager.HasComponent<CrosswalkChoice>(owner)){
                        EnqueueCrossOnly(owner);
                        if(EntityManager.HasComponent<Edge>(owner)){var ends=EntityManager.GetComponentData<Edge>(owner);if(affected.Contains(ends.m_Start))EnqueueCrossOnly(ends.m_Start);if(affected.Contains(ends.m_End))EnqueueCrossOnly(ends.m_End);}
                    }
                    if(EntityManager.HasBuffer<NodeSideRoadChoice>(owner)&&EntityManager.HasComponent<Edge>(owner)){
                        var nodeEnds=EntityManager.GetComponentData<Edge>(owner);
                        if(affected.Contains(nodeEnds.m_Start))EnqueuePaving(nodeEnds.m_Start);
                        if(affected.Contains(nodeEnds.m_End))EnqueuePaving(nodeEnds.m_End);
                    }
                    if(refreshPaving&&(HasPavingSelection(owner)||EntityManager.HasBuffer<SideRoadChoice>(owner)||(pavingActive&&EntityManager.HasComponent<Node>(owner))))EnqueuePaving(owner);
                }
            }
            crossingPlans.Clear();crossingSizes.Clear();
            topologyDirty.Clear();changedOwnerEnds.Clear();topologyUrgent=false;dirtySince=-1;
        }}}
    }
}
