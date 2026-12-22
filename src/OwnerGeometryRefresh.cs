using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Game.Prefabs;
using SubLane=Game.Net.SubLane;
using CarLane=Game.Net.CarLane;
using PedestrianLane=Game.Net.PedestrianLane;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 sealed class CompositionShape {
  internal Entity Entity;internal bool Valid;internal NetCompositionData Data;internal CompositionFlags RawFlags;
  internal readonly List<NetCompositionPiece> Pieces=new List<NetCompositionPiece>();
 }
 CompositionShape ReadCompositionShape(Entity entity){
  var result=new CompositionShape{Entity=entity};
  if(!EntityManager.HasComponent<NetCompositionData>(entity)||!EntityManager.HasBuffer<NetCompositionPiece>(entity))return result;
  result.Valid=true;var data=EntityManager.GetComponentData<NetCompositionData>(entity);result.RawFlags=data.m_Flags;result.Data=RefreshPolicy.SurfaceComposition(data);
  // Ignore lighting and LOD metadata, retaining every actual surface field.

  foreach(var source in EntityManager.GetBuffer<NetCompositionPiece>(entity,true)){
   if((source.m_SectionFlags&(NetSectionFlags.Underground|NetSectionFlags.Overhead))!=0)continue;
   var piece=source;piece.m_SectionIndex=0;result.Pieces.Add(piece);
  }return result;
 }
 static bool SameCompositionShapes(List<CompositionShape> a,List<CompositionShape> b){
  if(a.Count!=b.Count)return false;
  for(int i=0;i<a.Count;i++){
   var x=a[i];var y=b[i];if(x.Entity==y.Entity)continue;
   if(!x.Valid||!y.Valid||!x.Data.Equals(y.Data)||x.Pieces.Count!=y.Pieces.Count)return false;
   if(!RefreshPolicy.SameSurfacePieces(x.Pieces,y.Pieces))return false;
  }return true;
 }
 sealed class OwnerShape {
  internal Entity Prefab,EdgeComposition,StartComposition,EndComposition,Start,End;internal float3 Position;
  internal float2 NodeHeading;
  internal Bezier4x3 RoadCurve;
  internal readonly List<EdgeNodeGeometry> StartSurface=new List<EdgeNodeGeometry>(),EndSurface=new List<EdgeNodeGeometry>();
  internal readonly List<Bezier4x3> StartEdges=new List<Bezier4x3>(),EndEdges=new List<Bezier4x3>();
  internal readonly List<CompositionShape> Compositions=new List<CompositionShape>();
  internal readonly List<EdgeNodeGeometry> NodeShapes=new List<EdgeNodeGeometry>();
  internal readonly List<Bezier4x3> Curves=new List<Bezier4x3>();
  internal readonly HashSet<Entity> Connections=new HashSet<Entity>();
  internal readonly List<(CarLaneFlags Flags,bool Reverse,int Limit)> Rules=new List<(CarLaneFlags,bool,int)>();
  internal readonly List<(Bezier4x3 Curve,Entity Prefab,float Width,bool Pedestrian)> Lanes=new List<(Bezier4x3,Entity,float,bool)>();
 }
 readonly Dictionary<Entity,OwnerShape> ownerShapes=new Dictionary<Entity,OwnerShape>();
 void AddShape(OwnerShape s,Segment g){s.Curves.Add(g.m_Left);s.Curves.Add(g.m_Right);}
 void AddShape(OwnerShape s,EdgeNodeGeometry g){s.NodeShapes.Add(g);AddShape(s,g.m_Left);AddShape(s,g.m_Right);s.Curves.Add(g.m_Middle);}
 IEnumerable<Entity> ShapeLanes(Entity owner){
  if(!Live(owner)||!EntityManager.HasBuffer<SubLane>(owner))yield break;
  foreach(var item in EntityManager.GetBuffer<SubLane>(owner,true))if(Live(item.m_SubLane)&&EntityManager.HasComponent<Curve>(item.m_SubLane)&&!EntityManager.HasComponent<ManualUTurnRoute>(item.m_SubLane))yield return item.m_SubLane;
 }
 OwnerShape ReadOwnerShape(Entity owner){using(TestTrace.Measure("OwnerGeometryRefresh.ReadOwnerShape")){
  if(!Live(owner))return null;var s=new OwnerShape{Prefab=Prefab(owner)};
  if(EntityManager.HasComponent<Composition>(owner)){
   var cp=OriginalPavingComposition(owner,EntityManager.GetComponentData<Composition>(owner));s.EdgeComposition=cp.m_Edge;s.StartComposition=cp.m_StartNode;s.EndComposition=cp.m_EndNode;
   // Our private asphalt cut is a render alias, not a native road change.
   if(nativeSideRoadCuts.TryGetValue(owner,out var cut)&&s.EdgeComposition==cut.Composition)s.EdgeComposition=cut.Original;
  }
  foreach(var cp in new[]{s.EdgeComposition,s.StartComposition,s.EndComposition})s.Compositions.Add(ReadCompositionShape(cp));
  if(EntityManager.HasComponent<Curve>(owner)){s.RoadCurve=CurveOf(owner);s.Curves.Add(s.RoadCurve);}
  if(EntityManager.HasComponent<Node>(owner)){
   var node=EntityManager.GetComponentData<Node>(owner);s.Position=node.m_Position;
   s.NodeHeading=NodeStyleRotation.Heading(node.m_Rotation);
  }
  if(EntityManager.HasComponent<Edge>(owner)){var e=EntityManager.GetComponentData<Edge>(owner);s.Start=e.m_Start;s.End=e.m_End;s.Connections.Add(s.Start);s.Connections.Add(s.End);}
  if(EntityManager.HasBuffer<ConnectedEdge>(owner))foreach(var e in EntityManager.GetBuffer<ConnectedEdge>(owner,true)){
   var edge=e.m_Edge;
   if(EntityManager.HasComponent<Game.Tools.EditorContainer>(edge)&&!IsRoad(edge)){
    var asset=EntityManager.GetComponentData<Game.Tools.EditorContainer>(edge).m_Prefab;
    if(World.GetExistingSystemManaged<PrefabSystem>().TryGetPrefab<NetLaneGeometryPrefab>(asset,out var lane)&&lane!=null&&lane.m_PathfindPrefab==null)continue;
   }
   s.Connections.Add(edge);
  }
  if(EntityManager.HasComponent<EdgeGeometry>(owner)){var g=EntityManager.GetComponentData<EdgeGeometry>(owner);AddShape(s,g.m_Start);AddShape(s,g.m_End);s.StartEdges.Add(g.m_Start.m_Left);s.StartEdges.Add(g.m_Start.m_Right);s.EndEdges.Add(g.m_End.m_Left);s.EndEdges.Add(g.m_End.m_Right);}
  if(EntityManager.HasComponent<StartNodeGeometry>(owner)){var g=EntityManager.GetComponentData<StartNodeGeometry>(owner).m_Geometry;AddShape(s,g);s.StartSurface.Add(g);}
  if(EntityManager.HasComponent<EndNodeGeometry>(owner)){var g=EntityManager.GetComponentData<EndNodeGeometry>(owner).m_Geometry;AddShape(s,g);s.EndSurface.Add(g);}
  // Side connections have their own edge-only invalidation; adding a building must not rebuild all road paint.
  bool edgeOwner=EntityManager.HasComponent<Edge>(owner);
  if(EntityManager.HasBuffer<SubLane>(owner)){
   int capacity=System.Math.Min(16,EntityManager.GetBuffer<SubLane>(owner,true).Length);
   s.Lanes.Capacity=capacity;s.Rules.Capacity=capacity;
  }
  foreach(var lane in ShapeLanes(owner)){
   bool car=EntityManager.HasComponent<CarLane>(lane);
   var data=car?EntityManager.GetComponentData<CarLane>(lane):default;
   var flags=data.m_Flags&RefreshPolicy.VisualFlags;
   if((flags&CarLaneFlags.SideConnection)!=0||SidePedestrianConnection(lane)||!car&&!EntityManager.HasComponent<PedestrianLane>(lane))continue;
   var curve=SourceCurve(lane);
   s.Lanes.Add((curve,Prefab(lane),Width(lane),!car));
   bool reverse=car&&edgeOwner&&math.distancesq(curve.a.xz,s.RoadCurve.a.xz)>math.distancesq(curve.d.xz,s.RoadCurve.a.xz);
   s.Rules.Add((flags,reverse,car?RoadSignPolicy.LaneKmh(data.m_DefaultSpeedLimit):0));
  }
  return s;
 }}
 readonly HashSet<Entity> upgradeSignRoads=new HashSet<Entity>();
 void FlagUpgradeSigns(Entity owner){
  if(upgradeSignRoads.Contains(owner)||!IsRoad(owner)||!EntityManager.HasBuffer<ManualDecalChoice>(owner))return;
  foreach(var c in EntityManager.GetBuffer<ManualDecalChoice>(owner,true))
   if(c.AutomaticSign){upgradeSignRoads.Add(owner);return;}
 }
 static bool ChangedRoadUse(OwnerShape before,OwnerShape after){
  if(before.Start!=after.Start||before.End!=after.End||before.Prefab!=after.Prefab||before.Rules.Count!=after.Rules.Count)return true;
  for(int i=0;i<before.Rules.Count;i++)if(!before.Rules[i].Equals(after.Rules[i]))return true;
  return false;
 }
 bool OwnerGeometryChanged(Entity owner){using(TestTrace.Measure("OwnerGeometryRefresh.OwnerGeometryChanged")){
  if(!ownerShapes.ContainsKey(owner))return false;
  var current=ReadOwnerShape(owner);if(current==null){bool existed=ownerShapes.Remove(owner);return existed;}
  bool known=ownerShapes.TryGetValue(owner,out var old);ownerShapes[owner]=current;if(!known)return false;
  bool Changed(string reason){
   if(reason=="composition"||ChangedRoadUse(old,current))FlagUpgradeSigns(owner);
   if(TryTranslateHeight(owner,old,current)){RememberChangedEnds(owner,old,current);foreach(var node in TopologyNeighbors(owner))NoteTopology(node);return false;}
   RememberChangedEnds(owner,old,current);
   if(SameHorizontalOwner(old,current)){
    TestTrace.Count("refresh.heightOnly");TestTrace.Event("HEIGHT_ONLY",$"owner={owner} originalReason={reason}");
   }
   return TraceRefresh(owner,reason);
  }
  if(ReorientNodeChoices(owner,old.NodeHeading,current.NodeHeading))return TraceRefresh(owner,"node-rotation");
  if(old.Prefab!=current.Prefab)return Changed("prefab");
  if(!SameCompositionShapes(old.Compositions,current.Compositions)){
   for(int ci=0;ci<current.Compositions.Count;ci++){
    var before=old.Compositions[ci];var after=current.Compositions[ci];
    if(SameCompositionShapes(new List<CompositionShape>{before},new List<CompositionShape>{after}))continue;
    HitchTrace.Composition(owner.ToString(),ci,CaptureFields.Fields(before.RawFlags),CaptureFields.Fields(after.RawFlags));
    TestTrace.Event("COMPOSITION_DIFF",$"owner={owner} index={ci} dataChanged={!before.Data.Equals(after.Data)} piecesChanged={!RefreshPolicy.SameSurfacePieces(before.Pieces,after.Pieces)} oldFlags={CaptureFields.Fields(before.RawFlags)} newFlags={CaptureFields.Fields(after.RawFlags)} old={CaptureFields.Fields(before.Data)} new={CaptureFields.Fields(after.Data)} oldPieces={before.Pieces.Count} newPieces={after.Pieces.Count}");
    for(int pi=0;pi<System.Math.Max(before.Pieces.Count,after.Pieces.Count);pi++){
     if(pi<before.Pieces.Count&&pi<after.Pieces.Count&&before.Pieces[pi].Equals(after.Pieces[pi]))continue;
     TestTrace.Event("COMPOSITION_PIECE_DIFF",$"owner={owner} composition={ci} index={pi} old={(pi<before.Pieces.Count?CaptureFields.Fields(before.Pieces[pi]):"absent")} new={(pi<after.Pieces.Count?CaptureFields.Fields(after.Pieces[pi]):"absent")}");
    }
   }
   return Changed("composition");
  }
  if(old.Start!=current.Start||old.End!=current.End||math.distancesq(old.Position,current.Position)>.000001f||!old.Connections.SetEquals(current.Connections))return Changed("position/connections");
  if(old.Curves.Count!=current.Curves.Count||old.Lanes.Count!=current.Lanes.Count)return Changed("curve/lane-count");
  if(old.NodeShapes.Count!=current.NodeShapes.Count)return Changed("node-count");
  for(int i=0;i<old.NodeShapes.Count;i++)if(!RefreshPolicy.SameNodeSurface(old.NodeShapes[i],current.NodeShapes[i])){TestTrace.Event("NODE_SHAPE_DIFF",$"owner={owner} index={i} old={TraceNodeSurface(old.NodeShapes[i])} new={TraceNodeSurface(current.NodeShapes[i])}");return Changed("node-shape");}
  for(int i=0;i<old.Curves.Count;i++)if(!Geometry.SameCurve(old.Curves[i],current.Curves[i]))return Changed("curve");
  if(!RefreshPolicy.SameLanes(old.Lanes,current.Lanes,old.Rules,current.Rules)){
   // Same geometry and different per-lane rules affect both approaches. No height
   // translation or endpoint projection is needed, including for mixed speed limits.
   if(RefreshPolicy.SameLanes(old.Lanes,current.Lanes)){
    FlagUpgradeSigns(owner);RememberChangedEnds(owner,old,current,true);
    return TraceRefresh(owner,"lane-rules");
   }
   if(TestTrace.Active)for(int i=0;i<System.Math.Max(old.Lanes.Count,current.Lanes.Count);i++){
    string before=i<old.Lanes.Count?TraceShapeLane(old.Lanes[i]):"absent",after=i<current.Lanes.Count?TraceShapeLane(current.Lanes[i]):"absent";
    if(before!=after)TestTrace.Event("OWNER_LANE_DIFF",$"owner={owner} index={i} old={before} new={after}");
   }
   return Changed("lanes");
  }
  // Private native pavement aliases must be rebound when the game swaps compositions.
  if((old.EdgeComposition!=current.EdgeComposition||old.StartComposition!=current.StartComposition||old.EndComposition!=current.EndComposition)&&nativePavingBindings.ContainsKey(owner))EnqueuePaving(owner);
  return false;
 }}
 static bool SameHorizontalOwner(OwnerShape a,OwnerShape b){
  if(a.Start!=b.Start||a.End!=b.End||a.Prefab!=b.Prefab||!a.Connections.SetEquals(b.Connections)||!SameCompositionShapes(a.Compositions,b.Compositions)||
   math.distancesq(a.Position.xz,b.Position.xz)>.000001f||a.Curves.Count!=b.Curves.Count||a.NodeShapes.Count!=b.NodeShapes.Count)return false;
  for(int i=0;i<a.Curves.Count;i++)if(!RenderReusePolicy.Horizontal(a.Curves[i],b.Curves[i]))return false;
  for(int i=0;i<a.NodeShapes.Count;i++){
   var x=a.NodeShapes[i];var y=b.NodeShapes[i];
   if(!x.m_SyncVertexTargetsLeft.Equals(y.m_SyncVertexTargetsLeft)||!x.m_SyncVertexTargetsRight.Equals(y.m_SyncVertexTargetsRight)||math.abs(x.m_MiddleRadius-y.m_MiddleRadius)>.001f)return false;
  }
  var lanesA=new List<(Bezier4x3,Entity,float,bool)>();var lanesB=new List<(Bezier4x3,Entity,float,bool)>();
  foreach(var lane in a.Lanes){var c=lane.Curve;c.a.y=c.b.y=c.c.y=c.d.y=0;lanesA.Add((c,lane.Prefab,lane.Width,lane.Pedestrian));}
  foreach(var lane in b.Lanes){var c=lane.Curve;c.a.y=c.b.y=c.c.y=c.d.y=0;lanesB.Add((c,lane.Prefab,lane.Width,lane.Pedestrian));}
  return RefreshPolicy.SameLanes(lanesA,lanesB,a.Rules,b.Rules);
 }
 bool TraceRefresh(Entity owner,string reason){TestTrace.Count("refresh.reason."+reason);TestTrace.Event("REFRESH_REASON",$"owner={owner} reason={reason}");return true;}
 static string TraceNodeSurface(EdgeNodeGeometry g)=>$"ll={TraceShapeCurve(g.m_Left.m_Left)} lr={TraceShapeCurve(g.m_Left.m_Right)} rl={TraceShapeCurve(g.m_Right.m_Left)} rr={TraceShapeCurve(g.m_Right.m_Right)} middle={TraceShapeCurve(g.m_Middle)} syncLeft={g.m_SyncVertexTargetsLeft} syncRight={g.m_SyncVertexTargetsRight} radius={g.m_MiddleRadius}";
 static string TraceShapeCurve(Bezier4x3 c)=>$"[{c.a};{c.b};{c.c};{c.d}]";
 static string TraceShapeLane((Bezier4x3 Curve,Entity Prefab,float Width,bool Pedestrian) lane)=>$"prefab={lane.Prefab} width={lane.Width} pedestrian={lane.Pedestrian} a={lane.Curve.a} b={lane.Curve.b} c={lane.Curve.c} d={lane.Curve.d}";
 void ObserveOwnerShape(Entity owner){
  if(HoldingMove(owner)&&ownerShapes.ContainsKey(owner))return;
  var shape=ReadOwnerShape(owner);if(shape==null)return;
  if(ownerShapes.TryGetValue(owner,out var previous)&&ReorientNodeChoices(owner,previous.NodeHeading,shape.NodeHeading))InvalidateToolPreview();
  ownerShapes[owner]=shape;
  if(EntityManager.HasComponent<Edge>(owner)){var edge=EntityManager.GetComponentData<Edge>(owner);foreach(var node in new[]{edge.m_Start,edge.m_End})if(!ownerShapes.ContainsKey(node)){var baseline=ReadOwnerShape(node);if(baseline!=null)ownerShapes[node]=baseline;}}
  int? ownerSpeed=null;
  foreach(var lane in ShapeLanes(owner)){
   if(!EntityManager.HasComponent<Lane>(lane)||!EntityManager.HasComponent<Game.Common.Owner>(lane)||laneRefreshStamps.ContainsKey(lane))continue;
   if(EntityManager.GetComponentData<Game.Common.Owner>(lane).m_Owner!=owner){LaneGeometryChanged(lane);continue;}
   if(!ownerSpeed.HasValue)ownerSpeed=RoadKmh(owner);
   LaneGeometryChanged(lane,ownerSpeed.Value);
  }
 }
}}


