using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 internal int RailMode=2;
 int cachedRailMode;
 string cachedRailAsset;
 float railExtent;
 void RefreshRailProfile(){
  cachedRailAsset=ParallelAsset;cachedRailMode=RailMode;railExtent=.1f;
  var prefab=ParallelPrefab();
  if(prefab!=Entity.Null&&EdgeStyleTool.ParallelBounds(EntityManager,prefab,out var bounds)){
   var extent=math.max(math.abs(bounds.min.x),math.abs(bounds.max.x));
   if(math.isfinite(extent))railExtent=extent;
  }
 }
 void AddRailPaths(Entity composition,EdgeGeometry deck,float width,List<ParallelPath> paths){
  if(RailMode==0)return;
  // Use the same rendered composition as STOP_RENDER_PIECE in road captures.
  if(EntityManager.HasComponent<NetCompositionMeshRef>(composition)){
   var rendered=EntityManager.GetComponentData<NetCompositionMeshRef>(composition).m_Mesh;
   if(rendered!=Entity.Null&&EntityManager.HasBuffer<NetCompositionPiece>(rendered))composition=rendered;
  }
  if(!EntityManager.HasBuffer<NetCompositionPiece>(composition))return;
  foreach(var p in EntityManager.GetBuffer<NetCompositionPiece>(composition,true)){
   if((p.m_PieceFlags&NetPieceFlags.Side)==0||(p.m_SectionFlags&(NetSectionFlags.Hidden|NetSectionFlags.HiddenSurface|NetSectionFlags.Underground|NetSectionFlags.Overhead|NetSectionFlags.Median))!=0)continue;
   var name=PieceName(p.m_Piece);
   if(name!="Elevated Side Piece 0.5"&&name!="Elevated Side Raised Piece 0.5"&&name!="Elevated Side Piece Raised 0.5")continue;
   float inset=width*.5f-math.abs(p.m_Offset.x);
   bool right=p.m_Offset.x>0;
   if(inset<0||inset>1||math.abs(p.m_Size.x-.5f)>.01f||right==((p.m_SectionFlags&NetSectionFlags.Invert)!=0))continue;
   float2 profile=new float2(inset,p.m_Offset.y);
   RailPath(paths,deck,right,profile,profile);
  }
 }
 void RailPath(List<ParallelPath> paths,EdgeGeometry deck,bool right,float2 from,float2 to){
  var mid=(from+to)*.5f;
  var path=new ParallelPath{Anchor=ParallelAnchor.Rail,RailRight=right,RailProfile=from};
  void Half(Bezier4x3 l,Bezier4x3 r,float2 a,float2 b){
   float2 Offset(float2 p,int mode)=>new float2(ParallelRail.Inset(p.x,mode,railExtent),p.y);
   var axis=ParallelRail.Path(l,r,right,Offset(a,2),Offset(b,2));
   var placement=RailMode==2?axis:ParallelRail.Path(l,r,right,Offset(a,RailMode),Offset(b,RailMode));
   if(!ParallelSafety.Course(placement))return;
   path.Curves.Add(placement);path.Arcs.Add(new ParallelSnapArc(new Geometry.Arc(axis)));
  }
  Half(deck.m_Start.m_Left,deck.m_Start.m_Right,from,mid);
  Half(deck.m_End.m_Left,deck.m_End.m_Right,mid,to);
  if(path.Curves.Count==2&&math.distance(path.Curves[0].d,path.Curves[1].a)<.05f)paths.Add(path);
 }
 void ThroughRails(Entity node,Entity first,EdgeGeometry deck,List<ParallelPath> paths){
  if(RailMode==0||NeighbourAt(node,first,out var second)!=2||second==Entity.Null)return;
  var flipA=EntityManager.GetComponentData<Edge>(first).m_Start==node;
  var flipB=EntityManager.GetComponentData<Edge>(second).m_End==node;
  var far=CacheParallelPaths(second);
  foreach(var a in CacheParallelPaths(first)){
   if(a.Anchor!=ParallelAnchor.Rail)continue;
   bool right=a.RailRight!=flipA;
   foreach(var b in far){
    if(b.Anchor!=ParallelAnchor.Rail||(b.RailRight!=flipB)!=right)continue;
    RailPath(paths,deck,right,a.RailProfile,b.RailProfile);break;
   }
  }
 }
}}
