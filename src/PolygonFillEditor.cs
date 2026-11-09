using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 FillRegion fillEdit;Record fillEditVisual,fillEditBuilding;IEnumerator<int> fillEditWork;
 bool fillEditPending;float fillEditAt;
 int fillBuilders;
 bool fillCommandPending;
 readonly HashSet<Unity.Entities.Entity> fillRestoreOwners=new HashSet<Unity.Entities.Entity>();
 internal bool FillInputLocked=>fillCommandPending||FillPreviewBusy||fillBuilders>0||fillRestoreOwners.Count>0;
 internal bool FillPreviewValid;
 internal bool FillEditing=>fillEdit!=null;
 internal bool FillPreviewBusy=>fillEditPending||fillEditWork!=null||fillSurfaceQueue.Count>0;
 void QueueFillPreview(){if(!FillEditing)return;FillPreviewValid=false;fillEditPending=true;fillEditAt=UnityEngine.Time.realtimeSinceStartup+.08f;}
 bool FillRegionCurrent(FillRegion region){
  foreach(var edge in region.Edges){if(edge.Index<0){if(!AutomaticFillEdgeCurrent(edge))return false;continue;}if(!LineOwner(edge.Owner)||!EntityManager.HasBuffer<DrawnLineChoice>(edge.Owner))return false;var b=EntityManager.GetBuffer<DrawnLineChoice>(edge.Owner,true);
   if(edge.Index>=b.Length)return false;var c=b[edge.Index];if(DrawnLinePolicy.FillColor(c.Style)!=edge.Style||c.FillGroup!=edge.Fill||c.FillMode!=edge.Mode||c.FillSpacing!=edge.Spacing||c.FillMirror!=edge.Mirror||!Geometry.SameCurve(LineTransform(edge.Owner,c.Local,false),edge.Curve))return false;
  }return true;
 }
 void DirtyFillRegion(FillRegion region){foreach(var edge in region.Edges)if(Live(edge.Owner)){manualDirty.Add(edge.Owner);fillRestoreOwners.Add(edge.Owner);}targetedActive=true;InvalidateToolPreview();fillRevision=-1;}
 void WriteFill(FillRegion region,int mode,float spacing,bool mirror,Record preview=null){
  if(!FillRegionCurrent(region))return;long id=mode==0?0:region.Edges[0].Fill;if(mode!=0&&id==0)id=BitConverter.ToInt64(Guid.NewGuid().ToByteArray(),0);
  if(!SaveAutomaticFillEdges(region,mode)){if(preview!=null)ReleaseFillVisuals(preview);DirtyFillRegion(region);return;}
  foreach(var edge in region.Edges){var b=EntityManager.GetBuffer<DrawnLineChoice>(edge.Owner);var c=b[edge.Index];c.FillGroup=id;c.FillMode=mode;c.FillSpacing=spacing;c.FillMirror=mirror;b[edge.Index]=c;}
  if(mode==0)RemoveUnusedFillBoundaries(region);
  var anchor=region.Edges[0].Owner;
  foreach(var edge in region.Edges)if(edge.Owner.Index<anchor.Index)anchor=edge.Owner;
  if(preview!=null && manualRecords.TryGetValue(anchor,out var record) && !manualDirty.Contains(anchor) && drawnWorkOwner!=anchor){
   foreach(var visual in preview.Fills){visual.Group=id;record.Fills.Add(visual);}
   preview.Fills.Clear();
   fillRevision=-1;InvalidateToolPreview();
  }else{
   if(preview!=null)ReleaseFillVisuals(preview);
   DirtyFillRegion(region);
  }
  PlayStyleSound(mode==0?StyleSound.Remove:StyleSound.Build);TestTrace.Event("POLYGON_FILL",$"mode={mode} edges={region.Edges.Count} group={id} spacing={spacing} mirror={mirror}");
 }
 internal void FillEditCommand(string command){
  if(command!="confirm"&&command!="cancel"&&command!="delete")return;
  var captured=fillEdit;if(captured==null||FillInputLocked)return;int mode=LineFillMode;float spacing=LineFillSpacing;bool mirror=LineFillMirror;
  fillCommandPending=true;
  localStyleCommands.Enqueue(()=>{fillCommandPending=false;if(fillEdit!=captured)return;
   if(command=="cancel"){CancelFillEditNow();return;}
   if(command=="confirm"&&(!FillPreviewValid||FillPreviewBusy))return;
   if(command=="confirm"&&mode==3&&!captured.ChevronTip){LineFillHint="RSIK.Fill.Tip";return;}
   if(!FillRegionCurrent(captured)){CancelFillEditNow();LineFillHint="RSIK.Fill.Changed";return;}
   var preview=command=="confirm"?fillEditVisual:null;
   if(preview!=null)fillEditVisual=null;
   ClearFillPreview();fillEdit=null;WriteFill(captured,command=="delete"?0:mode,spacing,mirror,preview);LineFillHint="RSIK.Fill.Closed";
  });
 }
 void ClearFillPreview(){FillPreviewValid=false;fillEditPending=false;fillEditWork?.Dispose();fillEditWork=null;if(fillEditBuilding!=null)ReleaseFillVisuals(fillEditBuilding);if(fillEditVisual!=null)ReleaseFillVisuals(fillEditVisual);fillEditBuilding=fillEditVisual=null;}
 void CancelFillEditNow(){manualFillPoints.Clear();var previous=fillEdit;fillEdit=null;ClearFillPreview();if(previous!=null)DirtyFillRegion(previous);LineFillHint="";}
 internal void CancelFillEdit(){manualFillPoints.Clear();if(fillEdit==null)return;var captured=fillEdit;localStyleCommands.Enqueue(()=>{if(fillEdit==captured)CancelFillEditNow();});}
 void TickFillEditor(){
  if(fillRestoreOwners.Count>0)fillRestoreOwners.RemoveWhere(owner=>!Live(owner)||(!manualDirty.Contains(owner)&&drawnWorkOwner!=owner));
  if(fillEdit==null)return;if(!FillRegionCurrent(fillEdit)){CancelFillEditNow();LineFillHint="RSIK.Fill.Changed";return;}
  if(fillEditPending&&UnityEngine.Time.realtimeSinceStartup>=fillEditAt){
   fillEditWork?.Dispose();fillEditWork=null;if(fillEditBuilding!=null)ReleaseFillVisuals(fillEditBuilding);fillEditBuilding=null;fillEditPending=false;
   if(LineFillMode==3&&!fillEdit.ChevronTip){LineFillHint="RSIK.Fill.Tip";return;}
   fillEditBuilding=new Record();fillEditWork=CreateFillSurface(fillEditBuilding,fillEdit,LineFillMode,LineFillSpacing,LineFillMirror).GetEnumerator();LineFillHint="RSIK.Fill.Editing";
  }
  if(fillEditWork==null)return;var watch=System.Diagnostics.Stopwatch.StartNew();
  try{for(int n=0;n<32&&watch.Elapsed.TotalMilliseconds<2;n++){
   if(fillEditWork.MoveNext())continue;
   fillEditWork.Dispose();fillEditWork=null;
   // Replace only this group's fill; the authored outer lines stay untouched.
   long group=fillEdit.Edges[0].Fill;if(group!=0)foreach(var record in manualRecords.Values)for(int i=record.Fills.Count-1;i>=0;i--)if(record.Fills[i].Group==group){ReleaseFillVisual(record.Fills[i]);record.Fills.RemoveAt(i);}
   if(fillEditVisual!=null)ReleaseFillVisuals(fillEditVisual);fillEditVisual=fillEditBuilding;fillEditBuilding=null;FillPreviewValid=false;foreach(var v in fillEditVisual.Fills)if(v.Areas.Count>0||v.Lines.Paint.Count>0)FillPreviewValid=true;break;
  }}catch(Exception e){ClearFillPreview();LineFillHint="RSIK.Fill.Unavailable";TestTrace.Event("ERROR","Fill preview "+e);}
 }
 void DrawFillRegion(FillRegion region,Game.Rendering.OverlayRenderSystem.Buffer buffer,bool focused){foreach(var side in region.Sides)buffer.DrawCurve(focused?new Color(1,.75f,.1f,.95f):new Color(.1f,.85f,1,.85f),side,.22f);}
 internal void DrawFocusedFill(Game.Rendering.OverlayRenderSystem.Buffer buffer){if(fillEdit!=null)DrawFillRegion(fillEdit,buffer,true);}
}}
