using System.Collections.Generic;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
using Colossal.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 void AddShoulderNode(Entity node){
  if(!SafeNode(node)||RoundaboutNode(node))return;
  var links=EntityManager.GetBuffer<ConnectedEdge>(node,true);
  if(links.Length<2||links.Length>8)return;
  var drives=new List<(Geometry.Arc Arc,float Half)>();
  foreach(var lane in RoadBoundaryLanes(node)){
   if((EntityManager.GetComponentData<Game.Net.CarLane>(lane).m_Flags&CarLaneFlags.Forbidden)==0)
    drives.Add((new Geometry.Arc(CurveOf(lane)),Width(lane)*.5f));
  }
  if(drives.Count==0||drives.Count>48)return;
  foreach(var link in links){
   var edge=link.m_Edge;
   if(!IsRoad(edge)||InvisibleStyleEdge(edge)||!EntityManager.HasComponent<Composition>(edge))continue;
   bool start=EntityManager.GetComponentData<Edge>(edge).m_Start==node;
   if(start?!EntityManager.HasComponent<StartNodeGeometry>(edge):!EntityManager.HasComponent<EndNodeGeometry>(edge))continue;
   var cp=EntityManager.GetComponentData<Composition>(edge);
   var composition=start?cp.m_StartNode:cp.m_EndNode;
   if(!EntityManager.HasComponent<NetCompositionData>(composition))continue;
   var data=EntityManager.GetComponentData<NetCompositionData>(composition);
   var g=start?EntityManager.GetComponentData<StartNodeGeometry>(edge).m_Geometry:EntityManager.GetComponentData<EndNodeGeometry>(edge).m_Geometry;
   foreach(var region in PavingRegions(edge)){
    if(region.Kind!=2||!region.Automatic||region.PaintMax-region.PaintMin<.35f||
       PieceName(region.Piece.m_Piece).IndexOf("Shoulder",System.StringComparison.OrdinalIgnoreCase)<0)continue;
    float min=start?-region.PaintMax:region.PaintMin,max=start?-region.PaintMin:region.PaintMax;
    bool right=min+max>0;
    float shift=(data.m_Width-region.RoadWidth)*.5f*(right?1:-1);
    float origin=right?data.m_MiddleOffset:-data.m_Width*.5f;
    float width=right?data.m_Width*.5f-origin:data.m_MiddleOffset-origin;
    if(width<.35f)continue;
    var segment=right?g.m_Right:g.m_Left;
    var target=right?g.m_SyncVertexTargetsRight:g.m_SyncVertexTargetsLeft;
    var sync=new NodeSurfaceSync{Enabled=true,Source=right?data.m_SyncVertexOffsetsRight:data.m_SyncVertexOffsetsLeft,Target=target};
    var warp=CornerPavingWarp(node,edge,region,start,right,data,segment,origin,width,target);
    float inner=((right?min:max)+shift-origin)/width,outer=((right?max-.08f:min+.08f)+shift-origin)/width;
    if(!ShoulderNodeGeometry.Fit(segment.m_Left,segment.m_Right,sync,warp,inner,outer,region.Height,out var a,out var b))continue;
    if(!ShoulderNodeGeometry.Clear(a,b,drives))continue;
    var halves=new List<(Bezier4x3,Bezier4x3)>{(a,b)};
    shoulderPreview.AddRange(ShoulderStrips(node,halves,toolRevision));
   }
  }
 }
}}