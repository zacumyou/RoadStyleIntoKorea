using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 string lastFreeLineFailure="";
 bool SafeFreeLine(Entity owner,Bezier4x3 curve){
  var owners=new HashSet<Entity>{owner};
  if(IsRoad(owner)){var edge=EntityManager.GetComponentData<Edge>(owner);owners.Add(edge.m_Start);owners.Add(edge.m_End);}
  foreach(var node in new List<Entity>(owners))if(SafeNode(node))foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true))if(IsRoad(link.m_Edge))owners.Add(link.m_Edge);
  var surface=new SidewalkFootprint();var sidewalks=new List<SidewalkFootprint>();
  var drives=new List<(Geometry.Arc Arc,float Half)>();
  foreach(var item in owners)if(SafeNode(item))foreach(var lane in Lanes(item))if(EntityManager.HasComponent<CarLane>(lane)&&!EntityManager.HasComponent<MasterLane>(lane)&&RoadSupportPolicy.Drive(EntityManager.GetComponentData<CarLane>(lane).m_Flags,true))drives.Add((new Geometry.Arc(CurveOf(lane)),math.max(0,Width(lane)*.5f-.1f)));
  foreach(var item in owners){foreach(var ribbon in EdgeRoadRibbons(item))surface.Add(ribbon.Left,ribbon.Right);sidewalks.Add(EdgeSidewalks(item));}
    return DrawnLinePolicy.SurfaceSupported(curve,p=>{
   bool supported=surface.TryHeight(p,out _,.6f);
   // Native node ribbons may collapse at merges. A real drive corridor is
   // additional asphalt evidence, never permission to cross raised islands.
   if(!supported)foreach(var drive in drives){var q=Geometry.Position(drive.Arc.Curve,drive.Arc.Nearest(p));if(math.abs(q.y-p.y)<=.6f&&math.distancesq(q.xz,p.xz)<=drive.Half*drive.Half){supported=true;break;}}
   if(!supported){lastFreeLineFailure=$"owner={owner} reason=no-road-surface point={p} start={curve.a} end={curve.d}";return false;}
   foreach(var walk in sidewalks)if(walk.Overlaps(p,.1f)){lastFreeLineFailure=$"owner={owner} reason=raised-sidewalk point={p} start={curve.a} end={curve.d}";return false;}
   return true;
  });
 }
 void PruneUnsafeFreeLines(Entity owner){
  if(!EntityManager.HasBuffer<DrawnLineChoice>(owner))return;
  var choices=ChoiceBuffer<DrawnLineChoice>(owner);var remove=new List<int>();
  for(int i=0;i<choices.Length;i++)if(choices[i].GuardSurface&&!SafeFreeLine(owner,LineTransform(owner,choices[i].Local,false)))remove.Add(i);
  if(remove.Count==0)return;var saved=EntityManager.GetBuffer<DrawnLineChoice>(owner);for(int i=remove.Count-1;i>=0;i--)saved.RemoveAt(remove[i]);
  TestTrace.Event("FREE_LINE_REMOVED",$"owner={owner} count={remove.Count} reason=outside-road-surface");
 }
}}
