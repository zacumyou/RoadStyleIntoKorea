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
  var height=DrawnRoadHeight(owner,excludeSidewalk);
  return p=>height(p).HasValue;
 }
 System.Func<float3,float?> DrawnRoadHeight(Entity owner,bool excludeSidewalk,List<Bounds3> strokes=null){
  var owners=new HashSet<Entity>{owner};
  if(strokes==null){
   if(IsRoad(owner)){var edge=EntityManager.GetComponentData<Edge>(owner);owners.Add(edge.m_Start);owners.Add(edge.m_End);}
   foreach(var node in new List<Entity>(owners))if(SafeNode(node))foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true))if(IsRoad(link.m_Edge))owners.Add(link.m_Edge);
  }else{
   // A free stroke is saved on its first road and can span more than two nodes.
   // Walk only linked segments whose road bounds overlap the authored corridor.
   var nodes=new WorkQueue<Entity>();var visited=new HashSet<Entity>();
   bool Touches(Bounds3 b){
    foreach(var stroke in strokes)if(math.all(b.min.xz<=stroke.max.xz+1f)&&math.all(b.max.xz>=stroke.min.xz-1f))return true;
    return false;
   }
   void Visit(Entity node){if(visited.Add(node)&&SafeNode(node))nodes.Enqueue(node);}
   if(IsRoad(owner)){var ends=EntityManager.GetComponentData<Edge>(owner);Visit(ends.m_Start);Visit(ends.m_End);}else Visit(owner);
   while(nodes.Count>0){
    var node=nodes.Dequeue();
    if(!EntityManager.HasComponent<NodeGeometry>(node)||Touches(EntityManager.GetComponentData<NodeGeometry>(node).m_Bounds))owners.Add(node);
    foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true)){
     var road=link.m_Edge;
     if(!StyleRoad(road)||!EntityManager.HasComponent<EdgeGeometry>(road)||!Touches(EntityManager.GetComponentData<EdgeGeometry>(road).m_Bounds))continue;
     owners.Add(road);var ends=EntityManager.GetComponentData<Edge>(road);
     Visit(ends.m_Start);Visit(ends.m_End);
    }
   }
  }
  var surface=new SidewalkFootprint();var sidewalks=new List<SidewalkFootprint>();
  var drives=new List<(Geometry.Arc Arc,float Half,bool OwnEdge)>();
  var nativeMarks=new List<(Geometry.Arc Arc,float Half)>();
  foreach(var item in owners){
   if(!SafeNode(item)&&(excludeSidewalk||!StyleRoad(item)))continue;
   foreach(var lane in Lanes(item)){
    if(EntityManager.HasComponent<MasterLane>(lane))continue;
    if(!EntityManager.HasComponent<CarLane>(lane)){
     // A real longitudinal marking proves a narrow strip of asphalt even
     // where the node's half-sections and drive-lane envelopes do not meet.
     if(excludeSidewalk)continue;
     bool replaced=EntityManager.HasComponent<OriginalPaintHidden>(lane);
     if(!replaced&&(!EntityManager.HasComponent<SecondaryLane>(lane)||EntityManager.HasComponent<Game.Tools.Hidden>(lane)))continue;
     var name=assets.Name(Prefab(lane));
     bool center=UTurnPolicy.CenterLine(name);
     if(center||MarkingPolicy.IsLaneDivider(name)||IsNativeEdgeLine(name)){
      float half=EdgePaintHalfWidth(center?EdgeStyle.YellowDouble:EdgeStyle.WhiteSolid);
      nativeMarks.Add((new Geometry.Arc(CurveOf(lane)),half));
     }
     continue;
    }
    var flags=EntityManager.GetComponentData<CarLane>(lane).m_Flags;
    if(!RoadSupportPolicy.Drive(flags,true))continue;
    float driveHalf=math.max(0,Width(lane)*.5f+(excludeSidewalk?-.1f:.025f));
    if(!excludeSidewalk&&(flags&(CarLaneFlags.LeftLimit|CarLaneFlags.RightLimit))!=0)
     driveHalf=EdgeTaperPolicy.OutsideOffset(Width(lane),EdgePaintHalfWidth(EdgeStyle.WhiteSolid),S.EdgeLaneGap)+.025f;
    drives.Add((new Geometry.Arc(excludeSidewalk?CurveOf(lane):EntityManager.GetComponentData<Curve>(lane).m_Bezier),driveHalf,!excludeSidewalk&&item==owner&&IsRoad(owner)));
   }
  }
  foreach(var item in owners){foreach(var ribbon in EdgeRoadRibbons(item))surface.Add(ribbon.Left,ribbon.Right);if(excludeSidewalk)sidewalks.Add(EdgeSidewalks(item));}
  // Cache the physical carriageway meshes separately from the approximate ribbons.
  // The clicked segment and its junctions can each supply road surface at a seam.
  var decks=new List<SidewalkFootprint>();
  int ownDecks=0;
  if(!excludeSidewalk){
   if(IsRoad(owner)){
    CollectPlacementSurface(owner,decks,true);ownDecks=decks.Count;
   }
   foreach(var item in owners)if(item!=owner||!IsRoad(owner))CollectPlacementSurface(item,decks,true);
  }
  List<(SidewalkFootprint Deck,SidewalkFootprint Walk)> interiors=null;
  return p=>{
   float best=float.MaxValue;float? top=null;
   for(int i=0;i<decks.Count;i++){
    if(i==ownDecks&&top.HasValue)break;
    var deck=decks[i];
    if(deck.RowOutside(p,p,0)||!deck.TryHeight(p,out float y,i<ownDecks?float.MaxValue:.6f))continue;
    float delta=math.abs(y-p.y);if(delta<best){top=y;best=delta;}
   }
   if(!top.HasValue&&surface.TryHeight(p,out float ribbonY,.6f))top=ribbonY;
   if(!top.HasValue)foreach(var drive in drives){
    if(!DrawnDeckProfile.TryLaneHeight(drive.Arc,drive.Half,p,drive.OwnEdge,!excludeSidewalk,out float y))continue;
    float delta=math.abs(y-p.y);if(delta<best){top=y;best=delta;}
   }
   if(!top.HasValue&&!excludeSidewalk)top=DrawnDeckProfile.NativeMarkHeight(nativeMarks,p);
   if(!top.HasValue&&!excludeSidewalk){
    if(interiors==null){
     interiors=new List<(SidewalkFootprint,SidewalkFootprint)>();
     foreach(var candidate in owners)if(SafeNode(candidate)){
      var interior=DrawnJunctionInterior(candidate);
      if(interior!=null)interiors.Add((interior,EdgeSidewalks(candidate)));
     }
    }
    foreach(var interior in interiors){
     if(!interior.Deck.TryHeight(p,out float y)||interior.Walk.Overlaps(new float3(p.x,y,p.z),.05f))continue;
     float delta=math.abs(y-p.y);if(delta<best){best=delta;top=y;}
    }
   }
   if(top.HasValue)foreach(var walk in sidewalks)if(walk.Overlaps(p,.1f))return null;
   return top;
  };
 }
 SidewalkFootprint DrawnJunctionInterior(Entity node){
  var links=EntityManager.GetBuffer<ConnectedEdge>(node,true);
  if(links.Length<3||RoundaboutNode(node))return null;
  var ribbons=EdgeRoadRibbons(node);
  if(ribbons.Count!=2*links.Length)return null;
  var arms=new List<(Bezier4x3 Left,Bezier4x3 Right)>(links.Length);
  for(int i=0;i<links.Length;i++){
   var road=links[i].m_Edge;
   if(!StyleRoad(road)||CenterDivided(road)||!EntityManager.HasComponent<Composition>(road))return null;
   var cp=EntityManager.GetComponentData<Composition>(road);
   var composition=EntityManager.GetComponentData<Edge>(road).m_Start==node?cp.m_StartNode:cp.m_EndNode;
   if(!EntityManager.HasBuffer<Game.Prefabs.NetCompositionPiece>(composition))return null;
   if(CarriagewayPiecePrefabs(cp.m_Edge).Count==0)return null;
   foreach(var piece in EntityManager.GetBuffer<Game.Prefabs.NetCompositionPiece>(composition,true))
    if(CenterMedianPiece(piece))return null;
   arms.Add((ribbons[2*i].Right,ribbons[2*i+1].Left));
  }
  return DrawnJunctionDeck.Build(arms);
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
