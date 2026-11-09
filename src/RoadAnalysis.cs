using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Unity.Entities;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 // Only route geometry is shared. Stops, turns and placement bookkeeping remain
 // private to each consumer. Every request compares the actual source inputs;
 // topology notifications are not assumed to be a complete revision oracle.
 struct DriveInput {
  internal Entity Lane;internal Bezier4x3 Curve;internal float Width;
  internal bool Same(DriveInput other)=>Lane==other.Lane&&Width.Equals(other.Width)&&
   Curve.a.Equals(other.Curve.a)&&Curve.b.Equals(other.Curve.b)&&Curve.c.Equals(other.Curve.c)&&Curve.d.Equals(other.Curve.d);
 }
 sealed class RoadAnalysis {internal List<DriveInput> Inputs;internal List<Drive> Routes;}
 readonly Dictionary<(Entity,bool),RoadAnalysis> roadAnalysis=new Dictionary<(Entity,bool),RoadAnalysis>();
 List<Drive> RoadDrives(Entity owner,List<Entity> lanes,bool includeShared=false){
  using(TestTrace.Measure("Analysis.RoadDrives")){
   var input=new List<DriveInput>();
   foreach(var lane in lanes){
    if(!Live(lane)||!EntityManager.HasComponent<CarLane>(lane)||EntityManager.HasComponent<MasterLane>(lane))continue;
    var flags=EntityManager.GetComponentData<CarLane>(lane).m_Flags;
    if(!MotorLanePrefab(Prefab(lane))||!RoadSupportPolicy.Drive(flags,includeShared))continue;
    input.Add(new DriveInput{Lane=lane,Curve=CurveOf(lane),Width=Width(lane)});
   }
   var key=(owner,includeShared);bool same=roadAnalysis.TryGetValue(key,out var analysis)&&analysis.Inputs.Count==input.Count;
   if(same)for(int i=0;i<input.Count;i++)if(!input[i].Same(analysis.Inputs[i])){same=false;break;}
   if(!same){
    TestTrace.Count(analysis==null?"analysis.routeMiss":"analysis.routeRevision");
    using(TestTrace.Measure("Analysis.BuildRoutes")){
     var routes=new List<Drive>();foreach(var item in input)routes.Add(new Drive{Entity=item.Lane,Curve=item.Curve,Width=item.Width,Arc=new Geometry.Route(item.Curve)});
     JoinDriveRoutes(routes);analysis=new RoadAnalysis{Inputs=input,Routes=routes};
    }
    // Bounded runtime cache; no entities or derived results are serialized.
    if(roadAnalysis.Count>=2048){roadAnalysis.Clear();TestTrace.Count("analysis.routeEviction");}
    roadAnalysis[key]=analysis;
   }else TestTrace.Count("analysis.routeHit");
   var result=new List<Drive>(analysis.Routes.Count);
   foreach(var route in analysis.Routes)result.Add(new Drive{Entity=route.Entity,Curve=route.Curve,Width=route.Width,Arc=new Geometry.Route(route.Arc)});
   return result;
  }
 }
}}
