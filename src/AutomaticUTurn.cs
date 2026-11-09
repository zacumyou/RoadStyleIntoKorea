using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 bool AutoUTurnPosition(Entity road,float length,out float position){
  position=0;if(!IsRoad(road)||!EntityManager.HasComponent<Edge>(road))return false;
  var ends=EntityManager.GetComponentData<Edge>(road);var arc=new Geometry.Arc(CurveOf(road));
  // Evaluate both approaches; a two-edge transition/crossing is never eligible.
  foreach(bool start in new[]{false,true}){
   var node=start?ends.m_Start:ends.m_End;if(!IsGuideJunction(node))continue;
   float setback=AutoUTurnSetback(road,start,arc);
   if(!AutomaticUTurnPolicy.CenterDistance(arc.Length,length,setback,start,out float at))continue;
   position=arc.T(at);return true;
  }
  // A short junction edge may borrow the immediately preceding same-type edge.
  foreach(var seam in new[]{ends.m_Start,ends.m_End}){
   var shortRoad=SameRoadContinuation(road,seam);if(shortRoad==Entity.Null||!ManualUTurnAllowed(shortRoad))continue;
   if(!EntityManager.HasComponent<UTurnChoice>(shortRoad)||!EntityManager.GetComponentData<UTurnChoice>(shortRoad).Automatic)continue;
   var other=EntityManager.GetComponentData<Edge>(shortRoad);bool shortStart=other.m_End==seam;
   var junction=shortStart?other.m_Start:other.m_End;if(!IsGuideJunction(junction))continue;
   var shortArc=new Geometry.Arc(CurveOf(shortRoad));float setback=AutoUTurnSetback(shortRoad,shortStart,shortArc);
   if(AutomaticUTurnPolicy.CenterDistance(shortArc.Length,length,setback,shortStart,out _))continue;
   bool start=ends.m_Start==seam;
   if(!AutomaticUTurnPolicy.CenterDistance(arc.Length,length,math.max(0,setback-shortArc.Length),start,out float at))continue;
   position=arc.T(at);return true;
  }
  return false;
 }
 float AutoUTurnSetback(Entity road,bool start,Geometry.Arc arc){
   var origin=start?arc.Curve.a:arc.Curve.d;var inward=Geometry.Tangent(arc.Curve,start?0:1)*(start?1:-1);
   float setback=0;
   foreach(var limit in EdgeApproachLimits(road,.2f))if(math.dot(limit.Inward,inward)>.9f)setback=math.max(setback,math.dot(limit.Origin-origin,inward));
   foreach(var crossing in NearbyCrossings(road)){
    var edge=CrossingRoad(crossing,out bool side);if(edge!=road||side!=start)continue;
    var c=CrosswalkCurve(crossing);
    setback=math.max(setback,math.max(math.dot(c.a-origin,inward),math.dot(c.d-origin,inward))+CrossingWidth(crossing)*.5f+AutomaticUTurnPolicy.CrosswalkGap);
   }
   return setback;
 }

}
}
