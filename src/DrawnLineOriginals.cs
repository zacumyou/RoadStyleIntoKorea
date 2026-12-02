using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea { public partial class StyleSystem {
 // The derivative is a nonnegative blend of the three cubic control differences.
 // If each advances along the chord by at least its rise, every tangent is <=45 degrees.
 static bool ModeratePaintSlope(Bezier4x3 c){
  var chord=math.normalizesafe(c.d.xz-c.a.xz);
  bool Advances(float3 delta)=>math.dot(delta.xz,chord)>math.abs(delta.y)+.001f;
  return Advances(c.b-c.a)&&Advances(c.c-c.b)&&Advances(c.d-c.c);
 }
 // Reversible, owner-local presentation change. Never touch driving lanes or other mod paint.
 IEnumerable<int> HideDrawnLineOriginals(Entity owner,Record record,DrawnLineChoice[] choices,List<Bezier4x3>[] visible){
  var replacements=new List<(Geometry.Arc Arc,bool Moderate)>();
  var nearby=new List<Geometry.Arc>();
  for(int i=0;i<choices.Length;i++)if(visible[i]!=null&&assets.Get(DrawnLinePolicy.Assets[choices[i].Style])!=Entity.Null)
   foreach(var curve in visible[i])replacements.Add((new Geometry.Arc(curve),ModeratePaintSlope(curve)));
  if(replacements.Count==0)yield break;
  foreach(var lane in Lanes(owner)){
   if(!Live(lane)||!EntityManager.HasComponent<SecondaryLane>(lane)||!EntityManager.HasComponent<Curve>(lane)||EntityManager.HasComponent<CarLane>(lane)||EntityManager.HasComponent<PedestrianLane>(lane)||EntityManager.HasComponent<GeneratedPaint>(lane)||EntityManager.HasComponent<Game.Tools.Hidden>(lane)||EntityManager.HasComponent<OriginalPaintHidden>(lane))continue;
   var prefab=Prefab(lane);var name=assets.Name(prefab);
   if(!UTurnPolicy.CenterLine(name)&&!MarkingPolicy.IsLaneDivider(name)&&name.IndexOf("Edge Line",System.StringComparison.OrdinalIgnoreCase)<0)continue;
   if(!EntityManager.HasComponent<Game.Prefabs.NetLaneGeometryData>(prefab))continue;
   var curve=CurveOf(lane);var arc=new Geometry.Arc(curve);
   nearby.Clear();
   // Covers permits .45 m sideways, .15 m along the tangent and .4 m in Y.
   // At <=45 degrees this fits inside 1.1 m horizontally. Keep steep/degenerate
   // curves unfiltered and allow extra margin for world-coordinate rounding.
   foreach(var entry in replacements)if(!entry.Moderate||arc.BoundsOverlap(entry.Arc,1.2f,.45f))nearby.Add(entry.Arc);
   if(nearby.Count==0)continue;
   var cuts=new List<Bounds1>();
   if(EntityManager.HasBuffer<CutRange>(lane))foreach(var cut in EntityManager.GetBuffer<CutRange>(lane,true))cuts.Add(cut.m_CurveDelta);
   bool blocked=false;
   bool Clear(float3 point){float t=arc.Nearest(point);foreach(var cut in cuts)if(t>=cut.min&&t<=cut.max)return false;
    var tangent=Geometry.Tangent(curve,t);
    foreach(var replacement in nearby)if(DrawnLinePolicy.Covers(replacement,point,tangent,.45f)){blocked=true;return false;}return true;}
   var kept=new List<Bezier4x3>(Geometry.ClearSlices(curve,Clear));
   if(blocked){
    Hide(lane,record);
    foreach(var part in kept)PaintRoadHeightLane(owner,record,prefab,part);
   }
   yield return 0;
  }
 }
}}
