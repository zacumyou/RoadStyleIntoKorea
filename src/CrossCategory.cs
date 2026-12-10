using System;using System.Collections.Generic;using Game.Net;using Game.Tools;using Unity.Entities;using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
readonly HashSet<Entity> crossOnlyPending=new HashSet<Entity>();
// A renderer follow-up must not create another traffic relocation transaction.
readonly HashSet<Entity> trafficReclipOnly=new HashSet<Entity>();
void EnqueueCrossOnly(Entity e,bool updateGuides=true){trafficReclipOnly.Remove(e);NoteCrossRefresh(e);if(EntityManager.HasBuffer<DrawnLineChoice>(e)||HasAnySolidDivider(e))manualDirty.Add(e);if(SafeNode(e))foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(e,true))if(EntityManager.HasBuffer<DrawnLineChoice>(link.m_Edge)||HasAnySolidDivider(link.m_Edge))manualDirty.Add(link.m_Edge);ClearLinePlans();if(updateGuides&&EntityManager.Exists(e)&&EntityManager.HasBuffer<GuideChoice>(e))QueueDerivedGuide(e);EnqueueSelective(e,crossOnlyPending);}
void TrackCross(Record r,Action draw){int before=r.Paint.Count;var hidden=new HashSet<Entity>(r.Hidden);try{draw();}finally{for(int i=before;i<r.Paint.Count;i++)r.CrossPaint.Add(r.Paint[i]);foreach(var e in r.Hidden)if(!hidden.Contains(e))r.CrossHidden.Add(e);}}
void ClearCross(Record r){foreach(var e in r.CrossPaint){if(EntityManager.Exists(e)&&!EntityManager.HasComponent<Game.Common.Deleted>(e))RetirePaint(e);r.Paint.Remove(e);}r.CrossPaint.Clear();foreach(var e in r.CrossHidden){RestoreHidden(e,r);r.Hidden.Remove(e);}r.CrossHidden.Clear();}
void HideApproachStops(Record r,List<Entity> lanes,List<Drive> drives){
 if(!S.StopLines)return;
 var stops=new HashSet<Entity>(lanes);
 foreach(var d in drives)if(d.StopPainted||d.StopSuppressed)foreach(var lane in Lanes(d.End))stops.Add(lane);
 foreach(var lane in stops){
  if(assets.Name(Prefab(lane)).IndexOf("Stop Line",StringComparison.OrdinalIgnoreCase)<0)continue;
  var arc=new Geometry.Arc(CurveOf(lane));
  foreach(var d in drives){
   if(!d.StopPainted&&!d.StopSuppressed)continue;
   var direction=d.Arc.Direction(d.Arc.Length);float t=arc.Nearest(d.Curve.d);var delta=Geometry.Position(arc.Curve,t)-d.Curve.d;
   if(math.abs(delta.y)>2||math.abs(math.dot(Geometry.Tangent(arc.Curve,t),direction))>.5f||math.abs(math.dot(delta,direction))>=15||math.abs(math.dot(delta,Geometry.Left(direction)))>d.Width*.5f+.3f)continue;
   Hide(lane,r);break;
  }
 }
}
IEnumerable<int> ProtectCrosswalkStopSteps(Entity owner,Record record,List<Entity> lanes,bool syncTraffic=true){
 var crossings=NearbyCrossings(owner);var affected=new HashSet<Entity>();
 foreach(var lane in lanes){
  if(assets.Name(Prefab(lane)).IndexOf("Stop Line",StringComparison.OrdinalIgnoreCase)<0)continue;
  yield return 0;
  foreach(var crossing in crossings){
   if(!StyleCrossing(crossing)||!MarkingPolicy.StopOverlapsCrosswalk(CurveOf(lane),CrossingSpan(crossing),CrossingWidth(crossing)))continue;
   affected.Add(CanonicalCrossing(crossing));Hide(lane,record);
   break;
  }
 }
 if(!IsRoad(owner)||EntityManager.HasComponent<ApproachChoice>(owner)&&EntityManager.GetComponentData<ApproachChoice>(owner).Enabled)yield break;
 // Local crosswalk choices need their stop/solid approach even when global styling is off.
 bool localApproach=!active;
 if(localApproach)foreach(var crossing in crossings)if(HasCrosswalkOverride(crossing))affected.Add(CanonicalCrossing(crossing));
 bool restore=false;foreach(var lane in lanes)restore|=flowCurves.ContainsKey(lane);
 if(affected.Count==0&&!restore)yield break;
 var drives=RoadDrives(owner,lanes);FindStops(owner,lanes,drives);
 foreach(var drive in drives)if(!affected.Contains(drive.Crossing))drive.Stop=-1;
 AlignStopLines(owner,record,drives);HideApproachStops(record,lanes,drives);if(syncTraffic)PlanStopFlow(owner,lanes,drives);
 if(localApproach&&S.SolidApproach){var styled=StyledDividerSources(owner,DividerTargets(owner,lanes,drives));foreach(var lane in lanes){SolidDividers(owner,record,new List<Entity>{lane},drives,styled);yield return 0;}}
}
void PaintCrossCategory(Entity owner,Record r){using(TestTrace.Measure("CrossCategory.PaintCrossCategory")){if(!IsRoad(owner)&&!SafeNode(owner))return;var lanes=Lanes(owner);ReplaceCrosswalks(owner,r,lanes);foreach(var step in ProtectCrosswalkStopSteps(owner,r,lanes)){}if(SafeNode(owner))PlanPedestrianFlow(owner,lanes);}}
}}
