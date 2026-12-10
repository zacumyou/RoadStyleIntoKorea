using System;
using System.Collections.Generic;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Game.Rendering;
using Unity.Entities;
using Unity.Collections;
using Unity.Mathematics;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  readonly WorkQueue<Action> bridgeCommands=new WorkQueue<Action>();
  sealed class BridgeResult {public string id,tool,error;public double handlerMs,queueDelayMs;public double? queueDrainMs;internal System.Diagnostics.Stopwatch Clock;}
  readonly List<BridgeResult> bridgeResults=new List<BridgeResult>();
  readonly HashSet<Entity> bridgeObserved=new HashSet<Entity>();
  internal bool TestBusy=>FillPreviewBusy||drawnWork!=null||localStyleCommands.Count>0||manualDirty.Count>0||pending.Count>0||topologyDirty.Count>0||HasStyleLoadWork()||ownerWork.Count>0||flowPlans.Count>0||nativeCrossingRequests.Count>0||nativeCrossingWaiting.Count>0||nativePavingWaiting.Count>0||walkDirty.Count>0||bridgeCommands.Count>0;
  internal int TestPending=>pending.Count+localStyleCommands.Count+bridgeCommands.Count+manualDirty.Count+guideDirty.Count+curbDirty.Count+approachPending.Count+topologyDirty.Count;
  void TickBridgeCommands(){
   if(bridgeResults.Count!=0&&!TestBusy)foreach(var result in bridgeResults)if(!result.queueDrainMs.HasValue)result.queueDrainMs=result.Clock.Elapsed.TotalMilliseconds;
   if(bridgeCommands.Count==0||!ready)return;
   EntityManager.CompleteAllTrackedJobs();bridgeCommands.Dequeue()();
  }
  // Called only by CityBridge's lease/scene/deadline guarded, fixed adapter.
  int TestSurfacePaint(Entity owner){int count=0;foreach(var map in new[]{records,approachRecords})if(map.TryGetValue(owner,out var record))foreach(var e in record.Paint)if(Live(e)&&assets.Name(Prefab(e))==AssetCatalog.BoundaryCrack)count++;return count;}
  object TestFillChoices(Entity owner){var result=new List<object>();foreach(var c in PresetBuffer<DrawnLineChoice>(owner))result.Add(new{style=c.Style,group=c.Group,fillGroup=c.FillGroup,fillMode=c.FillMode,spacing=c.FillSpacing,strokeWidth=PolygonFillGeometry.NormalizeWidth(c.FillWidth),mirror=c.FillMirror,angle=c.FillAngle,curve=new[]{TestPoint(c.Local.a),TestPoint(c.Local.b),TestPoint(c.Local.c),TestPoint(c.Local.d)}});return result;}
  object TestFillRendering(Entity owner){
   var result=new List<object>();var recordsToRead=new List<Record>();if(manualRecords.TryGetValue(owner,out var record))recordsToRead.Add(record);if(fillEditVisual!=null)recordsToRead.Add(fillEditVisual);
   foreach(var r in recordsToRead)foreach(var fill in r.Fills){var areas=new List<object>();foreach(var item in fill.Areas)if(item.Owner==owner){bool live=Live(item.Entity);areas.Add(new{index=item.Entity.Index,version=item.Entity.Version,audit=live?FillSurfaceAudit(item.Entity):null,live,pending=item.Entity==Entity.Null,triangles=live&&EntityManager.HasBuffer<Game.Areas.Triangle>(item.Entity)?EntityManager.GetBuffer<Game.Areas.Triangle>(item.Entity,true).Length:0,nodes=item.Points.Length});}
    result.Add(new{group=fill.Group,preview=r==fillEditVisual,nativeLines=fill.Lines.Paint.Count,nativeAreas=areas});
   }return result;
  }
  static float[] TestPoint(float3 p)=>new[]{p.x,p.y,p.z};
  public string RoadStyleTest(string json){
   var a=JObject.Parse(json);string action=(string)a["action"]??"state";
   if(action=="compatibility"){if(a["enabled"]!=null){if(a["enabled"].Type!=JTokenType.Boolean)throw new ArgumentException("enabled must be boolean");S.TLIKCompatibility=(bool)a["enabled"];}return JsonConvert.SerializeObject(new{available=TrafficLightCompatibility.Available,enabled=S.TLIKCompatibility});}
   if(action=="catalog"){
    var list=new List<string>();var ps0=World.GetExistingSystemManaged<PrefabSystem>();
    using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<RoadData>(),ComponentType.ReadOnly<PrefabData>()))using(var es=q.ToEntityArray(Allocator.Temp))foreach(var e in es)if(ps0.TryGetPrefab<PrefabBase>(e,out var p))list.Add(p.name);
    return JsonConvert.SerializeObject(new{roads=list});
   }
   if(action=="fixture"){
    var f=World.GetExistingSystemManaged<RoadTestFixture>();string op=(string)a["op"]??"state";
    if(op=="cancel")World.GetExistingSystemManaged<Game.Tools.ToolSystem>().activeTool=World.GetExistingSystemManaged<Game.Tools.DefaultToolSystem>();else if(op=="preview")f.Prepare((JArray)a["roads"]);else if(op=="commit")f.Commit();else if(op!="state")throw new ArgumentException("Unknown fixture operation");
    return JsonConvert.SerializeObject(new{state=f.State,errors=f.Errors,details=f.ErrorDetails,edges=f.PreviewEdges});
   }
   if(action=="ui")return World.GetExistingSystemManaged<RoadMenuUI>().TestUI(a);
   if(action=="presets")return PresetStateJson();
   if(action=="target"){
    var e=new Entity{Index=(int)a["index"],Version=(int)a["version"]};
    if(!bridgeObserved.Contains(e)||!LocalStyleTarget(e))throw new ArgumentException("Observe a live road/node first");
    var points=new List<object>();if(SafeNode(e))foreach(var c in GuideCandidates(e))points.Add(new{start=TestPoint(c.Paint.a),end=TestPoint(c.Paint.d)});
    var paints=new List<object>();if(records.TryGetValue(e,out var diagnosticRecord))foreach(var paint in diagnosticRecord.Paint){bool live=Live(paint);paints.Add(new{index=paint.Index,live,prefab=live?assets.Name(Prefab(paint)):null,curve=live&&EntityManager.HasComponent<Curve>(paint)?new[]{TestPoint(CurveOf(paint).a),TestPoint(CurveOf(paint).d)}:null,category=diagnosticRecord.CenterPaint.Contains(paint)?"center":diagnosticRecord.EdgePaint.Contains(paint)?"edge":diagnosticRecord.CrossPaint.Contains(paint)?"cross":"other"});}
    return JsonConvert.SerializeObject(new{fillChoices=TestFillChoices(e),fillRendering=TestFillRendering(e),fillEditor=new{editing=FillEditing,busy=FillPreviewBusy,mode=LineFillMode,spacing=LineFillSpacing,strokeWidth=LineFillWidth,mirror=LineFillMirror,angle=LineFillAngle,hint=LineFillHint},fillMeshes=manualRecords.TryGetValue(e,out var fm)?fm.PavingSurfaces.FindAll(x=>x.Style==-200).Count:0,surfacePaint=TestSurfacePaint(e),paint=paints,index=e.Index,version=e.Version,guides=PresetBuffer<GuideChoice>(e).Count,lines=PresetBuffer<DrawnLineChoice>(e).Count,manual=PresetBuffer<ManualDecalChoice>(e).Count,candidates=points});
   }
   if(action=="apply"){
    if(bridgeCommands.Count>=128)throw new InvalidOperationException("Test queue full");
    var e=new Entity{Index=(int)a["index"],Version=(int)a["version"]};
    if(!bridgeObserved.Contains(e)||!LocalStyleTarget(e))throw new ArgumentException("Observe a live road/node first");
    string mode=(string)a["tool"]??"AddAll";bool remove=(bool?)a["remove"]??false;
    float t=math.clamp((float?)a["t"]??.5f,0,1),offset=math.clamp((float?)a["offset"]??0,-50,50);
    string id=Guid.NewGuid().ToString("N");var submitted=System.Diagnostics.Stopwatch.StartNew();
    bridgeCommands.Enqueue(()=>{var sw=System.Diagnostics.Stopwatch.StartNew();string error=null;try{
     if(!LocalStyleTarget(e))throw new Exception("Target expired");PrioritizeUserEdit();
     var hit=IsRoad(e)?Geometry.Position(CurveOf(e),t):EntityManager.GetComponentData<Node>(e).m_Position;
     if(IsRoad(e)){var tangent=math.normalizesafe(Geometry.Tangent(CurveOf(e),t));hit+=new float3(-tangent.z,0,tangent.x)*offset;}
     if(a["hit"] is JArray h&&h.Count==3){var point=new float3((float)h[0],(float)h[1],(float)h[2]);if(!math.all(math.isfinite(point))||math.distance(point,hit)>100)throw new ArgumentException("Hit must be within 100m of target");hit=point;}
     var overlay=World.GetOrCreateSystemManaged<OverlayRenderSystem>();var draw=overlay.GetBuffer(out var writer);writer.Complete();
     try{switch(mode){
      case "PresetApply":PresetCommand("apply","");break;
      case "PresetUndo":PresetCommand("undo","");break;
      case "PresetClear":PresetCommand("clear","");break;
      case "PresetPick":PickPreset(e);break;
      case "PresetTarget":SelectPresetTarget(e,remove);break;
      case "AddAll":ChooseLocalStyles(e,remove);break;
      case "RemoveAll":ChooseLocalStyles(e,true);break;
      case "RoadEdge":ChooseEdge(e,offset<0,remove);break;
      case "Center":ChooseCenter(e,offset,remove);break;
      case "Crosswalk":ChooseCrosswalk(e,hit,remove);break;
      case "Paving":ChoosePaving(e,PickPaving(e,hit),remove);break;
      case "Approach":QueueApproach(e,remove);break;
      case "Curb":CurbTool(e,hit,draw,!remove,remove);break;
      case "Gutter":GutterTool(e,hit,draw,!remove,remove);break;
      case "SideRoad":SideRoadTool(e,hit,draw,!remove,remove);break;
      case "UTurn":UTurnTool(e,hit,draw,!remove,remove);break;
      case "MergeDivider":DividerTool(e,hit,1,draw,!remove,remove);break;
      case "BusDivider":DividerTool(e,hit,2,draw,!remove,remove);break;
      case "SolidDivider":var divider=PickSolidDivider(e,hit);if(divider!=null)QueueSolidDividerStroke(new[]{divider},remove);break;
      case "GuideAuto":GuideAutoTool(e,hit,draw,!remove,remove);break;
      case "Guide":GuideTool(e,hit,draw,!remove,remove);break;
      case "RemovePaint":RemovePaintTool(e,hit,draw,!remove,remove);break;
      case "RedPaving":RedPavingTool(e,hit,draw,!remove,remove,(bool?)a["allLanes"]??false);break;
      case "PolygonFill":
       string fillOp=(string)a["op"]??"begin";
       if(fillOp=="probe")ProbeFillSurface((string)a["preset"]??"default");
       else if(fillOp=="confirm"||fillOp=="cancel"||fillOp=="delete")FillEditCommand(fillOp);
       else if(fillOp=="update"||fillOp=="begin"){
        if(a["mode"]!=null)SelectLineFill(math.clamp((int)a["mode"],1,3));if(a["strokeWidth"]!=null)SetFillWidth((float)a["strokeWidth"]);if(a["spacing"]!=null)SetFillSpacing((float)a["spacing"]);if(a["mirror"]!=null)SetFillMirror((bool)a["mirror"]);if(a["angle"]!=null)SetFillAngle((float)a["angle"]);
        if(fillOp=="begin")FillTool(e,hit,draw,!remove,remove);
       }else throw new ArgumentException("Unknown fill operation");break;
      case "DrawLine":case "ColorGuide":DrawLineTool(e,hit,draw,!remove&&((bool?)a["press"]??true),(bool?)a["held"]??false,(bool?)a["release"]??false,remove,mode=="ColorGuide",(bool?)a["straight"]??false);break;
      case "CrossingDistance":AdjustCrossingDistance(e,remove?-1:1);break;
      case "Tactile":case "CyclePath":SidewalkDetailTool(e,hit,mode=="Tactile"?9:10,draw,!remove,remove);break;
      case "ManualStop":case "ManualArrow":case "ManualUTurn":case "ManualDiamond":case "ManualSpeed":case "ManualText":case "SpeedHump":case "BridgeJoint":
       int kind=mode=="ManualStop"?1:mode=="ManualArrow"?2:mode=="ManualUTurn"?3:mode=="ManualDiamond"?4:mode=="ManualSpeed"?5:mode=="ManualText"?6:mode=="BridgeJoint"?ManualDecalChoice.BridgeJoint:8;
       ManualDecalTool(e,hit,kind,draw,!remove,remove,(bool?)a["allLanes"]??false);break;
      case "Diagnostic":CaptureNetwork(e,hit);break;
      default:throw new ArgumentException("Unsupported tool");
     }}finally{overlay.AddBufferWriter(default);}
    }catch(Exception ex){error=ex.ToString();}finally{
     if(bridgeResults.Count>=128)bridgeResults.RemoveAt(0);bridgeResults.Add(new BridgeResult{id=id,tool=mode,handlerMs=sw.Elapsed.TotalMilliseconds,queueDelayMs=submitted.Elapsed.TotalMilliseconds-sw.Elapsed.TotalMilliseconds,error=error,Clock=submitted});
    }});
    return JsonConvert.SerializeObject(new{id,state="queued"});
   }
   if(action!="state")throw new ArgumentException("Unknown action");
   var items=new List<object>();var ps=World.GetExistingSystemManaged<PrefabSystem>();
   int skip=math.max(0,(int?)a["offset"]??0),limit=math.clamp((int?)a["limit"]??30,1,100);
   using(var all=roads.ToEntityArray(Allocator.Temp))for(int i=skip;i<all.Length&&items.Count<limit;i++){
    var e=all[i];if(!IsRoad(e))continue;bridgeObserved.Add(e);var ends=EntityManager.GetComponentData<Edge>(e);bridgeObserved.Add(ends.m_Start);bridgeObserved.Add(ends.m_End);
    var curve=CurveOf(e);records.TryGetValue(e,out var record);
    ps.TryGetPrefab<PrefabBase>(EntityManager.GetComponentData<PrefabRef>(e).m_Prefab,out var prefab);
    items.Add(new{index=e.Index,version=e.Version,prefab=prefab?.name,highway=HighwayRoad(e),lanes=RoadLaneCount(e),start=new{index=ends.m_Start.Index,version=ends.m_Start.Version},end=new{index=ends.m_End.Index,version=ends.m_End.Version},position=TestPoint(Geometry.Position(curve,.5f)),curve=new[]{TestPoint(curve.a),TestPoint(curve.b),TestPoint(curve.c),TestPoint(curve.d)},
     edge=EntityManager.HasComponent<EdgeChoice>(e),center=EntityManager.HasComponent<CenterChoice>(e),crosswalk=EntityManager.HasComponent<CrosswalkChoice>(e),paving=EntityManager.HasBuffer<PavingChoice>(e)?EntityManager.GetBuffer<PavingChoice>(e,true).Length:0,manual=EntityManager.HasBuffer<ManualDecalChoice>(e)?EntityManager.GetBuffer<ManualDecalChoice>(e,true).Length:0,
     lines=PresetBuffer<DrawnLineChoice>(e).Count,guides=PresetBuffer<GuideChoice>(e).Count,curbs=PresetBuffer<CurbChoice>(e).Count,gutters=PresetBuffer<GutterChoice>(e).Count,sideRoads=PresetBuffer<SideRoadChoice>(e).Count,
     surfacePaint=TestSurfacePaint(e),paint=record?.Paint.Count??0,centerPaint=record?.CenterPaint.Count??0,pavingPaint=record?.PavingPaint.Count??0,edgePaint=record?.EdgePaint.Count??0});
   }
   return JsonConvert.SerializeObject(new{version=typeof(Mod).Assembly.GetName().Version.ToString(),ready,busy=TestBusy,pending=TestPending,status=Status,assets=assets.Named.Count,missing=assets.Missing(EntityManager,S),totalRoads=roads.CalculateEntityCount(),items,results=bridgeResults});
  }
 }
}

