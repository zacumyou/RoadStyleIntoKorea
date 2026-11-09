using System.Collections.Generic;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 Entity SameRoadContinuation(Entity road,Entity node){
  if(!SafeNode(node)||!EntityManager.HasBuffer<ConnectedEdge>(node))return Entity.Null;
  Entity next=Entity.Null;int count=0;
  foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true)){if(!IsRoad(link.m_Edge)){if(PedestrianOnlyEdgeConnection(link.m_Edge))continue;return Entity.Null;}count++;if(link.m_Edge!=road)next=link.m_Edge;}
  if(count!=2||next==Entity.Null||Prefab(next)!=Prefab(road))return Entity.Null;
  foreach(var crossing in Lanes(node))if(IsCrosswalk(crossing))return Entity.Null;
  return next;
 }
 bool ExtendShortApproach(Drive source,out Drive extended){
  extended=null;if(source.Stop<0||!IsGuideJunction(source.End))return false;
  var ends=EntityManager.GetComponentData<Edge>(source.Owner);var seam=ends.m_Start==source.End?ends.m_End:ends.m_Start;
  var previous=SameRoadContinuation(source.Owner,seam);if(previous==Entity.Null)return false;
  var incoming=Drives(Lanes(previous));Drive match=null;Geometry.Arc connector=null;
  foreach(var lane in Lanes(seam)){
   if(!EntityManager.HasComponent<CarLane>(lane)||EntityManager.HasComponent<MasterLane>(lane))continue;
   var flags=EntityManager.GetComponentData<CarLane>(lane).m_Flags;
   if((flags&(CarLaneFlags.Forbidden|CarLaneFlags.SideConnection|CarLaneFlags.UTurnLeft|CarLaneFlags.UTurnRight))!=0)continue;
   var c=CurveOf(lane);if(math.distance(c.d,source.Arc.At(0))>.15f||math.dot(Geometry.Tangent(c,1),source.Arc.Direction(0))<.95f)continue;
   foreach(var d in incoming){
    if(math.abs(d.Width-source.Width)>.05f||math.distance(d.Arc.At(d.Arc.Length),c.a)>.15f||math.dot(d.Arc.Direction(d.Arc.Length),Geometry.Tangent(c,0))<.95f)continue;
    if(match!=null)return false;match=d;connector=new Geometry.Arc(c);
   }
  }
  if(match==null)return false;
  var route=match.Arc;route.Append(connector);float added=route.Length;route.Append(source.Arc);
  extended=new Drive{ContinuationOwner=previous,Owner=source.Owner,Entity=source.Entity,End=source.End,Crossing=source.Crossing,Curve=source.Curve,Width=source.Width,Stop=source.Stop+added,Arc=route,Turns=source.Turns};
  return true;
 }
}}
