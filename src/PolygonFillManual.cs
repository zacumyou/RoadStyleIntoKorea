using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 internal bool FillManualMode;
 readonly List<(Entity Owner,float3 Point)> manualFillPoints=new List<(Entity,float3)>();
 internal void SetFillManual(bool value){if(FillInputLocked||FillEditing)return;CancelShoulderStroke();manualFillPoints.Clear();FillManualMode=value;FillShoulderMode=false;FillKeepMode=false;fillRevision=-1;LineFillHint=value?"RSIK.Fill.ManualHelp":"RSIK.Fill.Help";}
 void ManualFillTool(Entity target,float3 hit,Game.Rendering.OverlayRenderSystem.Buffer buffer,bool apply,bool remove){
  if(remove){if(manualFillPoints.Count>0){manualFillPoints.RemoveAt(manualFillPoints.Count-1);PlayStyleSound(StyleSound.Cancel);}return;}
  LineFillHint="RSIK.Fill.ManualHelp";
  var color=new Color(.1f,.85f,1,.9f);
  for(int i=0;i<manualFillPoints.Count;i++){
   DrawGuidePoint(buffer,manualFillPoints[i].Point,i==0?Color.white:color);
   if(i>0)buffer.DrawCurve(color,Geometry.Line(manualFillPoints[i-1].Point,manualFillPoints[i].Point),.22f);
  }
  if(!LineOwner(target)||!math.all(math.isfinite(hit)))return;
  bool close=manualFillPoints.Count>=3&&math.distance(hit,manualFillPoints[0].Point)<1;
  if(manualFillPoints.Count>0)buffer.DrawCurve(color,Geometry.Line(manualFillPoints[manualFillPoints.Count-1].Point,close?manualFillPoints[0].Point:hit),.22f);
  if(!apply)return;
  if(!close){
   if(manualFillPoints.Count>=64){LineFillHint="RSIK.Fill.ManualInvalid";return;}
   if(manualFillPoints.Count>0&&math.distance(hit,manualFillPoints[manualFillPoints.Count-1].Point)<.25f)return;
   manualFillPoints.Add((target,hit));PlayStyleSound(StyleSound.Point);return;
  }
  var region=new FillRegion{Origin=manualFillPoints[0].Point};
  for(int i=0;i<manualFillPoints.Count;i++){
   var point=manualFillPoints[i];var curve=Geometry.Line(point.Point,manualFillPoints[(i+1)%manualFillPoints.Count].Point);
   region.Boundary.Add((point.Point-region.Origin).xz);region.Sides.Add(curve);
   region.Edges.Add(new FillEdge{Owner=point.Owner,Index=-1,Style=0,ManualBoundary=true,Curve=curve,Spacing=LineFillSpacing});
  }
  // Explicit selection must be a simple polygon; no automatic repair of crossed clicks.
  if(!PolygonFillGeometry.Valid(region.Boundary)){LineFillHint="RSIK.Fill.ManualInvalid";return;}
  region.ChevronTip=PolygonFillGeometry.HasChevronTip(region.Boundary);
  fillCommandPending=true;
  localStyleCommands.Enqueue(()=>{fillCommandPending=false;if(!FillManualMode||FillEditing||manualFillPoints.Count==0||!FillRegionCurrent(region))return;manualFillPoints.Clear();LineFillDecal=fillBrushDecal;fillEdit=region;LineFillHint="RSIK.Fill.Editing";QueueFillPreview();});
 }
}}
