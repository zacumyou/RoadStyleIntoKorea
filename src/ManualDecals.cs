using System.Collections.Generic;
using Colossal.Serialization.Entities;
using Game.Common;
using Game.Net;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  internal static readonly string[] ManualArrowSymbols={"Straight","Left","Right","StraightLeft","StraightRight","LeftRight","StraightLeftRight","DiagonalLeft","DiagonalRight","LeftUTurn","NoLeft","NoRight","NoStraight","NoUTurn"};
  internal int HumpBrush;internal void CycleHump(){HumpBrush=1-HumpBrush;}
  internal int ManualArrowBrush;internal void CycleManualArrow(){ManualArrowBrush=(ManualArrowBrush+1)%ManualArrowSymbols.Length;}
  readonly HashSet<Entity> manualDirty=new HashSet<Entity>();
  readonly Dictionary<Entity,Record> manualRecords=new Dictionary<Entity,Record>();
  readonly List<ManualDecalChoice> manualHoverChoices=new List<ManualDecalChoice>(),manualHoverBatch=new List<ManualDecalChoice>();
  List<Geometry.Arc> manualPreviewStopCenters;Entity manualPreviewRoad;int manualPreviewRevision=-1;List<Drive> manualPreviewDrives;Geometry.Arc manualPreviewCenter;
  void ManualPose(Entity road,ManualDecalChoice choice,out float3 p,out float3 f){if(choice.NodePlacement){p=EntityManager.GetComponentData<Node>(road).m_Position+choice.LocalPosition;f=math.normalizesafe(choice.Direction,new float3(0,0,1));return;}var c=CurveOf(road);f=Geometry.Tangent(c,choice.T);p=Geometry.Position(c,choice.T)+Geometry.Left(f)*choice.Offset+new float3(0,choice.Height,0);if(choice.Kind==ManualDecalChoice.Modular&&choice.SignAlong!=0)p+=math.normalizesafe(new float3(f.x,0,f.z))*choice.SignAlong;if(choice.Reverse)f=-f;if(choice.Kind==2)p+=f*(ArrowPolicy.ReferenceFront-ArrowBounds(ManualArrowSymbols[choice.Symbol]).y);}
  string ManualAsset(Entity road,ManualDecalChoice c)=>c.Kind==ManualDecalChoice.BridgeJoint?"CSKRBridgeFingerJoint1p2mNetLane":c.Kind==8?(c.Symbol==0?"CSKRSpeedHumpClean3p8mNetLane":"CSKRSpeedHumpWorn3p8mNetLane"):c.Kind>=5?RoadSignAsset(road,c):c.Kind==1?"NA Car Stop Line":c.Kind==2?AssetCatalog.Arrow(ManualArrowSymbols[c.Symbol]):c.Kind==3?AssetCatalog.Arrow("UTurn"):AssetCatalog.Diamond;
  float ManualHalf(Entity road,ManualDecalChoice c)=>c.Kind==ManualDecalChoice.BridgeJoint?.3f:c.Kind==8?1.8f:c.Kind==1?.25f:DecalHalfLength(assets.Get(ManualAsset(road,c)),c.Kind==2?3.8f:2.8f);
  bool ManualWarningClear(Entity road,ManualDecalChoice warning,List<ManualDecalChoice> choices){
   ManualPose(road,warning,out var p,out var forward);float half=ManualHalf(road,warning);if(!SecondarySpaceOnRoad(road,p,half))return false;
   foreach(var a in choices)if(a.Kind==2){ManualPose(road,a,out var ap,out var af);if(math.abs(math.dot(af,forward))<.8f||math.abs(math.dot(ap-p,Geometry.Left(forward)))>1.5f)continue;
    if(!ArrowPolicy.SecondaryClear(math.dot(p-ap,af),half,new List<ArrowPolicy.Occupied>{new ArrowPolicy.Occupied(0,ManualHalf(road,a))}))return false;}
   return true;
  }
  internal bool ManualDecalTool(Entity road,float3 hit,int kind,Game.Rendering.OverlayRenderSystem.Buffer overlay,bool apply,bool reset,bool allLanes,bool reverseShared=false,bool freeSign=false,SocketPick socket=default){
   if(!IsRoad(road)||!CachedAssetsReady())return false;
   if(kind==ManualDecalChoice.Modular)return ModularTool(road,hit,overlay,apply,reset,freeSign,socket);
   if(kind==ManualDecalChoice.Chevron)return ChevronTool(road,hit,overlay,apply,reset);
   if(kind==ManualDecalChoice.BridgeJoint)return BridgeJointTool(road,hit,overlay,apply,reset);
   bool transverse=kind==8;
   bool bothDirections=transverse&&allLanes;if(transverse)allLanes=true;
   var choices=manualHoverChoices;choices.Clear();if(EntityManager.HasBuffer<ManualDecalChoice>(road))foreach(var c in EntityManager.GetBuffer<ManualDecalChoice>(road,true))choices.Add(c);
   int picked=-1;float best=16;
   for(int i=0;i<choices.Count;i++)if(choices[i].Kind==kind){ManualPose(road,choices[i],out var p,out var f);float d=math.distancesq(p,hit);if(transverse){var delta=hit-p;float lateral=math.max(0,math.abs(math.dot(delta,Geometry.Left(f)))-choices[i].Width*.5f);d=math.pow(math.dot(delta,f),2)+lateral*lateral+delta.y*delta.y;}if(d<best){best=d;picked=i;}}
   if(manualPreviewRoad!=road||manualPreviewRevision!=toolRevision){manualPreviewRoad=road;manualPreviewRevision=toolRevision;manualPreviewDrives=Drives(Lanes(road),true);manualPreviewCenter=new Geometry.Arc(CurveOf(road));manualPreviewStopCenters=StopBarCenters(road,Lanes(road));}
   Drive nearest=null;float distance=float.MaxValue;float3 point=default,forward=default;
   foreach(var drive in manualPreviewDrives){drive.Arc.Nearest(hit,out var p,out var direction);float d=math.distancesq(p,hit);if(d<distance){distance=d;nearest=drive;point=p;forward=direction;}}
   if(nearest!=null&&reverseShared&&(EntityManager.GetComponentData<CarLane>(nearest.Entity).m_Flags&CarLaneFlags.Twoway)!=0)forward=-forward;
   if(kind==6&&nearest!=null&&distance<=math.pow(nearest.Width*.5f+1,2))
    SnapTextRow(road,nearest,ref point,ref forward);
   bool valid=nearest!=null&&distance<=math.pow(nearest.Width*.5f+1,2);if(!valid&&picked<0)return false;
   var candidate=default(ManualDecalChoice);
   if(nearest!=null){var center=manualPreviewCenter;float t=center.Nearest(point);var basePoint=Geometry.Position(center.Curve,t);var direction=Geometry.Tangent(center.Curve,t);
    candidate=new ManualDecalChoice{Kind=kind,Symbol=kind==8?HumpBrush:kind==5?SpeedBrush:kind==6?TextBrush:ManualArrowBrush,T=t,Offset=math.dot(point-basePoint,Geometry.Left(direction)),Height=point.y-basePoint.y,Width=nearest.Width,Reverse=math.dot(forward,direction)<0};}
   if(kind==5||kind==6){string asset=ManualAsset(road,candidate);valid=valid&&RoadSignReady(asset);SignHover=(kind==5?RoadKmh(road)+" km/h":"")+(valid?"":" · 에셋 없음 / Unavailable");}
   if(transverse){
    var asset=assets.Get(ManualAsset(road,candidate));
    bool available=asset!=Entity.Null&&EntityManager.HasComponent<Game.Prefabs.NetLaneGeometryData>(asset);
    if(!available)Status="방지턱 NetLane 없음 / Speed hump NetLane unavailable";
    valid=valid&&available;
   }
   var batch=manualHoverBatch;batch.Clear();if(valid)batch.Add(candidate);
   if(valid&&allLanes)foreach(var drive in manualPreviewDrives){
    if(!transverse&&!bothDirections&&(EntityManager.GetComponentData<CarLane>(drive.Entity).m_CarriagewayGroup&255)!=(EntityManager.GetComponentData<CarLane>(nearest.Entity).m_CarriagewayGroup&255))continue;
    var planeNormal=ManualPlacementPolicy.IntersectionNormal(forward,drive.Arc.Direction(drive.Arc.Length*.5f),bothDirections);
    if(drive==nearest||!drive.Arc.IntersectPlane(point,planeNormal,out float at)||at<0||at>drive.Arc.Length)continue;
    var f=drive.Arc.Direction(at);var p=drive.Arc.At(at);if(transverse&&math.abs(math.dot(forward,f))<.8f)continue;if(bothDirections?math.abs(p.y-point.y)>2:!ManualPlacementPolicy.SameDirection(forward,point,f,p))continue;
    var center=manualPreviewCenter;float t=center.Nearest(p);var origin=Geometry.Position(center.Curve,t);var direction=Geometry.Tangent(center.Curve,t);
    var choice=new ManualDecalChoice{Kind=kind,Symbol=kind==8?HumpBrush:kind==5?SpeedBrush:kind==6?TextBrush:ManualArrowBrush,T=t,Offset=math.dot(p-origin,Geometry.Left(direction)),Height=p.y-origin.y,Width=drive.Width,Reverse=math.dot(f,direction)<0};
    if(batch.Exists(c=>math.abs(c.Offset-choice.Offset)<.5f&&math.abs(c.T-choice.T)<.005f))continue;batch.Add(choice);
   }
   if(valid&&allLanes&&(kind==1||transverse)){
    // One persisted bar spans the selected carriageway, including empty strips
    // between driving lanes. Independent lane choices used to leave holes.
    candidate=ManualPlacementPolicy.ContinuousStop(batch,candidate);if(transverse)candidate=FitHumpBoundaries(road,candidate,batch);batch.Clear();batch.Add(candidate);
   }
   batch.RemoveAll(c=>(c.Kind==5||c.Kind==6)&&!RoadSignReady(ManualAsset(road,c)));
   foreach(var choice in batch)DrawManualPreview(road,choice,overlay,new Color(.1f,.85f,1,.8f));
   var preview=picked>=0?choices[picked]:candidate;
   if(picked>=0)DrawManualPreview(road,preview,overlay,new Color(1,.65f,.15f,.9f));
   if(reset){if(picked<0)return false;var selected=choices[picked];localStyleCommands.Enqueue(()=>{if(!Live(road)||!EntityManager.HasBuffer<ManualDecalChoice>(road))return;var b=EntityManager.GetBuffer<ManualDecalChoice>(road);for(int i=b.Length-1;i>=0;i--)if(b[i].Kind==selected.Kind&&math.abs(b[i].T-selected.T)<.0001f&&math.abs(b[i].Offset-selected.Offset)<.001f){b.RemoveAt(i);break;}MarkUserWork(road);manualDirty.Add(road);});return true;}
   if(apply&&valid){
    var placements=batch.ToArray(); // Immutable click snapshot while the pointer keeps moving.
    localStyleCommands.Enqueue(()=>{if(!IsRoad(road))return;if(!EntityManager.HasBuffer<ManualDecalChoice>(road))EntityManager.AddBuffer<ManualDecalChoice>(road);var b=EntityManager.GetBuffer<ManualDecalChoice>(road);
     if(allLanes&&(kind==1||transverse))for(int i=b.Length-1;i>=0;i--)if(b[i].Kind==kind&&(bothDirections||b[i].Reverse==candidate.Reverse)&&math.abs(b[i].T-candidate.T)<.005f&&math.abs(b[i].Offset-candidate.Offset)<=candidate.Width*.5f)b.RemoveAt(i);
     foreach(var choice in placements){int replace=-1;for(int i=0;i<b.Length;i++)if(b[i].Kind==choice.Kind&&math.abs(b[i].T-choice.T)<.005f&&math.abs(b[i].Offset-choice.Offset)<.5f){replace=i;break;}
     if(replace>=0)b[replace]=choice;else b.Add(choice);}MarkUserWork(road);manualDirty.Add(road);targetedActive=true;});}
   return true;
  }
  void DrawManualPreview(Entity road,ManualDecalChoice preview,Game.Rendering.OverlayRenderSystem.Buffer overlay,Color color){
   ManualPose(road,preview,out var pos,out var facing);float half=ManualHalf(road,preview);var left=Geometry.Left(facing);
   if(ManualDecalChoice.IsTransverse(preview.Kind)){overlay.DrawCurve(color,ManualPlacementPolicy.StopLine(pos,facing,preview.Width),2*half);}
   else if(preview.Kind==1){foreach(var bar in StopCenterPolicy.ClearBar(ManualPlacementPolicy.StopLine(pos,facing,preview.Width),manualPreviewStopCenters))overlay.DrawCurve(color,bar,.35f);}
   else {overlay.DrawCurve(color,Geometry.Line(pos-facing*half,pos+facing*half),.2f);overlay.DrawCurve(color,Geometry.Line(pos+facing*half,pos+facing*(half-1)+left*.7f),.2f);overlay.DrawCurve(color,Geometry.Line(pos+facing*half,pos+facing*(half-1)-left*.7f),.2f);}
  }
  void ReleaseManual(Entity road,string reason="release"){CancelDrawnWork(road,reason);if(!manualRecords.TryGetValue(road,out var r))return;ReleaseSockets(road,r);ReleaseFillVisuals(r);foreach(var surface in r.PavingSurfaces)surface.Dispose();r.PavingSurfaces.Clear();BeginPaintRetirement();try{foreach(var e in r.Paint)RetirePaint(e,road);}finally{EndPaintRetirement();}foreach(var e in r.Hidden)RestoreHidden(e,r);manualRecords.Remove(road);}
  void ClearManual(){upgradeSignRoads.Clear();signDeleteCandidates.Clear();bridgeHoverArc=null;CancelDrawnWork(drawnWorkOwner,"clear");manualDeferredScratch.Clear();colorManualChoices.Clear();nodeManualPreview=Entity.Null;nodeManualRevision=-1;nodeManualDrives=null;EndLineEdit();detailSnapRoad=Entity.Null;detailSnapRegion=null;detailSnapRevision=-1;detailSnapOffsets.Clear();humpBoundsRoad=Entity.Null;humpBoundsRevision=-1;humpBounds.Clear();dividerPreviewRoad=Entity.Null;dividerPreview=null;manualDirty.Clear();foreach(var road in new List<Entity>(manualRecords.Keys))ReleaseManual(road);manualPreviewRoad=Entity.Null;manualPreviewRevision=-1;}
  bool TickManualCore(Entity road){using(TestTrace.Measure("ManualDecals.TickManual")){{
   // Keep the queued selection and existing visuals until assets are ready.
   if(Live(road)&&!CachedAssetsReady())return false;
   using(TestTrace.Measure("Sync.ManualDecals"))EntityManager.CompleteAllTrackedJobs();manualDirty.Remove(road);ConsumeDeferredLoad(road,64);TraceUserWorkStart(road);
   bool upgraded=upgradeSignRoads.Remove(road);
   if(StyleBlocked(road)){ReleaseManual(road);return true;}
   if(upgraded&&IsRoad(road)){
    bool speedFallback=!EntityManager.HasComponent<ApproachChoice>(road)||!EntityManager.GetComponentData<ApproachChoice>(road).SuppressRoadSigns;
    ApplyTrafficSigns(road,Entity.Null,speedFallback,true);
   }
   if(TryReuseManualDecals(road))return true;ReleaseManual(road);
   if(Live(road)&&EntityManager.HasComponent<Node>(road)){try{if(!ownerShapes.ContainsKey(road))ObserveOwnerShape(road);BuildDetailJoins(road);BuildNodeManual(road);BuildDrawnLines(road);}catch(System.Exception traceError){TestTrace.Event("ERROR", "ManualDecals.cs "+traceError);ReleaseManual(road);}return true;}
   QueueDetailJoins(road);
   if(!IsRoad(road)){if(GuideRoad(road)){try{BuildDrawnLines(road);ObserveOwnerShape(road);}catch(System.Exception traceError){TestTrace.Event("ERROR", "ManualDecals.cs "+traceError);ReleaseManual(road);}}return true;}
     var choices=new List<ManualDecalChoice>();if(EntityManager.HasBuffer<ManualDecalChoice>(road))foreach(var c in EntityManager.GetBuffer<ManualDecalChoice>(road,true))if(c.Kind>0)choices.Add(c);
     if(choices.Count==0){BuildDrawnLines(road);if(drawnWork==null)ReconcileDecalSpacing(road,false);return true;}
   var record=new Record();manualRecords[road]=record;List<Geometry.Arc> centers=null;SidewalkFootprint humpSurface=null;bool humpSurfaceRead=false;
   Geometry.Arc jointArc=null;List<float> joints=null;
   try{PaintManualDividers(road,record,choices);ManualStopDividers(road,record,choices);HideNearbyAutomaticStops(road,record,choices);foreach(var choice in choices){
    if(choice.Kind==ManualDecalChoice.Modular){PaintModular(road,record,choice);continue;}
    if(choice.Kind==ManualDecalChoice.ChevronGap)continue;
    if(choice.Kind==ManualDecalChoice.Chevron){PaintChevrons(road,record,choice,choices);continue;}
    if(choice.Kind==7)continue;if(choice.Kind==9||choice.Kind==10){PaintSidewalkDetail(road,record,choice);continue;}
    if(choice.Kind==ManualDecalChoice.BridgeJoint){
     // Legacy placements may store one half per direction. Refit after road upgrades and preset transfer.
     if(jointArc==null){jointArc=new Geometry.Arc(CurveOf(road));joints=new List<float>();}
     float station=jointArc.Distance(choice.T);
     if(joints.Exists(previous=>BridgeJointGeometry.Same(previous,station)))continue;
     var joint=assets.Get(ManualAsset(road,choice));
     if(joint==Entity.Null||!BridgeSpan(road,choice.T,out var section))continue;
     joints.Add(station);
     PaintRoadHeightLane(road,record,joint,section);
     continue;
    }
    ManualPose(road,choice,out var p,out var f);var prefab=assets.Get(ManualAsset(road,choice));if(prefab==Entity.Null)continue;
    if(ManualDecalChoice.IsTransverse(choice.Kind)){
     if(!humpSurfaceRead){humpSurface=RedRoadSurface(road);humpSurfaceRead=true;}
     var curve=ManualPlacementPolicy.StopLine(p,f,choice.Width);
     float? HumpHeight(float3 point)=>humpSurface!=null&&humpSurface.TryHeight(point,out float y,2)?(float?)y:null;
     if(humpSurface!=null)curve=DrawnLinePolicy.FollowSurface(curve,HumpHeight);
     // Preserve the full transverse hump mesh; only its height/render mode changes.
     PaintRoadHeightLane(road,record,prefab,curve);
    }
    else if(choice.Kind==1){if(centers==null)centers=StopBarCenters(road,Lanes(road));foreach(var bar in StopCenterPolicy.ClearBar(ManualPlacementPolicy.StopLine(p,f,choice.Width),centers))PaintLane(road,record,prefab,bar);}
    else PaintObject(road,record,prefab,new Game.Objects.Transform(p,quaternion.LookRotationSafe(f,new float3(0,1,0))));
   }BuildDrawnLines(road);}catch(System.Exception traceError){TestTrace.Event("ERROR", "ManualDecals.cs "+traceError);ReleaseManual(road);}
   if(drawnWork==null){ReconcileDecalSpacing(road,false);ObserveOwnerShape(road);}return true;
  }}}
 }
}

