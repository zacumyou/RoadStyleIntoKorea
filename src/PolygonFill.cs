using System;
using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 internal int FillRange {get;private set;}=DefaultFillRange;
 internal void SetFillRange(int range){
  if(FillManualMode||FillEditing||FillInputLocked||range<0||range>2||range==FillRange)return;
  FillRange=range;fillRevision=-1;
 }
 int fillBrushDecal;
 internal int DisplayedFillDecal=>FillEditing?DrawnLinePolicy.FillPaletteIndex(LineFillDecal,fillEdit.Edges[0].Style)+1:
  fillBrushDecal==0&&FillManualMode?1:fillBrushDecal;
 internal void SetFillDecal(int decal){
  if(decal<1||decal>3||FillInputLocked)return;
  if(!FillEditing){fillBrushDecal=decal;return;}
  if(LineFillDecal==decal)return;
  LineFillDecal=decal;QueueFillPreview();
 }
 internal int LineFillDecal;internal int LineFillMode=1;internal float LineFillWidth=PolygonFillGeometry.Width;internal float LineFillSpacing=PolygonFillGeometry.Spacing;internal bool LineFillMirror;internal float LineFillAngle;
 internal void SetFillWidth(float value){if(!math.isfinite(value))return;float width=PolygonFillGeometry.NormalizeWidth(value);if(width==LineFillWidth)return;LineFillWidth=width;QueueFillPreview();}
 internal void SetFillSpacing(float value){if(math.isfinite(value)){LineFillSpacing=math.clamp(math.round(value*4)/4,.5f,6);QueueFillPreview();}}
 internal void SetFillMirror(bool value){if(value!=LineFillMirror)LineFillAngle=PolygonFillGeometry.NormalizeAngle(-LineFillAngle);LineFillMirror=value;QueueFillPreview();}
 internal void SetFillAngle(float value){if(!math.isfinite(value))return;LineFillAngle=PolygonFillGeometry.NormalizeAngle(value);QueueFillPreview();}
 internal string LineFillHint=""; internal bool FillRayMiss;
 sealed class FillEdge {internal Entity Owner,AutomaticSource;internal int Index,Style,Mode,Decal;internal long Fill;internal float Spacing,Angle,StrokeWidth=PolygonFillGeometry.Width;internal bool Mirror,ManualBoundary;internal Bezier4x3 Curve;}
 sealed class FillRegion {internal int? JunctionRevision;internal Bezier4x3? Opening;internal List<FillEdge> Edges=new List<FillEdge>();internal List<Bezier4x3> Sides=new List<Bezier4x3>();internal List<float2> Boundary=new List<float2>();internal float3 Origin;internal bool ChevronTip;internal float Area;internal float2 Min,Max;internal float Low,High;}
 readonly List<Entity> fillOwners=new List<Entity>();float2 fillSearchCenter;
 readonly List<FillRegion> fillPreview=new List<FillRegion>();Entity fillTarget;int fillRevision=-1;
 internal void SelectLineFill(int mode){if(mode<1||mode>3)return;LineFillMode=mode;QueueFillPreview();}

 static bool FillBoundaryChoice(DrawnLineChoice c)=>c.Style==0||c.Style==1||DrawnLinePolicy.IsFillBoundary(c.Style)&&c.FillGroup!=0;
 bool LiveFillBoundary(Entity owner,long group){
  if(!IsLiveFillOwner(owner)||!LineOwner(owner))return false;
  foreach(var c in EntityManager.GetBuffer<DrawnLineChoice>(owner,true))
   if(c.FillGroup==group&&FillBoundaryChoice(c))return true;
  return false;
 }
 bool HasEarlierFillBoundary(Entity owner,long group){
  if(!fillGroupMembers.TryGetValue(group,out var members))return false;
  foreach(var other in members)if(other.Index<owner.Index&&LiveFillBoundary(other,group))return true;
  return false;
 }
 List<FillEdge> FillEdges(IEnumerable<Entity> owners,long group=0){
  var result=new List<FillEdge>();var seen=new HashSet<Entity>();
  foreach(var e in owners){if(!seen.Add(e)||!LineOwner(e)||!EntityManager.HasBuffer<DrawnLineChoice>(e))continue;
   var b=EntityManager.GetBuffer<DrawnLineChoice>(e,true);for(int i=0;i<b.Length;i++){var c=b[i];
    // Single solid paint has an authoritative 0.15m ink width (not the 1.2m projection box).
    if(FillBoundaryChoice(c)&&(group==0||c.FillGroup==group))result.Add(new FillEdge{Owner=e,Index=i,Style=DrawnLinePolicy.FillColor(c.Style),Fill=c.FillGroup,Mode=c.FillMode,Decal=c.FillDecal,Spacing=c.FillSpacing,Mirror=c.FillMirror,Angle=c.FillAngle,StrokeWidth=PolygonFillGeometry.NormalizeWidth(c.FillWidth),Curve=LineTransform(e,c.Local,false)});
   }
  }result.Sort((a,b)=>a.Style.CompareTo(b.Style));return result;
 }
 internal void FillTool(Entity target,float3 hit,Game.Rendering.OverlayRenderSystem.Buffer buffer,bool apply,bool remove){
  FillRayMiss=false;
  if(FillEditing){if(remove&&!FillInputLocked&&FillPreviewValid){var current=fillEdit;FillEditCommand("confirm");localStyleCommands.Enqueue(()=>{if(FillRegionCurrent(current)&&current.Edges[0].Fill!=0)OpenFillContext(current,sound:false);});}return;}
  if(FillContextOpen){if(apply||remove){CloseFillContext();PlayStyleSound(StyleSound.Cancel);}return;}
  if(!LineOwner(target)){HighlightFill(null);LineFillHint="";return;}
  if(fillRevision!=toolRevision||fillTarget!=target||math.cmax(math.abs(hit.xz-fillSearchCenter))>32){
   fillOwners.Clear();CollectLineOwners(target,fillOwners,false);fillSearchCenter=hit.xz;
   var edges=FillManualMode?FillEdges(fillOwners):FillEdgesWithAutomatic(fillOwners,fillSearchCenter);
   if(FillManualMode)edges.RemoveAll(edge=>edge.Fill==0);
   junctionFillSources=edges;junctionFillPreview.Clear();junctionFillSearched=false;fillPreview.Clear();fillPreview.AddRange(FillRegions(edges,FillRange));
   PrepareFillPicking(fillPreview);fillRevision=toolRevision;fillTarget=target;
  }
  var selected=PickFillRegion(fillPreview,hit);
  if(!FillManualMode&&selected==null){
   if(!junctionFillSearched){
    junctionFillSearched=true;
    foreach(var owner in fillOwners)if(LineNode(owner)||owner==target)AddJunctionFillRegions(owner);
    PrepareFillPicking(junctionFillPreview);
   }
   selected=PickFillRegion(junctionFillPreview,hit);
  }
  HighlightFill(selected);
  if(FillManualMode&&(selected==null||selected.Edges[0].Fill==0)){ManualFillTool(target,hit,buffer,apply,remove);return;}
  LineFillHint=selected==null?"RSIK.Fill.Closed":selected.Edges[0].Fill!=0?"RSIK.Fill.Context":"RSIK.Fill.Help";
  if(selected==null)return;DrawFillRegion(selected,buffer,false);
  if(LineFillMode==3&&selected.Edges[0].Fill==0&&!remove&&!selected.ChevronTip){LineFillHint="RSIK.Fill.Tip";return;}
  if(remove&&selected.Edges[0].Fill!=0){OpenFillContext(selected);return;}
  if(!apply&&!remove)return;var captured=selected;
  fillCommandPending=true;
  localStyleCommands.Enqueue(()=>{fillCommandPending=false;if(!FillRegionCurrent(captured))return;
   if(remove){WriteFill(captured,0,LineFillSpacing,LineFillMirror,LineFillAngle,LineFillWidth);return;}
   if(FillEditing)return;fillEdit=captured;LineFillDecal=fillBrushDecal;
   if(captured.Edges[0].Fill!=0){PlayStyleSound(StyleSound.Select);LineFillDecal=captured.Edges[0].Decal;LineFillMode=captured.Edges[0].Mode;LineFillSpacing=captured.Edges[0].Spacing;LineFillMirror=captured.Edges[0].Mirror;LineFillAngle=captured.Edges[0].Angle;LineFillWidth=captured.Edges[0].StrokeWidth;}
   LineFillHint="RSIK.Fill.Editing";QueueFillPreview();
  });
 }
 void CollectFillGroups(Entity owner,HashSet<long> groups){
  if(!EntityManager.Exists(owner)||!EntityManager.HasBuffer<DrawnLineChoice>(owner))return;
  foreach(var choice in EntityManager.GetBuffer<DrawnLineChoice>(owner,true))if(choice.FillGroup!=0)groups.Add(choice.FillGroup);
 }
 void RefreshTopologyFills(HashSet<Entity> affected){
  HashSet<long> groups=null;
  foreach(var owner in affected){
   if(!Live(owner)||!EntityManager.HasBuffer<DrawnLineChoice>(owner))continue;
   if(groups==null)groups=new HashSet<long>();
   CollectFillGroups(owner,groups);
   if(fillBoundaries.TryGet(owner,out var visuals))
    foreach(var visual in visuals)if(Live(visual.Anchor))manualDirty.Add(visual.Anchor);
  }
  if(groups==null||groups.Count==0)return;
  EnsureFillGroupIndex();
  foreach(long group in groups){
   if(!fillGroupMembers.TryGetValue(group,out var members))continue;
   Entity first=Entity.Null;
   foreach(var member in members)
    if((first==Entity.Null||member.Index<first.Index)&&LiveFillBoundary(member,group))first=member;
   if(first!=Entity.Null)manualDirty.Add(first);
  }
  // A surviving anchor can be outside this junction. Retire an interrupted build
  // before the manual scheduler consumes its dirty bit on completion.
  if(drawnWork!=null&&!affected.Contains(drawnWorkOwner)&&ownerFillGroups.TryGetValue(drawnWorkOwner,out var current))
   foreach(long group in current)if(groups.Contains(group)){
    var anchor=drawnWorkOwner;ReleaseManual(anchor,"fill-boundary-refresh");manualDirty.Add(anchor);break;
   }
 }
 void DirtyRelatedFills(Entity owner){
  var groups=new HashSet<long>();CollectFillGroups(owner,groups);DirtyFillGroups(groups);
 }
 void DirtyFillGroups(HashSet<long> groups){
  if(groups.Count==0)return;
  EnsureFillGroupIndex();
  foreach(var group in groups){
   if(!fillGroupMembers.TryGetValue(group,out var owners))continue;
   foreach(var owner in owners)if(IsLiveFillOwner(owner))manualDirty.Add(owner);
  }
 }
 IEnumerable<int> BuildPolygonFills(Entity owner,Record record,DrawnLineChoice[] choices){
  var ids=new HashSet<long>();foreach(var c in choices)if(c.FillGroup!=0&&c.FillMode>0)ids.Add(c.FillGroup);if(ids.Count==0)yield break;
  EnsureFillGroupIndex();
  ids.RemoveWhere(id=>HasEarlierFillBoundary(owner,id));
  if(ids.Count==0)yield break;
  var owners=OrderedFillOwners(ids);
  foreach(long id in ids){var edges=FillEdges(owners,id);if(edges.Count==0)continue;var anchor=edges[0].Owner;foreach(var e in edges)if(e.Owner.Index<anchor.Index)anchor=e.Owner;if(anchor!=owner)continue;
   foreach(var region in FillRegions(edges)){
    if(fillEdit!=null&&region.Edges[0].Fill==fillEdit.Edges[0].Fill)continue;
    fillBuilders++;
    try{foreach(var step in CreateFillSurface(record,region,region.Edges[0].Mode,region.Edges[0].Spacing,region.Edges[0].Mirror,region.Edges[0].Angle,region.Edges[0].StrokeWidth,FillPalette(region),owner))yield return step;}
    finally{fillBuilders--;}
   }
  }
 }
}}
