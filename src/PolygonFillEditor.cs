using System;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 FillRegion fillEdit;Record fillEditVisual,fillEditBuilding;IEnumerator<int> fillEditWork;
 bool fillEditPending;float fillEditAt;
 bool fillEditSaved;int fillEditOriginalDecal;int fillEditOriginalMode;float fillEditOriginalSpacing,fillEditOriginalAngle,fillEditOriginalWidth;bool fillEditOriginalMirror;
 int fillBuilders;
 bool fillCommandPending;
 readonly HashSet<Unity.Entities.Entity> fillRestoreOwners=new HashSet<Unity.Entities.Entity>();
 // Repainting saved regions is background work. It must not dim the entire menu.
 internal bool FillMenuLocked=>fillCommandPending||fillEditPending||fillEditWork!=null||fillPreviewSurfaces>0||fillRestoreOwners.Count>0;
 internal bool FillInputLocked=>fillCommandPending||FillPreviewBusy||fillBuilders>0||fillRestoreOwners.Count>0;
 internal bool FillPreviewValid;
 internal bool FillEditing=>fillEdit!=null;
 internal bool FillPreviewBusy=>fillEditPending||fillEditWork!=null||fillSurfaceQueue.Count>0;
 void QueueFillPreview(){if(!FillEditing)return;FillPreviewValid=false;fillEditPending=true;fillEditAt=UnityEngine.Time.realtimeSinceStartup+.08f;}
 bool FillRegionCurrent(FillRegion region){
  if(region.JunctionRevision.HasValue&&region.JunctionRevision.Value!=toolRevision)return false;
  foreach(var item in region.Edges){var edge=item.Original??item;if(edge.Index<0){if(!AutomaticFillEdgeCurrent(edge))return false;continue;}if(!LineOwner(edge.Owner)||!EntityManager.HasBuffer<DrawnLineChoice>(edge.Owner))return false;var b=EntityManager.GetBuffer<DrawnLineChoice>(edge.Owner,true);
   if(edge.Index>=b.Length)return false;var c=b[edge.Index];if(DrawnLinePolicy.FillColor(c.Style)!=edge.Style||c.FillGroup!=edge.Fill||c.FillMode!=edge.Mode||c.FillDecal!=edge.Decal||c.FillSpacing!=edge.Spacing||c.FillMirror!=edge.Mirror||c.FillAngle!=edge.Angle||PolygonFillGeometry.NormalizeWidth(c.FillWidth)!=edge.StrokeWidth||!Geometry.SameCurve(LineTransform(edge.Owner,c.Local,false),edge.Curve))return false;
  }return true;
 }
 void DirtyFillRegion(FillRegion region){foreach(var edge in region.Edges)if(Live(edge.Owner)){manualDirty.Add(edge.Owner);fillRestoreOwners.Add(edge.Owner);}targetedActive=true;InvalidateToolPreview();fillRevision=-1;}
 bool PersistFill(FillRegion region,int mode,float spacing,bool mirror,float angle,float strokeWidth,out long id,int decal=-1){
  id=0;if(!FillRegionCurrent(region))return false;
  id=mode==0?0:region.Edges[0].Fill;if(mode!=0&&id==0)id=BitConverter.ToInt64(Guid.NewGuid().ToByteArray(),0);
  if(!SaveAutomaticFillEdges(region,mode))return false;
  var old=region.Edges[0];
  if(old.Shoulder&&(old.Fill==0||mode!=old.Mode||old.Mirror!=mirror||old.Angle!=angle||old.Spacing!=spacing))
   InvalidateShoulderRuns(old.Owner);
  region.JunctionRevision=null;
  HashSet<Entity> changedOwners=null;
  foreach(var edge in region.Edges){var b=EntityManager.GetBuffer<DrawnLineChoice>(edge.Owner);var c=b[edge.Index];
   if(c.FillGroup!=id){if(changedOwners==null)changedOwners=new HashSet<Entity>();changedOwners.Add(edge.Owner);}
   c.FillGroup=id;c.FillMode=mode;if(decal>=0)c.FillDecal=decal;c.FillSpacing=spacing;c.FillMirror=mirror;c.FillAngle=angle;c.FillWidth=mode==0?PolygonFillGeometry.Width:strokeWidth;b[edge.Index]=c;
   edge.Fill=id;edge.Mode=mode;edge.Decal=c.FillDecal;edge.Spacing=spacing;edge.Mirror=mirror;edge.Angle=angle;edge.StrokeWidth=c.FillWidth;
  }
  if(mode==0)RemoveUnusedFillBoundaries(region);
  if(changedOwners!=null)foreach(var owner in changedOwners)RefreshFillOwner(owner);
  fillRevision=-1;InvalidateToolPreview();return true;
 }
 void SaveFillEdit(){
  if(!FillPreviewValid||fillEdit==null)return;
  int originalDecal=fillEdit.Edges[0].Decal;int originalMode=fillEdit.Edges[0].Mode;float originalSpacing=fillEdit.Edges[0].Spacing,originalAngle=fillEdit.Edges[0].Angle,originalWidth=fillEdit.Edges[0].StrokeWidth;bool originalMirror=fillEdit.Edges[0].Mirror;
  if(!PersistFill(fillEdit,LineFillMode,LineFillSpacing,LineFillMirror,LineFillAngle,LineFillWidth,out long id,LineFillDecal)){FillPreviewValid=false;return;}
  if(!fillEditSaved){fillEditOriginalDecal=originalDecal;fillEditOriginalMode=originalMode;fillEditOriginalSpacing=originalSpacing;fillEditOriginalMirror=originalMirror;fillEditOriginalAngle=originalAngle;fillEditOriginalWidth=originalWidth;fillEditSaved=true;}
  foreach(var visual in fillEditVisual.Fills)visual.Group=id;
  if(originalMode==0)PlayStyleSound(StyleSound.Build);
  TestTrace.Event("POLYGON_FILL_AUTOSAVE",$"group={id} mode={LineFillMode} spacing={LineFillSpacing} mirror={LineFillMirror} angle={LineFillAngle} edges={fillEdit.Edges.Count}");
 }
 void WriteFill(FillRegion region,int mode,float spacing,bool mirror,float angle,float strokeWidth,Record preview=null,int decal=-1,bool sound=true){
  if(!PersistFill(region,mode,spacing,mirror,angle,strokeWidth,out long id,decal)){if(preview!=null)ReleaseFillVisuals(preview);DirtyFillRegion(region);return;}
  var anchor=region.Edges[0].Owner;
  foreach(var edge in region.Edges)if(edge.Owner.Index<anchor.Index)anchor=edge.Owner;
  if(preview!=null && manualRecords.TryGetValue(anchor,out var record) && !manualDirty.Contains(anchor) && drawnWorkOwner!=anchor){
   foreach(var visual in preview.Fills){visual.Group=id;record.Fills.Add(visual);TrackFillVisual(anchor,visual);}
   preview.Fills.Clear();
   fillRevision=-1;InvalidateToolPreview();
  }else{
   if(preview!=null)ReleaseFillVisuals(preview);
   DirtyFillRegion(region);
  }
  if(sound)PlayStyleSound(mode==0?StyleSound.Remove:StyleSound.Build);TestTrace.Event("POLYGON_FILL",$"mode={mode} edges={region.Edges.Count} group={id} spacing={spacing} mirror={mirror} angle={angle}");
 }
 // A stored right shoulder has the absolute reflection baked into it.
 // Do not feed that reflection back into the next placement.
 (bool Mirror,float Angle)? shoulderBrush;
 void RestoreShoulderBrush(){
  if(!shoulderBrush.HasValue)return;
  LineFillMirror=shoulderBrush.Value.Mirror;
  LineFillAngle=shoulderBrush.Value.Angle;
  shoulderBrush=null;
 }
 internal void FillEditCommand(string command){
  if(command!="confirm"&&command!="cancel"&&command!="delete")return;
  var captured=fillEdit;if(captured==null||FillInputLocked)return;int mode=LineFillMode;float spacing=LineFillSpacing,angle=LineFillAngle,strokeWidth=LineFillWidth;bool mirror=LineFillMirror;
  fillCommandPending=true;
  EnqueueFillCommand(()=>{fillCommandPending=false;if(fillEdit!=captured)return;
   if(command=="cancel"){CancelFillEditNow(true);return;}
   if(command=="confirm"&&(!FillPreviewValid||FillPreviewBusy))return;
   if(command=="confirm"&&mode==3&&!captured.ChevronTip){LineFillHint="RSIK.Fill.Tip";return;}
   if(!FillRegionCurrent(captured)){CancelFillEditNow();LineFillHint="RSIK.Fill.Changed";return;}
   var preview=command=="confirm"?fillEditVisual:null;
   if(preview!=null)fillEditVisual=null;
   ClearFillPreview();fillEdit=null;RestoreShoulderBrush();fillEditSaved=false;WriteFill(captured,command=="delete"?0:mode,spacing,mirror,angle,strokeWidth,preview);LineFillHint=FillShoulderMode?"":"RSIK.Fill.Closed";
  });
 }
 void ClearFillPreview(){FillPreviewValid=false;fillEditPending=false;fillEditWork?.Dispose();fillEditWork=null;if(fillEditBuilding!=null)ReleaseFillVisuals(fillEditBuilding);if(fillEditVisual!=null)ReleaseFillVisuals(fillEditVisual);fillEditBuilding=fillEditVisual=null;}
 void CancelFillEditNow(bool rollback=false){
  CancelShoulderStroke();
  manualFillPoints.Clear();var previous=fillEdit;bool restore=rollback&&fillEditSaved&&previous!=null&&FillRegionCurrent(previous);
  fillEdit=null;RestoreShoulderBrush();ClearFillPreview();fillEditSaved=false;
  if(restore)WriteFill(previous,fillEditOriginalMode,fillEditOriginalSpacing,fillEditOriginalMirror,fillEditOriginalAngle,fillEditOriginalWidth,decal:fillEditOriginalDecal,sound:false);
  else if(previous!=null)DirtyFillRegion(previous);
  if(rollback&&previous!=null)PlayStyleSound(StyleSound.Cancel);
  LineFillHint="";
 }
 internal void CancelFillEdit(){CancelShoulderStroke();CloseFillContext();HighlightFill(null);manualFillPoints.Clear();if(fillEdit==null)return;var captured=fillEdit;localStyleCommands.Enqueue(()=>{if(fillEdit==captured)CancelFillEditNow();});}
 void TickFillEditor(){
  if(FillShoulderMode&&!FillEditing)LineFillMode=2;
  if(fillContext!=null&&!FillRegionCurrent(fillContext))CloseFillContext();
  if(fillRestoreOwners.Count>0)fillRestoreOwners.RemoveWhere(owner=>!Live(owner)||(!manualDirty.Contains(owner)&&drawnWorkOwner!=owner));
  if(fillEdit==null)return;if(!FillRegionCurrent(fillEdit)){CancelFillEditNow();LineFillHint="RSIK.Fill.Changed";return;}
  if(fillEditPending&&UnityEngine.Time.realtimeSinceStartup<fillEditAt)return;
  if(fillEditPending){
   fillEditWork?.Dispose();fillEditWork=null;if(fillEditBuilding!=null)ReleaseFillVisuals(fillEditBuilding);fillEditBuilding=null;fillEditPending=false;
   if(LineFillMode==3&&!fillEdit.ChevronTip){LineFillHint="RSIK.Fill.Tip";return;}
   fillEditBuilding=new Record();fillEditWork=CreateFillSurface(fillEditBuilding,fillEdit,LineFillMode,LineFillSpacing,LineFillMirror,LineFillAngle,LineFillWidth,DisplayedFillDecal-1).GetEnumerator();LineFillHint="RSIK.Fill.Editing";
  }
  if(fillEditWork==null)return;var watch=System.Diagnostics.Stopwatch.StartNew();
  try{for(int n=0;n<32&&watch.Elapsed.TotalMilliseconds<2;n++){
   if(fillEditWork.MoveNext())continue;
   fillEditWork.Dispose();fillEditWork=null;
   // Replace only this group's fill; the authored outer lines stay untouched.
   long group=fillEdit.Edges[0].Fill;if(group!=0&&fillBoundaries.TryGet(fillEdit.Edges[0].Owner,out var linked)){
    // Releasing a visual also updates this index. Snapshot just the matching group.
    var stale=new List<FillVisual>();foreach(var visual in linked)if(visual.Group==group)stale.Add(visual);
    foreach(var visual in stale){if(manualRecords.TryGetValue(visual.Anchor,out var record))record.Fills.Remove(visual);ReleaseFillVisual(visual);}
   }
   if(fillEditVisual!=null)ReleaseFillVisuals(fillEditVisual);fillEditVisual=fillEditBuilding;fillEditBuilding=null;FillPreviewValid=false;foreach(var v in fillEditVisual.Fills)if(v.Areas.Count>0||v.Lines.Paint.Count>0)FillPreviewValid=true;SaveFillEdit();break;
  }}catch(Exception e){ClearFillPreview();LineFillHint="RSIK.Fill.Unavailable";TestTrace.Event("ERROR","Fill preview "+e);}
 }
 void DrawFillRegion(FillRegion region,Game.Rendering.OverlayRenderSystem.Buffer buffer,bool focused){foreach(var side in region.Sides)buffer.DrawCurve(focused?new Color(1,.75f,.1f,.95f):new Color(.1f,.85f,1,.85f),side,.22f);}
 readonly ShoulderStroke shoulderStroke=new ShoulderStroke();
 internal void CancelShoulderStroke()=>shoulderStroke.Clear();
 bool ShoulderAdjacent(Entity a,Entity b){
  if(a==b)return true;
  bool Linked(Entity road,Entity node){
   if(!LineRoad(road)||!LineNode(node))return false;
   var e=EntityManager.GetComponentData<Game.Net.Edge>(road);
   return e.m_Start==node||e.m_End==node;
  }
  return Linked(a,b)||Linked(b,a);
 }
 internal void FinishShoulderStroke(){
  if(shoulderStroke.Parts.Count==0)return;
  var batch=shoulderStroke.Parts.ToArray();shoulderStroke.Clear();
  if(!FillShoulderMode||FillEditing||FillInputLocked)return;
  var spacing=LineFillSpacing;var angle=LineFillAngle;var mirror=LineFillMirror;
  var width=LineFillWidth;int decal=DisplayedFillDecal;
  fillCommandPending=true;
  localStyleCommands.Enqueue(()=>{
   fillCommandPending=false;
   if(!FillShoulderMode||FillEditing)return;
   // Check the whole stroke before the first append invalidates toolRevision.
   var additions=new Dictionary<Entity,int>();
   foreach(var r in batch){
    if(!FillRegionCurrent(r)){LineFillHint="RSIK.Fill.Changed";return;}
    if(r.Edges[0].Fill!=0)continue;
    var owner=r.Edges[0].Owner;
    if(!additions.TryGetValue(owner,out int count))count=EntityManager.HasBuffer<DrawnLineChoice>(owner)?EntityManager.GetBuffer<DrawnLineChoice>(owner,true).Length:0;
    if(count+r.Edges.Count>128){LineFillHint="RSIK.Fill.Changed";return;}
    additions[owner]=count+r.Edges.Count;
   }
   // One direction for the connected stroke. Prefer edge lanes over turning lanes.
   bool? right=null;
   foreach(var r in batch){
    var road=r.Edges[0].Owner;
    if(!LineRoad(road))continue;
    right=ShoulderRight(r,RoadBoundaryLanes(road).ConvertAll(CurveOf));
    if(right.HasValue)break;
   }
   if(!right.HasValue){
    var drives=new List<Colossal.Mathematics.Bezier4x3>();
    foreach(var road in ShoulderNeighbors(batch[0].Edges[0].Owner))
     if(LineRoad(road))drives.AddRange(RoadBoundaryLanes(road).ConvertAll(CurveOf));
    right=ShoulderRight(batch[0],drives);
   }
   if(right==true){mirror=!mirror;angle=PolygonFillGeometry.NormalizeAngle(-angle);}
   foreach(var r in batch){
    r.JunctionRevision=null;
    WriteFill(r,2,spacing,mirror,angle,width,decal:decal,sound:false);
   }
   PlayStyleSound(StyleSound.Build);
  });
 }
 internal void DrawFocusedFill(Game.Rendering.OverlayRenderSystem.Buffer buffer){
  foreach(var r in shoulderStroke.Parts)DrawFillRegion(r,buffer,true);
  if(fillContext!=null){HighlightFill(fillContext);DrawFillRegion(fillContext,buffer,true);}if(fillEdit!=null)DrawFillRegion(fillEdit,buffer,true);}
}}
