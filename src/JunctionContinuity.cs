using System.Collections.Generic;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  bool JunctionCar(Entity lane)=>EntityManager.HasComponent<CarLane>(lane)&&
   !EntityManager.HasComponent<MasterLane>(lane)&&!EntityManager.HasComponent<ParkingLane>(lane)&&
   (EntityManager.GetComponentData<CarLane>(lane).m_Flags&CarLaneFlags.Forbidden)==0&&MotorLanePrefab(Prefab(lane));

  readonly JunctionTrafficCache<(Entity,bool,bool)> junctionTrafficCache=new JunctionTrafficCache<(Entity,bool,bool)>();
  readonly List<JunctionTrafficCache<(Entity,bool,bool)>.LaneShape> junctionTrafficInputs=new List<JunctionTrafficCache<(Entity,bool,bool)>.LaneShape>();

  JunctionObstacleIndex JunctionTraffic(Entity node,List<Entity> lanes,List<Entity> approaches,bool inspect,bool normalRamp=false,bool throughSeam=false,bool nodeOnly=false,bool centerOnly=false){using(TestTrace.Measure("Analysis.JunctionTraffic")){
   var inputs=junctionTrafficInputs;
   inputs.Clear();
   bool filteredSeam=false,filteredAccess=false;
   void Add(List<Entity> source,bool atJunction){
    foreach(var lane in source){
     if(EntityManager.HasComponent<MasterLane>(lane))continue;
     bool rail=EntityManager.HasComponent<TrackLane>(lane);
     if(!rail&&!JunctionCar(lane))continue;
     if(centerOnly&&!rail&&approaches!=null&&EntityManager.HasComponent<Lane>(lane)){
      var car=EntityManager.GetComponentData<CarLane>(lane);
      if((car.m_Flags&CarLaneFlags.SideConnection)!=0&&car.m_AccessRestriction!=Entity.Null){
       var link=EntityManager.GetComponentData<Lane>(lane);
       int from=link.m_StartNode.GetOwnerIndex(),to=link.m_EndNode.GetOwnerIndex();
       bool startArm=false,endArm=false;
       foreach(var arm in approaches){startArm|=arm.Index==from;endArm|=arm.Index==to;}
       if(JunctionSeamPolicy.LotAccess(true,true,(car.m_Flags&(CarLaneFlags.UTurnLeft|CarLaneFlags.UTurnRight))!=0,rail,startArm&&endArm)){
        filteredAccess=true;
        if(inspect)captureText?.AppendLine($"CENTER_ACCESS_IGNORED node={node} lane={lane} from={from} to={to}");
        continue;
       }
      }
     }
     if(atJunction&&!rail&&(normalRamp||throughSeam)&&HighwayRoutingFallback(EntityManager.GetComponentData<CarLane>(lane).m_Flags)&&
        (normalRamp||SameArm(lane,approaches))){
      filteredSeam|=throughSeam;
      if(inspect)captureText?.AppendLine($"JUNCTION_TRAFFIC_FALLBACK node={node} lane={lane}");
      else TestTrace.Count("junction.routingFallbackExcluded");
      continue;
     }
     inputs.Add(new JunctionTrafficCache<(Entity,bool,bool)>.LaneShape(EntityManager.GetComponentData<Curve>(lane).m_Bezier,DrivewayWidths(lane)));
    }
   }
   Add(lanes,true);
   if(!nodeOnly&&approaches!=null)foreach(var road in approaches)Add(Lanes(road),false);
   // Local captures report fresh counters. Node-only guide cleanup does not
   // replace the shared center/edge index for this node.
   if(inspect||approaches==null||nodeOnly)return JunctionTrafficCache<(Entity,bool,bool)>.Build(inputs);
   var result=junctionTrafficCache.Get((node,filteredSeam,filteredAccess),inputs,out bool reused);
   TestTrace.Count(reused?"junction.trafficIndexHit":"junction.trafficIndexBuild");
   return result;
  }}

  // The game's highway routing assigns its forbidden-cost penalty to this
  // exact combination. Keep ordinary turns, rail and explicit/dedicated U-turns.
  bool SameArm(Entity lane,List<Entity> roads){
   if(!EntityManager.HasComponent<Lane>(lane))return false;
   var link=EntityManager.GetComponentData<Lane>(lane);
   return JunctionSeamPolicy.SameArm(link.m_StartNode.GetOwnerIndex(),link.m_EndNode.GetOwnerIndex(),roads[0].Index,roads[1].Index);
  }

  bool ContinuousCenterSeam(Entity node,List<Entity> roads,List<Entity> lanes){
   if(roads.Count!=2||ExplicitUTurnAtNode(node,roads))return false;
   bool forward=false,reverse=false;
   int first=roads[0].Index,second=roads[1].Index;
   foreach(var lane in lanes){
    if(!JunctionCar(lane)||!EntityManager.HasComponent<Lane>(lane))continue;
    var flags=EntityManager.GetComponentData<CarLane>(lane).m_Flags;
    if((flags&(CarLaneFlags.Unsafe|CarLaneFlags.UTurnLeft|CarLaneFlags.UTurnRight|CarLaneFlags.SideConnection))!=0)continue;
    var link=EntityManager.GetComponentData<Lane>(lane);
    int start=link.m_StartNode.GetOwnerIndex(),end=link.m_EndNode.GetOwnerIndex();
    forward|=start==first&&end==second;
    reverse|=start==second&&end==first;
    if(forward&&reverse)return true;
   }
   return false;
  }

  bool ExplicitUTurnAtNode(Entity node,List<Entity> roads){
   foreach(var road in roads){
    if(!EntityManager.HasComponent<UTurnChoice>(road))continue;
    var choice=EntityManager.GetComponentData<UTurnChoice>(road);
    if(choice.Automatic)continue;
    if(!EntityManager.HasComponent<EdgeGeometry>(road)||!EntityManager.HasComponent<Curve>(road))return true;
    var ends=EntityManager.GetComponentData<Edge>(road);
    var shape=EntityManager.GetComponentData<EdgeGeometry>(road);
    var arc=new Geometry.Arc(CurveOf(road));
    if(ends.m_Start==node&&JunctionSeamPolicy.UTurnTouchesCap(arc,choice.Position,choice.Length,true,
       (shape.m_Start.m_Left.a+shape.m_Start.m_Right.a)*.5f))return true;
    if(ends.m_End==node&&JunctionSeamPolicy.UTurnTouchesCap(arc,choice.Position,choice.Length,false,
       (shape.m_End.m_Left.d+shape.m_End.m_Right.d)*.5f))return true;
   }
   return false;
  }

  static bool HighwayRoutingFallback(CarLaneFlags flags)=>SplitCarriagewayPolicy.RoutingFallback(flags);

  SplitCarriagewayPolicy SplitCarriageway(Entity node,List<Entity> roads,List<Entity> lanes){
   if(roads.Count!=3||RoundaboutNode(node)||EntityManager.HasComponent<TrafficLights>(node)||ExplicitUTurnAtNode(node,roads))return null;
   bool Arm(int i)=>roads[0].Index==i||roads[1].Index==i||roads[2].Index==i;
   var moves=new List<SplitCarriagewayPolicy.Movement>();
   foreach(var lane in lanes){
    if(EntityManager.HasComponent<TrackLane>(lane)||EntityManager.HasComponent<PedestrianLane>(lane)&&
       MarkingPolicy.IsMarkedCrosswalk(EntityManager.GetComponentData<PedestrianLane>(lane).m_Flags,false,false))return null;
    if(!JunctionCar(lane))continue;
    if(!EntityManager.HasComponent<Lane>(lane))return null;
    var link=EntityManager.GetComponentData<Lane>(lane);
    int a=link.m_StartNode.GetOwnerIndex(),b=link.m_EndNode.GetOwnerIndex();
    if(!Arm(a)||!Arm(b))return null;
    moves.Add(new SplitCarriagewayPolicy.Movement{From=a,To=b,Flags=EntityManager.GetComponentData<CarLane>(lane).m_Flags,Curve=CurveOf(lane)});
   }
   return SplitCarriagewayPolicy.Detect(moves);
  }

  List<(Geometry.Arc Arc,float2 Width)> StraightGuideRoutes(List<Entity> main,List<Entity> lanes){
   var routes=new List<(Geometry.Arc,float2)>();
   foreach(var lane in lanes){
    if(!JunctionCar(lane)||!EntityManager.HasComponent<Lane>(lane))continue;
    var flags=EntityManager.GetComponentData<CarLane>(lane).m_Flags;
    if((flags&(CarLaneFlags.Unsafe|CarLaneFlags.UTurnLeft|CarLaneFlags.UTurnRight|CarLaneFlags.SideConnection))!=0)continue;
    var link=EntityManager.GetComponentData<Lane>(lane);
    int a=link.m_StartNode.GetOwnerIndex(),b=link.m_EndNode.GetOwnerIndex();
    if(a==main[0].Index&&b==main[1].Index||a==main[1].Index&&b==main[0].Index)
     routes.Add((new Geometry.Arc(CurveOf(lane)),DrivewayWidths(lane)));
   }
   return routes;
  }

  List<Entity> JunctionMainline(Entity node,List<Entity> roads,List<Entity> lanes,out bool normalRamp,bool centerOnly=false){
   normalRamp=false;
   if(roads.Count<3||RoundaboutNode(node))return null;
   var through=new HashSet<(int,int)>();
   foreach(var lane in lanes){
    if(!JunctionCar(lane)||!EntityManager.HasComponent<Lane>(lane))continue;
    var flags=EntityManager.GetComponentData<CarLane>(lane).m_Flags;
    if((flags&(CarLaneFlags.SideConnection|CarLaneFlags.UTurnLeft|CarLaneFlags.UTurnRight))!=0)continue;
    var link=EntityManager.GetComponentData<Lane>(lane);
    through.Add((link.m_StartNode.GetOwnerIndex(),link.m_EndNode.GetOwnerIndex()));
   }
   var highways=new List<(int Road,float3 Outward)>();
   var arms=new List<(int Road,float3 Outward)>();
   var indices=new List<int>();
   foreach(var road in roads){
    if(!EntityManager.HasComponent<Curve>(road))return null;
    bool start=EntityManager.GetComponentData<Edge>(road).m_Start==node;
    var arm=(road.Index,Geometry.Tangent(CurveOf(road),start?0:1)*(start?1:-1));
    indices.Add(road.Index);arms.Add(arm);
    if(HighwayRoad(road))highways.Add(arm);
   }
   var pair=JunctionSeamPolicy.HighwayPair(highways,through);
   var candidate=JunctionSeamPolicy.HighwayPair(arms,through);
   if(candidate.HasValue&&JunctionSeamPolicy.OneWayBranches(indices,candidate.Value,through)){
    pair=candidate;
    normalRamp=!ExplicitUTurnAtNode(node,roads);
   }
   if(centerOnly&&!pair.HasValue&&candidate.HasValue&&!ExplicitUTurnAtNode(node,roads)&&
      JunctionSeamPolicy.PassiveBranches(indices,candidate.Value,through))pair=candidate;
   return pair.HasValue?new List<Entity>{roads.Find(r=>r.Index==pair.Value.First),roads.Find(r=>r.Index==pair.Value.Second)}:null;
  }
 }
}
