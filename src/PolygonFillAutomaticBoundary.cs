using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 // Saved styles 27/28 are non-rendered boundary snapshots, not new road markings.
 // They use the existing owner-local v6 curve representation and fill group.
 List<FillEdge> FillEdgesWithAutomatic(List<Entity> scope,float2 center){
  var result=FillEdges(scope);
  // A valid contour spans at most 128 m. Include the full selectable area
  // while the pointer remains within 32 m of the last search center.
  var min=center-163f;var max=center+163f;
  var added=new List<FillEdge>();var seen=new HashSet<Entity>();
  foreach(var owner in scope){
   if(!LineOwner(owner)||!records.TryGetValue(owner,out var record))continue;
   foreach(var lane in record.EdgePaint){Add(lane,owner);}
   foreach(var lane in record.EdgeJoins){Add(lane,owner);}
  }
  // Do not trace a truncated graph. Normal local streets are well below this cap.
  if(result.Count+added.Count>256){TestTrace.Count("fill.automaticBoundaryLimit");return result;}
  result.AddRange(added);return result;
  void Add(Entity lane,Entity owner){
   if(added.Count>256||!seen.Add(lane)||!Live(lane)||!EntityManager.HasComponent<Curve>(lane)||EntityManager.HasComponent<Game.Tools.Hidden>(lane))return;
   var name=assets.Name(Prefab(lane));int color=name==AssetCatalog.Edge(EdgeStyle.WhiteSolid)?0:name==AssetCatalog.Edge(EdgeStyle.YellowSolid)?1:-1;
   if(color<0)return;
   var curve=CurveOf(lane);var lo=math.min(math.min(curve.a,curve.b),math.min(curve.c,curve.d));var hi=math.max(math.max(curve.a,curve.b),math.max(curve.c,curve.d));
   if(math.any(hi.xz<min)||math.any(lo.xz>max))return;
   foreach(var old in result)if(Geometry.SameCurve(old.Curve,curve)||Geometry.SameCurve(old.Curve,Geometry.Reverse(curve)))return;
   added.Add(new FillEdge{Owner=owner,Index=-1,Style=color,AutomaticSource=lane,Spacing=PolygonFillGeometry.Spacing,Curve=curve});
  }
 }
 bool AutomaticFillEdgeCurrent(FillEdge edge)=>LineOwner(edge.Owner)&&(edge.ManualBoundary||AutomaticFillSourceCurrent(edge));
 bool AutomaticFillSourceCurrent(FillEdge edge)=>Live(edge.AutomaticSource)&&EntityManager.HasComponent<Curve>(edge.AutomaticSource)&&!EntityManager.HasComponent<Game.Tools.Hidden>(edge.AutomaticSource)&&Geometry.SameCurve(CurveOf(edge.AutomaticSource),edge.Curve);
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
   edge.Index=buffer.Length;buffer.Add(new DrawnLineChoice{Style=27+edge.Style,Local=LineTransform(edge.Owner,edge.Curve,true),FillSpacing=edge.Spacing});
  }
  return true;
 }
 void RemoveUnusedFillBoundaries(FillRegion region){
  var owners=new HashSet<Entity>();foreach(var edge in region.Edges)owners.Add(edge.Owner);
  foreach(var owner in owners){var buffer=EntityManager.GetBuffer<DrawnLineChoice>(owner);for(int i=buffer.Length-1;i>=0;i--)if(DrawnLinePolicy.IsFillBoundary(buffer[i].Style)&&buffer[i].FillGroup==0)buffer.RemoveAt(i);}
 }
}}
