using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 string lastFreeLineFailure="";
 bool SafeFreeLine(Entity owner,Bezier4x3 curve,System.Func<float3,bool> support=null){
  if(support==null)support=DrawnRoadSupport(owner,true);
  return DrawnLinePolicy.SurfaceSupported(curve,p=>{
   if(support(p))return true;
   lastFreeLineFailure=$"owner={owner} reason=unsupported-road point={p} start={curve.a} end={curve.d}";return false;
  });
 }
 System.Func<float3,bool> DrawnRoadSupport(Entity owner,bool excludeSidewalk){
  var owners=new HashSet<Entity>{owner};
  if(IsRoad(owner)){var edge=EntityManager.GetComponentData<Edge>(owner);owners.Add(edge.m_Start);owners.Add(edge.m_End);}
  foreach(var node in new List<Entity>(owners))if(SafeNode(node))foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true))if(IsRoad(link.m_Edge))owners.Add(link.m_Edge);
  // The save owner is the first snap point. Its adjoining short segment can
  // end at the junction carrying the rest of the authored marking.
  if(!excludeSidewalk){
   var farNodes=new HashSet<Entity>();
   foreach(var road in owners)if(IsRoad(road)){
    var ends=EntityManager.GetComponentData<Edge>(road);
    if(!owners.Contains(ends.m_Start))farNodes.Add(ends.m_Start);
    if(!owners.Contains(ends.m_End))farNodes.Add(ends.m_End);
   }
   foreach(var node in farNodes)if(SafeNode(node)){
    owners.Add(node);
    foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true))if(IsRoad(link.m_Edge))owners.Add(link.m_Edge);
   }
  }
  var surface=new SidewalkFootprint();var sidewalks=new List<SidewalkFootprint>();
  var drives=new List<(Geometry.Arc Arc,float Half)>();
  foreach(var item in owners)if(SafeNode(item))foreach(var lane in Lanes(item))if(EntityManager.HasComponent<CarLane>(lane)&&!EntityManager.HasComponent<MasterLane>(lane)&&RoadSupportPolicy.Drive(EntityManager.GetComponentData<CarLane>(lane).m_Flags,true)){
   float half=math.max(0,Width(lane)*.5f-.1f);
   var flags=EntityManager.GetComponentData<CarLane>(lane).m_Flags;
   if(!excludeSidewalk&&(flags&(CarLaneFlags.LeftLimit|CarLaneFlags.RightLimit))!=0)
    half=EdgeTaperPolicy.OutsideOffset(Width(lane),EdgePaintHalfWidth(EdgeStyle.WhiteSolid),S.EdgeLaneGap)+.025f;
   drives.Add((new Geometry.Arc(CurveOf(lane)),half));
  }
  foreach(var item in owners){foreach(var ribbon in EdgeRoadRibbons(item))surface.Add(ribbon.Left,ribbon.Right);if(excludeSidewalk)sidewalks.Add(EdgeSidewalks(item));}
  return p=>{
   bool supported=surface.TryHeight(p,out _,.6f);
   // Native node ribbons may collapse at merges. A real drive corridor is
   // additional asphalt evidence, never permission to cross raised islands.
   if(!supported)foreach(var drive in drives){if(!drive.Arc.MayBeNear(p,drive.Half+.02f,.62f))continue;var q=Geometry.Position(drive.Arc.Curve,drive.Arc.Nearest(p));if(math.abs(q.y-p.y)<=.6f&&math.distancesq(q.xz,p.xz)<=drive.Half*drive.Half){supported=true;break;}}
   if(!supported)return false;
   foreach(var walk in sidewalks)if(walk.Overlaps(p,.1f))return false;
   return true;
  };
 }
 void PruneUnsafeFreeLines(Entity owner){
  if(!EntityManager.HasBuffer<DrawnLineChoice>(owner))return;
  var buffer=EntityManager.GetBuffer<DrawnLineChoice>(owner,true);
  bool guarded=false;foreach(var c in buffer)if(c.GuardSurface&&!DrawnLinePolicy.IsPaintedFillEdge(c)){guarded=true;break;}
  if(!guarded)return;
  var choices=ChoiceBuffer<DrawnLineChoice>(owner);
  List<int> remove=null;System.Func<float3,bool> support=null;
  for(int i=0;i<choices.Length;i++){
   var choice=choices[i];if(!choice.GuardSurface||DrawnLinePolicy.IsPaintedFillEdge(choice))continue;
   if(support==null)support=DrawnRoadSupport(owner,true);
   if(SafeFreeLine(owner,LineTransform(owner,choice.Local,false),support))continue;
   if(remove==null)remove=new List<int>();remove.Add(i);
  }
  if(remove==null)return;var saved=EntityManager.GetBuffer<DrawnLineChoice>(owner);for(int i=remove.Count-1;i>=0;i--)saved.RemoveAt(remove[i]);
  RefreshFillOwner(owner);
  TestTrace.Event("FREE_LINE_REMOVED",$"owner={owner} count={remove.Count} reason=outside-road-surface");
 }
}}
