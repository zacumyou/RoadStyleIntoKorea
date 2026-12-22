using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 // Saved styles 27/28 are non-rendered boundary snapshots, not new road markings.
 // They use the existing owner-local v6 curve representation and fill group.
 List<FillEdge> FillEdgesWithAutomatic(List<Entity> scope,float2 center,float radius=163f){
  var result=FillEdges(scope);
  // A valid contour spans at most 128 m. Include the full selectable area
  // while the pointer remains within 32 m of the last search center.
  var min=center-radius;var max=center+radius;
  var added=new List<FillEdge>();var seen=new HashSet<Entity>();
  foreach(var owner in scope){
   if(!LineOwner(owner))continue;
   // Vanilla roads may never have been styled. SubLane excludes RSIK-generated paint.
   foreach(var lane in Lanes(owner))Add(lane,owner,true);
   if(manualRecords.TryGetValue(owner,out var drawn))foreach(var lane in drawn.Paint)Add(lane,owner,manual:true);
   if(!records.TryGetValue(owner,out var record))continue;
   foreach(var lane in record.EdgePaint)Add(lane,owner);
   foreach(var lane in record.EdgeJoins)Add(lane,owner);
   foreach(var lane in record.CenterPaint)Add(lane,owner);
   foreach(var lane in record.Paint)Add(lane,owner);
  }
  // Do not trace a truncated graph. Normal local streets are well below this cap.
  if(result.Count+added.Count>256){
   // Retry a complete smaller neighbourhood instead of dropping all native paint.
   if(radius>80)return FillEdgesWithAutomatic(scope,center,80);
   if(radius>48)return FillEdgesWithAutomatic(scope,center,48);
   TestTrace.Count("fill.automaticBoundaryLimit");return result;
  }
  result.AddRange(added);return result;
  void Add(Entity lane,Entity owner,bool native=false,bool manual=false){
   if(added.Count>256||!seen.Add(lane)||!Live(lane)||!EntityManager.HasComponent<Curve>(lane)||EntityManager.HasComponent<Game.Tools.Hidden>(lane))return;
   if(EntityManager.HasComponent<OriginalPaintHidden>(lane)||EntityManager.HasComponent<IndividuallyRemovedPaint>(lane))return;
   if(native&&(EntityManager.HasComponent<MasterLane>(lane)||EntityManager.HasComponent<CarLane>(lane)))return;
   var name=assets.Name(Prefab(lane));
   // Authored white/yellow solids are already present as editable full curves.
   if(manual&&(name==DrawnLinePolicy.Assets[0]||name==DrawnLinePolicy.Assets[1]))return;
   int color=UTurnPolicy.CenterLine(name)?1:IsNativeEdgeLine(name)||MarkingPolicy.IsLaneDivider(name)?0:-1;
   if(!native&&color<0){
    for(int i=0;i<=14;i++)if(i!=3&&name==DrawnLinePolicy.Assets[i]){color=i==1||i==2||i>=5&&i<=8?1:0;break;}
    if(name==DrawnLinePolicy.Assets[DrawnLinePolicy.UrbanDivider])color=0;
   }
   if(color<0)return;
   var curve=CurveOf(lane);var lo=math.min(math.min(curve.a,curve.b),math.min(curve.c,curve.d));var hi=math.max(math.max(curve.a,curve.b),math.max(curve.c,curve.d));
   if(math.any(hi.xz<min)||math.any(lo.xz>max))return;
   foreach(var old in result)if(Geometry.SameCurve(old.Curve,curve)||Geometry.SameCurve(old.Curve,Geometry.Reverse(curve)))return;
   foreach(var old in added)if(Geometry.SameCurve(old.Curve,curve)||Geometry.SameCurve(old.Curve,Geometry.Reverse(curve)))return;
   added.Add(new FillEdge{Owner=owner,Index=-1,Style=color,AutomaticSource=lane,Spacing=PolygonFillGeometry.Spacing,Curve=curve});
  }
 }
 bool AutomaticFillEdgeCurrent(FillEdge edge)=>LineOwner(edge.Owner)&&(edge.ManualBoundary||AutomaticFillSourceCurrent(edge));
 bool AutomaticFillSourceCurrent(FillEdge edge)=>Live(edge.AutomaticSource)&&!EntityManager.HasComponent<OriginalPaintHidden>(edge.AutomaticSource)&&!EntityManager.HasComponent<IndividuallyRemovedPaint>(edge.AutomaticSource)&&EntityManager.HasComponent<Curve>(edge.AutomaticSource)&&!EntityManager.HasComponent<Game.Tools.Hidden>(edge.AutomaticSource)&&Geometry.SameCurve(CurveOf(edge.AutomaticSource),edge.Curve);
 bool SaveAutomaticFillEdges(FillRegion region,int mode){
  var counts=new Dictionary<Entity,int>();
  foreach(var edge in region.Edges)if(edge.Index<0){if(mode==0)return false;counts.TryGetValue(edge.Owner,out int n);counts[edge.Owner]=n+1;}
  FillEdge opening=null;
  if(mode!=0&&region.Opening.HasValue){
   var anchor=region.Edges[0];
   opening=new FillEdge{Owner=anchor.Owner,Index=-1,Style=anchor.Style,Spacing=anchor.Spacing,ManualBoundary=true,Curve=region.Opening.Value};
   counts.TryGetValue(anchor.Owner,out int existing);counts[anchor.Owner]=existing+1;
  }
  foreach(var pair in counts){int existing=EntityManager.HasBuffer<DrawnLineChoice>(pair.Key)?EntityManager.GetBuffer<DrawnLineChoice>(pair.Key,true).Length:0;if(existing+pair.Value>128){LineFillHint="RSIK.Fill.Changed";TestTrace.Event("FILL_BOUNDARY_LIMIT",$"owner={pair.Key} count={existing} added={pair.Value}");return false;}}
  if(opening!=null){region.Edges.Add(opening);region.Opening=null;}
  foreach(var edge in region.Edges)if(edge.Index<0){
   var buffer=EntityManager.HasBuffer<DrawnLineChoice>(edge.Owner)?EntityManager.GetBuffer<DrawnLineChoice>(edge.Owner):EntityManager.AddBuffer<DrawnLineChoice>(edge.Owner);
   // Phase is unused on hidden boundaries. 1 marks shoulders and 2 marks a keep-clear box.
   edge.Original=null;edge.Index=buffer.Length;buffer.Add(new DrawnLineChoice{Style=27+edge.Style,Local=LineTransform(edge.Owner,edge.Curve,true),Phase=edge.Shoulder?1f:edge.KeepClear?2f:0f,FillSpacing=edge.Spacing});
  }
  return true;
 }
 void RemoveUnusedFillBoundaries(FillRegion region){
  var owners=new HashSet<Entity>();foreach(var edge in region.Edges)owners.Add(edge.Owner);
  foreach(var owner in owners){var buffer=EntityManager.GetBuffer<DrawnLineChoice>(owner);for(int i=buffer.Length-1;i>=0;i--)if(DrawnLinePolicy.IsFillBoundary(buffer[i].Style)&&buffer[i].FillGroup==0)buffer.RemoveAt(i);}
 }
}}
