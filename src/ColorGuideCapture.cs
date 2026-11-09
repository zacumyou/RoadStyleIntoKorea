using System.Collections.Generic;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 // Explicit capture only. Replays generation without creating or changing paint.
 void CaptureColorGuides(Entity owner){using(TestTrace.Measure("ColorGuideCapture.CaptureColorGuides")){
  if(!EntityManager.HasBuffer<DrawnLineChoice>(owner))return;
  var choices=ChoiceBuffer<DrawnLineChoice>(owner);bool any=false;
  foreach(var c in choices)if(DrawnLinePolicy.IsColor(c.Style))any=true;
  if(!any)return;
  var owners=ColorGuideOwners(owner,choices);var surface=ColorGuideRoadSurface(owners);var obstacles=ColorGuideObstacles(owners);
  captureText.AppendLine($"COLOR_CONTEXT owners={owners.Count} obstacles={obstacles.Count} surface=edge-only replay=True");
  foreach(var obstacle in obstacles){captureText.AppendLine($"COLOR_OBSTACLE entity={obstacle.Entity} prefab={assets.Name(Prefab(obstacle.Entity))} radius={obstacle.Radius} position={obstacle.Position} min={obstacle.Min} max={obstacle.Max}");if(obstacle.Arc!=null)CaptureCurve("COLOR_OBSTACLE_CURVE",obstacle.Arc.Curve);}
  foreach(var choice in choices){
   if(!DrawnLinePolicy.IsColor(choice.Style))continue;
   var asset=assets.Get(DrawnLinePolicy.Assets[choice.Style]);if(asset==Entity.Null)continue;
   var original=LineTransform(owner,choice.Local,false);int sectionIndex=0;
   float period=EntityManager.GetComponentData<NetLaneGeometryData>(asset).m_Size.z;
   foreach(var section in DrawnLinePolicy.RenderPieces(original,period)){
    int hits=0;float? Height(float3 p){bool found=surface.TryHeight(p,out float y,8);if(found)hits++;captureText.AppendLine($"COLOR_HEIGHT group={choice.Group} section={sectionIndex} point={p} found={found} height={y} delta={y-p.y}");return found?(float?)y:null;}
    var fitted=DrawnLinePolicy.FollowSurface(section,Height);float crossingLength=0,kept=0;int pieces=0;
    CaptureCurve("COLOR_FITTED",fitted);
    foreach(var clear in ClearPaint(fitted,NearbyCrossings(owner),.25f)){
     crossingLength+=new Geometry.Arc(clear).Length;
     foreach(var part in Geometry.ClearSlices(clear,p=>ColorGuideClear(p,obstacles))){kept+=new Geometry.Arc(part).Length;pieces++;CaptureCurve("COLOR_ACCEPTED",part);}
    }
    captureText.AppendLine($"COLOR_SECTION group={choice.Group} section={sectionIndex++} heightHits={hits}/4 fallback={hits!=4} originalLength={new Geometry.Arc(section).Length} crossingLength={crossingLength} keptLength={kept} pieces={pieces}");
   }
  }
  if(manualRecords.TryGetValue(owner,out var record))foreach(var paint in record.Paint){
   if(!Live(paint)||!EntityManager.HasComponent<Curve>(paint)||!assets.Name(Prefab(paint)).Contains("ColorGuide"))continue;
   var curve=CurveOf(paint);
   for(int i=0;i<=4;i++){var p=Geometry.Position(curve,i/4f);bool found=surface.TryHeight(p,out float y,8);captureText.AppendLine($"COLOR_ACTUAL_HEIGHT entity={paint} t={i/4f} point={p} found={found} deck={y} delta={p.y-y}");}
   if(EntityManager.HasBuffer<CutRange>(paint))foreach(var cut in EntityManager.GetBuffer<CutRange>(paint,true))captureText.AppendLine($"COLOR_ACTUAL_CUT entity={paint} range={cut.m_CurveDelta}");
  }
 }}
}}
