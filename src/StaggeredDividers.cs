using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 // Stationing is shared by all lane dividers on this edge, including curved roads.
 sealed class StaggeredDivider {internal Geometry.Arc Road;internal bool Reverse;internal float Phase;internal int AppliedPaint,Fallbacks,Slot;}
 Dictionary<Entity,StaggeredDivider> StaggeredTargets(Entity road,List<DividerTarget> targets,List<Drive> drives){
  var result=new Dictionary<Entity,StaggeredDivider>();
  var white=assets.Get(AssetCatalog.White);if(white==Entity.Null)return result;
  var center=new Geometry.Arc(CurveOf(road));var forward=Geometry.Tangent(center.Curve,.5f);
  foreach(bool reverse in new[]{false,true}){
   int count=0;foreach(var drive in drives){drive.Arc.Nearest(Geometry.Position(center.Curve,.5f),out var p,out var f);if(math.dot(f,forward)*(reverse?-1:1)>.8f)count++;}
   if(count<2)continue;
   var group=targets.FindAll(t=>t.Reverse==reverse&&EntityManager.HasComponent<Game.Common.Owner>(t.Lane)&&EntityManager.GetComponentData<Game.Common.Owner>(t.Lane).m_Owner==road);
   group.Sort((a,b)=>(reverse?1:-1)*a.Offset.CompareTo(b.Offset));
   if(group.Count==0)continue;
   var slots=StaggeredDashPolicy.BoundarySlots(group.ConvertAll(t=>t.Offset).ToArray());
   int boundaries=slots[slots.Length-1]+1;if(count>2&&boundaries<2)continue;
   int selected=0,mergeSkipped=0,styleSkipped=0,manualSkipped=0;
   for(int i=0;i<group.Count;i++){
    var t=group[i];
    // Merge prefab names are also used by ordinary highway dividers.
    if(t.MergeTransition){mergeSkipped++;continue;}
    if(t.Default!=0){styleSkipped++;continue;}
    if(DividerOverride(road,t,out _)){manualSkipped++;continue;}
    selected++;
    result[t.Lane]=new StaggeredDivider{Road=center,Reverse=reverse,Slot=slots[i],Phase=(slots[i]%2)*3f};
   }
   TestTrace.Event("DIVIDER_STAGGER_PLAN","road="+road+" reverse="+reverse+" drivingLanes="+count+" boundaries="+boundaries+" candidatePieces="+group.Count+" selected="+selected+" mergeSkipped="+mergeSkipped+" styleSkipped="+styleSkipped+" manualSkipped="+manualSkipped+" period=6 dash=3 station=edge-center");
  }
  return result;
 }
 void TraceStaggeredApplied(Entity road,Dictionary<Entity,StaggeredDivider> plans){
  var boundaries=new HashSet<int>();int applied=0,created=0,fallbacks=0;foreach(var plan in plans.Values){if(plan.AppliedPaint>0){applied++;boundaries.Add(plan.Slot*2+(plan.Reverse?1:0));}created+=plan.AppliedPaint;fallbacks+=plan.Fallbacks;}
  TestTrace.Event("DIVIDER_STAGGER","road="+road+" selected="+plans.Count+" appliedBoundaries="+boundaries.Count+" appliedPieces="+applied+" appliedPaintEntities="+created+" fallbackPieces="+fallbacks+" period=6 dash=3 station=edge-center");
 }
 void PaintStaggeredDivider(Entity owner,Record record,Bezier4x3 curve,StaggeredDivider plan,Entity originalPrefab){
  float Station(float3 p){float d=plan.Road.Distance(plan.Road.Nearest(p));return plan.Reverse?plan.Road.Length-d:d;}
  if(Station(curve.d)<Station(curve.a))curve=Geometry.Reverse(curve);
  // One bounded station lookup table per piece avoids a nearest search per dash endpoint.
  const int samples=64;var stations=new float[samples+1];
  for(int i=0;i<=samples;i++)stations[i]=Station(Geometry.Position(curve,i/(float)samples));
  for(int i=1;i<=samples;i++)if(stations[i]<stations[i-1]-.05f){TestTrace.Event("DIVIDER_STAGGER_SKIP","road="+owner+" reason=nonmonotonic-stations");plan.Fallbacks++;PaintDivider(owner,record,originalPrefab,curve);return;}
  float T(float distance){if(distance<=stations[0])return 0;if(distance>=stations[samples])return 1;for(int i=1;i<=samples;i++)if(stations[i]>=distance)return (i-1+math.saturate((distance-stations[i-1])/math.max(.00001f,stations[i]-stations[i-1])))/samples;return 1;}
  if(stations[samples]-stations[0]<.025f){plan.Fallbacks++;PaintDivider(owner,record,originalPrefab,curve);return;}
  int before=record.Paint.Count;
  foreach(var range in StaggeredDashPolicy.Ranges(stations[0],stations[samples],plan.Phase))PaintDivider(owner,record,assets.Get(AssetCatalog.White),Geometry.Cut(curve,T(range.x),T(range.y)));
  plan.AppliedPaint+=record.Paint.Count-before;
 }
}}
