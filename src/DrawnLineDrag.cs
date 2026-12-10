using System.Collections.Generic;
using System.Linq;
using Colossal.Mathematics;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  enum LineHandle { Start, End, Middle }
  sealed class StrokeEdit {
   internal LineHit Hit;
   internal LineHandle Handle;
   internal DrawnLineChoice Before;
   internal Bezier4x3 Preview;
  }
  sealed class StrokeDrag {
   internal readonly List<StrokeEdit> Edits=new List<StrokeEdit>();
   internal LinePoint Point;
   internal Entity Target;
   internal float3 Press;
   internal int Revision;
   internal bool Moved;
  }
  StrokeDrag strokeDrag;
  int lineEditSession;
  internal bool MovingStroke=>strokeDrag!=null;

  bool StartStrokeDrag(LineHit selected,LineHandle handle,Entity target,float3 hit){
   if(lineMutationPending)return false;
   var curve=selected.Curve;
   var position=handle==LineHandle.Start?curve.a:handle==LineHandle.End?curve.d:Geometry.Position(curve,.5f);
   var drag=new StrokeDrag{Press=hit,Target=target,Revision=toolRevision,
    Point=new LinePoint{Position=position,PointOwner=selected.Owner,Tangent=Geometry.Tangent(curve,handle==LineHandle.Start?0:1)}};
   foreach(var entry in lineHits){
    LineHandle part=handle;
    if(entry!=selected){
     if(handle==LineHandle.Middle)continue;
     // Move only coincident authored endpoints on this deck.
     if(math.distancesq(position,entry.Curve.a)<.0025f)part=LineHandle.Start;
     else if(math.distancesq(position,entry.Curve.d)<.0025f)part=LineHandle.End;
     else continue;
    }
    if(!LineOwner(entry.Owner)||!EntityManager.HasBuffer<DrawnLineChoice>(entry.Owner))return false;
    var choices=EntityManager.GetBuffer<DrawnLineChoice>(entry.Owner,true);
    if(entry.Index>=choices.Length)return false;
    var choice=choices[entry.Index];
    if(!(DrawnLinePolicy.IsLine(choice.Style)||DrawnLinePolicy.IsSidewalkDetail(choice.Style))||
       !Geometry.SameCurve(LineTransform(entry.Owner,choice.Local,false),entry.Curve))return false;
    drag.Edits.Add(new StrokeEdit{Hit=entry,Handle=part,Before=choice,Preview=entry.Curve});
   }
   if(drag.Edits.Count==0)return false;
   strokeDrag=drag;
   return true;
  }

  static Bezier4x3 MoveStrokeHandle(Bezier4x3 curve,LineHandle handle,float3 delta,bool straight){
   if(handle==LineHandle.Middle)
    return straight?Geometry.Line(curve.a,curve.d):DrawnLinePolicy.Bend(curve,Geometry.Position(curve,.5f)+delta);
   bool line=straight||Geometry.SameCurve(curve,Geometry.Line(curve.a,curve.d));
   if(handle==LineHandle.Start){curve.a+=delta;curve.b+=delta;}
   else {curve.d+=delta;curve.c+=delta;}
   return line?Geometry.Line(curve.a,curve.d):curve;
  }

  void UpdateStrokeDrag(Entity target,float3 hit,Game.Rendering.OverlayRenderSystem.Buffer buffer,bool held,bool release,bool reset,bool straight){
   var drag=strokeDrag;
   if(reset||!LineOwner(target)||drag.Revision!=toolRevision||!math.all(math.isfinite(hit))||(!held&&!release)){
    strokeDrag=null;return;
   }
   var delta=hit-drag.Press;
   drag.Moved|=math.lengthsq(delta)>=.09f;
   bool middle=drag.Edits[0].Handle==LineHandle.Middle;
   foreach(var edit in drag.Edits){
    edit.Preview=MoveStrokeHandle(edit.Hit.Curve,edit.Handle,drag.Moved?delta:float3.zero,straight&&(middle||drag.Moved));
    buffer.DrawCurve(new Color(.1f,.85f,1,.9f),edit.Preview,.25f);
   }
   DrawGuidePoint(buffer,middle?Geometry.Position(drag.Edits[0].Preview,.5f):drag.Point.Position+(drag.Moved?delta:float3.zero),Color.white);
   if(!release)return;
   strokeDrag=null;
   if(!drag.Moved&&!(middle&&straight)){
    if(!middle){lineStart=drag.Point;lineStartOwner=drag.Target;lineStarted=true;}
    return;
   }
   if(lineMutationPending)return;
   int session=lineEditSession;
   lineMutationPending=true;
   localStyleCommands.Enqueue(()=>{try{
    if(session==lineEditSession&&drag.Revision==toolRevision){
     if(!CommitStrokeDrag(drag)){
      var first=drag.Edits[0];
      TestTrace.Event("DRAWN_LINE_DRAG_REJECTED",$"owner={first.Hit.Owner} index={first.Hit.Index} fill={first.Before.FillGroup} strokes={drag.Edits.Count}");
      PlayStyleSound(StyleSound.Cancel);
     }
    }
   }finally{if(session==lineEditSession)lineMutationPending=false;}});
  }

  bool CommitStrokeDrag(StrokeDrag drag){
   var groups=new HashSet<long>();
   var changed=new Dictionary<(Entity,int),Bezier4x3>();
   foreach(var edit in drag.Edits){
    var hit=edit.Hit;
    if(!LineOwner(hit.Owner)||!EntityManager.HasBuffer<DrawnLineChoice>(hit.Owner))return false;
    var choices=EntityManager.GetBuffer<DrawnLineChoice>(hit.Owner,true);
    if(hit.Index>=choices.Length||!choices[hit.Index].Equals(edit.Before)||
       !Geometry.SameCurve(LineTransform(hit.Owner,choices[hit.Index].Local,false),hit.Curve))return false;
    if(math.distancesq(edit.Preview.a.xz,edit.Preview.d.xz)<.25f||edit.Before.GuardSurface&&!SafeFreeLine(hit.Owner,edit.Preview))return false;
    changed[(hit.Owner,hit.Index)]=edit.Preview;
    if(edit.Before.FillGroup!=0)groups.Add(edit.Before.FillGroup);
   }
   if(groups.Count!=0){
    var owners=OrderedFillOwners(groups);
    foreach(long group in groups){
     var edges=FillEdges(owners,group);
     foreach(var edit in drag.Edits)if(edit.Before.FillGroup==group&&!edges.Exists(e=>e.Owner==edit.Hit.Owner&&e.Index==edit.Hit.Index))return false;
     foreach(var edge in edges)if(changed.TryGetValue((edge.Owner,edge.Index),out var next))edge.Curve=next;
     if(!CanMoveFillBoundary(edges))return false;
    }
   }
   // The command runs on the main thread. Validate every member before the first write.
   foreach(var edit in drag.Edits){
    var hit=edit.Hit;var choice=edit.Before;
    choice.Local=LineTransform(hit.Owner,edit.Preview,true);
    var choices=EntityManager.GetBuffer<DrawnLineChoice>(hit.Owner);
    choices[hit.Index]=choice;
    manualDirty.Add(hit.Owner);
   }
   DirtyFillGroups(groups);InvalidateToolPreview();lineRevision=-1;targetedActive=true;
   PlayStyleSound(StyleSound.Build);return true;
  }
  static bool CanMoveFillBoundary(List<FillEdge> edges){
   var regions=FillRegions(edges);
   if(regions.Count!=1)return false;
   var region=regions[0];
   if(region.Edges.Count!=edges.Count||region.Sides.Count!=edges.Count)return false;
   // Refuse a repaired gap or a partial T-junction. Every side must still be its full source curve.
   foreach(var edge in edges){
    var reverse=Geometry.Reverse(edge.Curve);
    if(!region.Sides.Exists(side=>Geometry.SameCurve(side,edge.Curve)||Geometry.SameCurve(side,reverse)))return false;
   }
   var ink=edges[0];
   if(ink.Mode==3&&!region.ChevronTip)return false;
   return ink.Mode==1&&ink.StrokeWidth==PolygonFillGeometry.Width?PolygonFillGeometry.Contours(region.Boundary,ink.Spacing).Count>0:
    PolygonFillGeometry.Bands(region.Boundary,ink.Mode,ink.Spacing,ink.Mirror,ink.Angle,ink.StrokeWidth).Any();
  }
 }
}
