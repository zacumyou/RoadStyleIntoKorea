using System;
using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 internal int LineFillMode=1;internal float LineFillSpacing=PolygonFillGeometry.Spacing;internal bool LineFillMirror;
 internal void SetFillSpacing(float value){if(math.isfinite(value)){LineFillSpacing=math.clamp(math.round(value*4)/4,.5f,6);QueueFillPreview();}}
 internal void SetFillMirror(bool value){LineFillMirror=value;QueueFillPreview();}
 internal string LineFillHint="";
 sealed class FillEdge {internal Entity Owner,AutomaticSource;internal int Index,Style,Mode;internal long Fill;internal float Spacing;internal bool Mirror,ManualBoundary;internal Bezier4x3 Curve;}
 sealed class FillRegion {internal List<FillEdge> Edges=new List<FillEdge>();internal List<Bezier4x3> Sides=new List<Bezier4x3>();internal List<float2> Boundary=new List<float2>();internal float3 Origin;internal bool ChevronTip;}
 readonly List<FillRegion> fillPreview=new List<FillRegion>();Entity fillTarget;int fillRevision=-1;
 internal void SelectLineFill(int mode){if(mode<1||mode>3)return;LineFillMode=mode;QueueFillPreview();}

 List<FillEdge> FillEdges(IEnumerable<Entity> owners,long group=0){
  var result=new List<FillEdge>();var seen=new HashSet<Entity>();
  foreach(var e in owners){if(!seen.Add(e)||!LineOwner(e)||!EntityManager.HasBuffer<DrawnLineChoice>(e))continue;
   var b=EntityManager.GetBuffer<DrawnLineChoice>(e,true);for(int i=0;i<b.Length;i++){var c=b[i];
    // Single solid paint has an authoritative 0.15m ink width (not the 1.2m projection box).
    if((c.Style==0||c.Style==1||DrawnLinePolicy.IsFillBoundary(c.Style)&&c.FillGroup!=0)&&(group==0||c.FillGroup==group))result.Add(new FillEdge{Owner=e,Index=i,Style=DrawnLinePolicy.FillColor(c.Style),Fill=c.FillGroup,Mode=c.FillMode,Spacing=c.FillSpacing,Mirror=c.FillMirror,Curve=LineTransform(e,c.Local,false)});
   }
  }result.Sort((a,b)=>a.Style.CompareTo(b.Style));return result;
 }
 internal void FillTool(Entity target,float3 hit,Game.Rendering.OverlayRenderSystem.Buffer buffer,bool apply,bool remove){
  if(FillEditing){if(remove)FillEditCommand("cancel");return;}
  if(FillManualMode){ManualFillTool(target,hit,buffer,apply,remove);return;}
  if(!LineOwner(target))return;
  if(fillRevision!=toolRevision||fillTarget!=target){CacheLinePoints(target);fillPreview.Clear();fillPreview.AddRange(FillRegions(FillEdgesWithAutomatic(lineOwners)));fillPreview.RemoveAll(r=>!r.Edges.Exists(e=>e.Index>=0));fillRevision=toolRevision;fillTarget=target;}
  FillRegion selected=null;foreach(var region in fillPreview)if(PolygonFillGeometry.Contains(region.Boundary,(hit-region.Origin).xz)&&(selected==null||math.abs(PolygonFillGeometry.Area(region.Boundary))<math.abs(PolygonFillGeometry.Area(selected.Boundary))))selected=region;
  LineFillHint=selected==null?"RSIK.Fill.Closed":"RSIK.Fill.Help";
  if(selected==null)return;DrawFillRegion(selected,buffer,false);
  if(LineFillMode==3&&selected.Edges[0].Fill==0&&!remove&&!selected.ChevronTip){LineFillHint="RSIK.Fill.Tip";return;}
  if(!apply&&!remove)return;var captured=selected;
  fillCommandPending=true;
  localStyleCommands.Enqueue(()=>{fillCommandPending=false;if(!FillRegionCurrent(captured))return;
   if(remove){WriteFill(captured,0,LineFillSpacing,LineFillMirror);return;}
   if(FillEditing)return;fillEdit=captured;
   if(captured.Edges[0].Fill!=0){LineFillMode=captured.Edges[0].Mode;LineFillSpacing=captured.Edges[0].Spacing;LineFillMirror=captured.Edges[0].Mirror;}
   LineFillHint="RSIK.Fill.Editing";QueueFillPreview();
  });
 }
 void DirtyRelatedFills(Entity owner){
  if(!EntityManager.Exists(owner)||!EntityManager.HasBuffer<DrawnLineChoice>(owner))return;var ids=new HashSet<long>();foreach(var c in EntityManager.GetBuffer<DrawnLineChoice>(owner,true))if(c.FillGroup!=0)ids.Add(c.FillGroup);if(ids.Count==0)return;
  using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<DrawnLineChoice>()))using(var es=q.ToEntityArray(Allocator.Temp))foreach(var e in es)foreach(var c in EntityManager.GetBuffer<DrawnLineChoice>(e,true))if(ids.Contains(c.FillGroup)){manualDirty.Add(e);break;}
 }
 IEnumerable<int> BuildPolygonFills(Entity owner,Record record,DrawnLineChoice[] choices){
  var ids=new HashSet<long>();foreach(var c in choices)if(c.FillGroup!=0&&c.FillMode>0)ids.Add(c.FillGroup);if(ids.Count==0)yield break;
  Entity[] owners;using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<DrawnLineChoice>()))using(var es=q.ToEntityArray(Allocator.Temp))owners=es.ToArray();
  foreach(long id in ids){var edges=FillEdges(owners,id);if(edges.Count==0)continue;var anchor=edges[0].Owner;foreach(var e in edges)if(e.Owner.Index<anchor.Index)anchor=e.Owner;if(anchor!=owner)continue;
   foreach(var region in FillRegions(edges)){
    if(fillEdit!=null&&region.Edges[0].Fill==fillEdit.Edges[0].Fill)continue;
    fillBuilders++;
    try{foreach(var step in CreateFillSurface(record,region,region.Edges[0].Mode,region.Edges[0].Spacing,region.Edges[0].Mirror))yield return step;}
    finally{fillBuilders--;}
   }
  }
 }
}}
