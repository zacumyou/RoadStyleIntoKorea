using Colossal.Mathematics;
using Game.Net;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  // A through divider has two witnesses: a real lane boundary at the
  // trunk and two clipped shoulders terminating between the same lanes.
  void FinishForkDivider(Entity node,List<Entity> roads,List<Entity> lanes,List<NativeNodeEdge> plans,Record record,bool inspect){
   if(roads.Count!=3||EntityManager.HasComponent<TrafficLights>(node)||ExplicitUTurnAtNode(node,roads))return;
   var moves=new List<SplitCarriagewayPolicy.Movement>();
   foreach(var lane in lanes){
    if(EntityManager.HasComponent<TrackLane>(lane)||EntityManager.HasComponent<PedestrianLane>(lane)&&
        MarkingPolicy.IsMarkedCrosswalk(EntityManager.GetComponentData<PedestrianLane>(lane).m_Flags,false,false))return;
    if(!JunctionCar(lane))continue;
    if(!EntityManager.HasComponent<Lane>(lane))return;
    var link=EntityManager.GetComponentData<Lane>(lane);
    moves.Add(new SplitCarriagewayPolicy.Movement{From=link.m_StartNode.GetOwnerIndex(),To=link.m_EndNode.GetOwnerIndex(),
     Flags=EntityManager.GetComponentData<CarLane>(lane).m_Flags,Curve=CurveOf(lane)});
   }
   if(!ForkBoundary.Find(moves,out int common,out var left,out var right))return;
   var trunk=roads.Find(r=>r.Index==common);
   if(trunk==Entity.Null||StyleBlocked(trunk)||!roads.TrueForAll(r=>moves.Exists(m=>m.From==r.Index||m.To==r.Index)))return;
   float3 expected=(left.a+right.a)*.5f;
   foreach(var lane in Lanes(trunk)){
    if(!MarkingPolicy.IsLaneDivider(assets.Name(Prefab(lane)))||!EntityManager.HasComponent<Curve>(lane)||
       EntityManager.HasComponent<IndividuallyRemovedPaint>(lane))continue;
    var c=CurveOf(lane);
    var origin=math.distancesq(c.a,expected)<math.distancesq(c.d,expected)?c.a:c.d;
    if(math.distancesq(origin,expected)>.6f*.6f)continue;
    for(int i=0;i<plans.Count;i++)for(int j=i+1;j<plans.Count;j++){
     var a=plans[i];var b=plans[j];
     if(a.Prefab!=b.Prefab||!CurrentNativeNodeEdge(a)||!CurrentNativeNodeEdge(b)||
        !ForkBoundary.Connect(left,right,origin,a.Source,b.Source,a.Parts,b.Parts,out var bridge))continue;
     if(inspect){CaptureCurve("FORK_DIVIDER",bridge);return;}
     var white=assets.Get(AssetCatalog.White);if(white==Entity.Null)return;
     if(!a.Published&&!b.Published){
      ForkBoundary.Meet(a.Parts,bridge.d);ForkBoundary.Meet(b.Parts,bridge.d);
     }
     int before=record.Paint.Count;
     PaintLane(node,record,white,bridge);
     for(int k=before;k<record.Paint.Count;k++)record.EdgeJoins.Add(record.Paint[k]);
     TestTrace.Count("edge.forkDivider");
     return;
    }
   }
  }
 }
}
