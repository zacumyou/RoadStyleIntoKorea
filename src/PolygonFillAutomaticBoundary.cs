using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 // Saved styles 27/28 are non-rendered boundary snapshots, not new road markings.
 // They use the existing owner-local v6 curve representation and fill group.
 List<FillEdge> FillEdgesWithAutomatic(IEnumerable<Entity> owners){
  var scope=new List<Entity>(owners);var result=FillEdges(scope);
  bool any=false;float3 min=new float3(float.MaxValue),max=new float3(float.MinValue);
  foreach(var edge in result)if(edge.Fill==0){any=true;var c=edge.Curve;min=math.min(min,math.min(math.min(c.a,c.b),math.min(c.c,c.d)));max=math.max(max,math.max(math.max(c.a,c.b),math.max(c.c,c.d)));}
  if(!any)return result;
  min-=new float3(3,.45f,3);max+=new float3(3,.45f,3);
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
   if(math.any(hi<min)||math.any(lo>max))return;
   foreach(var old in result)if(Geometry.SameCurve(old.Curve,curve)||Geometry.SameCurve(old.Curve,Geometry.Reverse(curve)))return;
   added.Add(new FillEdge{Owner=owner,Index=-1,Style=color,AutomaticSource=lane,Spacing=PolygonFillGeometry.Spacing,Curve=curve});
  }
 }
 bool AutomaticFillEdgeCurrent(FillEdge edge)=>LineOwner(edge.Owner)&&(edge.ManualBoundary||AutomaticFillSourceCurrent(edge));
 bool AutomaticFillSourceCurrent(FillEdge edge)=>Live(edge.AutomaticSource)&&EntityManager.HasComponent<Curve>(edge.AutomaticSource)&&!EntityManager.HasComponent<Game.Tools.Hidden>(edge.AutomaticSource)&&Geometry.SameCurve(CurveOf(edge.AutomaticSource),edge.Curve);
 bool SaveAutomaticFillEdges(FillRegion region,int mode){
  var counts=new Dictionary<Entity,int>();
  foreach(var edge in region.Edges)if(edge.Index<0){if(mode==0)return false;counts.TryGetValue(edge.Owner,out int n);counts[edge.Owner]=n+1;}
  foreach(var pair in counts){int existing=EntityManager.HasBuffer<DrawnLineChoice>(pair.Key)?EntityManager.GetBuffer<DrawnLineChoice>(pair.Key,true).Length:0;if(existing+pair.Value>128){LineFillHint="RSIK.Fill.Changed";TestTrace.Event("FILL_BOUNDARY_LIMIT",$"owner={pair.Key} count={existing} added={pair.Value}");return false;}}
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
