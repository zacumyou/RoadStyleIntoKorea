using System;
using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
namespace RoadStyleIntoKorea { public partial class StyleSystem {
 sealed class BundleLine {
  internal Entity Prefab;internal Bezier4x3 Curve;internal float Width;internal Material Material;
  internal List<float3> Points;internal List<int> Indices;internal List<float2> UV;
 }
 sealed class EdgeBundle {
  internal readonly List<BundleLine> Lines=new List<BundleLine>();internal Record Visual=new Record();
  internal Entity Owner;internal bool Joins;
 }
 sealed class EdgeBundleScope:IDisposable {
  internal StyleSystem System;internal Record Target;internal EdgeBundle Bundle;internal EdgeBundleScope Previous;
  public void Dispose(){System.edgeBundleScope=Previous;System.FinishEdgeBundle(Target,Bundle);}
 }
 EdgeBundleScope edgeBundleScope;
 readonly HashSet<Entity> failedBundlePrefabs=new HashSet<Entity>();
 static bool HasEdgeBundles(Record r)=>r.EdgeBundle!=null||r.JoinBundle!=null;
 static int BundledLineCount(Record r)=>(r.EdgeBundle?.Lines.Count??0)+(r.JoinBundle?.Lines.Count??0);
 IDisposable BeginEdgeBundle(Entity owner,Record record,bool joins){
  var bundle=joins?record.JoinBundle:record.EdgeBundle;
  if(bundle==null){bundle=new EdgeBundle{Owner=owner,Joins=joins};if(joins)record.JoinBundle=bundle;else record.EdgeBundle=bundle;}
  var scope=new EdgeBundleScope{System=this,Target=record,Bundle=bundle,Previous=edgeBundleScope};edgeBundleScope=scope;return scope;
 }
 readonly Dictionary<string,int> bundleDiagnosticCounts=new Dictionary<string,int>();
 bool BundleDiagnostic(string reason,Entity owner,Entity prefab,Bezier4x3 curve,float laneWidth,float width,string detail=""){
  TestTrace.Count("bundle.fallback."+reason);string key=prefab+":"+reason;bundleDiagnosticCounts.TryGetValue(key,out int count);bundleDiagnosticCounts[key]=count+1;
  if(count<3)TestTrace.Event("BUNDLE_FALLBACK",$"reason={reason} owner={owner} prefab={prefab} laneWidth={laneWidth:R} projectionWidth={width:R} length={new Geometry.Arc(curve).Length:R} a={curve.a} b={curve.b} c={curve.c} d={curve.d} {detail} sample={count+1}/3");return false;
 }
 bool TryBundleLane(Entity owner,Record record,Entity prefab,Bezier4x3 curve){
  var scope=edgeBundleScope;if(scope==null||scope.Target!=record||scope.Bundle.Owner!=owner)return false;
  EdgeStyle style;if(prefab==assets.Get(AssetCatalog.Edge(EdgeStyle.WhiteSolid)))style=EdgeStyle.WhiteSolid;
  else if(prefab==assets.Get(AssetCatalog.Edge(EdgeStyle.YellowSolid)))style=EdgeStyle.YellowSolid;
  else{TestTrace.Count("bundle.fallback.unsupportedStyle");return false;}
  if(failedBundlePrefabs.Contains(prefab)){TestTrace.Count("bundle.fallback.disabledPrefab");return false;}
  TestTrace.Count("bundle.eligibleCalls");
  using(TestTrace.Measure("Bundle.Collect"))try{
   float laneWidth=EntityManager.HasComponent<NetLaneData>(prefab)?EntityManager.GetComponentData<NetLaneData>(prefab).m_Width:float.NaN;
   var system=World.GetExistingSystemManaged<PrefabSystem>();
   if(!system.TryGetPrefab<PrefabBase>(prefab,out var source)||!(source is NetLaneGeometryPrefab lane)||lane.m_Meshes==null||lane.m_Meshes.Length!=1||lane.m_Meshes[0].m_Mesh==null)return BundleDiagnostic("assetMesh",owner,prefab,curve,laneWidth,float.NaN);
   var render=lane.m_Meshes[0].m_Mesh;var bounds=render.bounds;float width=bounds.max.x-bounds.min.x;
   var material=SideRoadMarkMaterial(style,out var area);
   if(!SolidBundleGeometry.Crop(bounds.min.x,bounds.max.x,area.min.x,area.max.x,out float visualWidth,out float u0,out float u1))return BundleDiagnostic("assetBoundsUV",owner,prefab,curve,laneWidth,width,$"bounds={bounds} area={area}");
   string inputKey=prefab+":input";
   if(!bundleDiagnosticCounts.ContainsKey(inputKey)){bundleDiagnosticCounts[inputKey]=1;TestTrace.Event("BUNDLE_INPUT",$"prefab={prefab} asset={lane.name} laneWidth={laneWidth:R} projectionWidth={width:R} visualWidth={visualWidth:R} u0={u0:R} u1={u1:R} length={new Geometry.Arc(curve).Length:R} a={curve.a} b={curve.b} c={curve.c} d={curve.d}");}
   if(!SolidBundleGeometry.Build(curve,visualWidth,u0,u1,out var p,out var f,out var uv,out string reason))return BundleDiagnostic("geometry."+reason,owner,prefab,curve,laneWidth,width,$"u0={u0:R} u1={u1:R}");
   var ribbons=new List<RoadRibbon>(EdgeRoadRibbons(owner));
   if(EntityManager.HasComponent<Node>(owner)&&EntityManager.HasBuffer<ConnectedEdge>(owner))foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(owner,true))if(IsRoad(link.m_Edge))ribbons.AddRange(EdgeRoadRibbons(link.m_Edge));
   if(ribbons.Count==0)return BundleDiagnostic("noSurface",owner,prefab,curve,laneWidth,width);
   // Project each ribbon edge onto the same local road surface. No terrain/global queries.
   for(int i=0;i<p.Count;i++){var point=p[i];float best=float.MaxValue,height=0;foreach(var ribbon in ribbons)if(ribbon.Surface.TryHeight(point,out float y)){float delta=math.abs(y-point.y);if(delta<best){best=delta;height=y;}}
    if(best>1.5f)return BundleDiagnostic("height",owner,prefab,curve,laneWidth,width,$"vertex={i} point={point} bestDelta={best:R} ribbons={ribbons.Count}");point.y=height+.025f;p[i]=point;
   }
   scope.Bundle.Lines.Add(new BundleLine{Prefab=prefab,Curve=curve,Width=width,Material=material,Points=p,Indices=f,UV=uv});TestTrace.Count("bundle.logicalLines");return true;
  }catch(Exception error){failedBundlePrefabs.Add(prefab);TestTrace.Count("bundle.fallback.exception");TestTrace.Event("BUNDLE_FALLBACK",$"owner={owner} prefab={prefab} reason={error.Message}");return false;}
 }
 bool BundleRemoved(Entity owner,BundleLine line){
  if(!Live(owner)||!EntityManager.HasBuffer<RemovedPaintChoice>(owner))return false;var local=RemovalPosition(owner,Geometry.Position(line.Curve,.5f));
  foreach(var choice in EntityManager.GetBuffer<RemovedPaintChoice>(owner,true))if(choice.Prefab==line.Prefab&&RemovalMatch(owner,choice.Position,local))return true;return false;
 }
 static void DisposeBundleVisual(EdgeBundle bundle){if(bundle==null)return;foreach(var surface in bundle.Visual.PavingSurfaces)surface.Dispose();bundle.Visual=new Record();}
 static void ClearEdgeBundle(Record record,bool joins){var bundle=joins?record.JoinBundle:record.EdgeBundle;DisposeBundleVisual(bundle);if(joins)record.JoinBundle=null;else record.EdgeBundle=null;}
 void FinishEdgeBundle(Record record,EdgeBundle bundle){
  if(bundle.Lines.Count==0){ClearEdgeBundle(record,bundle.Joins);return;}
  var watch=System.Diagnostics.Stopwatch.StartNew();
  using(TestTrace.Measure("Bundle.Upload"))try{
   DisposeBundleVisual(bundle);var visual=bundle.Visual;visual.BatchPaving=true;int visible=0;
   foreach(var line in bundle.Lines){if(BundleRemoved(bundle.Owner,line)){TestTrace.Count("bundle.removedLines");continue;}AppendPavingBatch(visual,line.Material,line.Points,line.Indices,line.UV,0,false);visible++;}
   while(visual.PavingBatches.Count>0){var batch=visual.PavingBatches[0];visual.PavingBatches.RemoveAt(0);FlushPavingBatch(visual,batch);}visual.BatchPaving=false;
   TestTrace.Count("bundle.meshesUploaded",visual.PavingSurfaces.Count);TestTrace.Count("bundle.nativeLaneCreatesAvoided",visible);
   TestTrace.Event("BUNDLE_OWNER",$"owner={bundle.Owner} category={(bundle.Joins?"joins":"edges")} logical={bundle.Lines.Count} visible={visible} meshes={visual.PavingSurfaces.Count} nativeEntities=0 uploadMs={watch.Elapsed.TotalMilliseconds:F3}");
  }catch(Exception error){
   TestTrace.Event("BUNDLE_FALLBACK",$"owner={bundle.Owner} category={(bundle.Joins?"joins":"edges")} upload={error.Message}");
   var lines=bundle.Lines.ToArray();ClearEdgeBundle(record,bundle.Joins);var saved=edgeBundleScope;edgeBundleScope=null;
   try{foreach(var line in lines){int first=record.Paint.Count;PaintLane(bundle.Owner,record,line.Prefab,line.Curve);for(int i=first;i<record.Paint.Count;i++)(bundle.Joins?record.EdgeJoins:record.EdgePaint).Add(record.Paint[i]);}}finally{edgeBundleScope=saved;}
  }
 }
 void TraceBundleSummary(){
  int owners=0,bundles=0,lines=0,meshes=0,vertices=0;foreach(var item in records){bool any=false;foreach(var bundle in new[]{item.Value.EdgeBundle,item.Value.JoinBundle})if(bundle!=null){any=true;bundles++;lines+=bundle.Lines.Count;meshes+=bundle.Visual.PavingSurfaces.Count;foreach(var surface in bundle.Visual.PavingSurfaces)if(surface.Mesh!=null)vertices+=surface.Mesh.vertexCount;}if(any)owners++;}
  TestTrace.Event("BUNDLE_SUMMARY",$"owners={owners} categories={bundles} logicalLines={lines} meshes={meshes} vertices={vertices} backend=owner-material-mesh supported=whiteSolid,yellowSolid saveSchema=unchanged");
 }
 void CommitBundleRemoval(EdgeBundle bundle,BundleLine line,bool reset){
  localStyleCommands.Enqueue(()=>{var owner=bundle.Owner;if(!Live(owner)||!records.TryGetValue(owner,out var record)||(bundle.Joins?record.JoinBundle:record.EdgeBundle)!=bundle)return;
   if(!EntityManager.HasBuffer<RemovedPaintChoice>(owner))EntityManager.AddBuffer<RemovedPaintChoice>(owner);
   var local=RemovalPosition(owner,Geometry.Position(line.Curve,.5f));var choices=EntityManager.GetBuffer<RemovedPaintChoice>(owner);int found=-1;
   for(int i=0;i<choices.Length;i++)if(choices[i].Prefab==line.Prefab&&RemovalMatch(owner,choices[i].Position,local)){found=i;break;}
   if(reset){if(found>=0)choices.RemoveAt(found);}else if(found<0)choices.Add(new RemovedPaintChoice{Prefab=line.Prefab,Position=local});
   FinishEdgeBundle(record,bundle);Status=reset?"개별 표시 복원 / Marking restored":"하나씩 표시 제거 / Marking removed";
   TestTrace.Event("BUNDLE_EDIT",$"owner={owner} reset={reset} scope=owner-category");
  });targetedActive=true;
 }
}}
