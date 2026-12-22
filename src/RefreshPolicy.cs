using System;
using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {internal static class RefreshPolicy {
 // Lighting changes object placement, not surface geometry. All other fields,
 // pieces, lanes and node shapes remain part of the invalidation checks.
 internal static Game.Prefabs.NetCompositionData SurfaceComposition(Game.Prefabs.NetCompositionData data){
  data.m_MinLod=0;data.m_HeightRange=default; // Object-inclusive culling range; m_SurfaceHeight/m_EdgeHeights remain compared.
  // StyleBreak describes a boundary between upgrade combinations (including
  // lighting). Its actual surface consequences are compared as pieces/curves.
  data.m_Flags.m_General&=~(Game.Prefabs.CompositionFlags.General.Lighting|Game.Prefabs.CompositionFlags.General.StyleBreak);
  return data;
 }
 internal static bool SameSurfacePieces(List<Game.Prefabs.NetCompositionPiece> a,List<Game.Prefabs.NetCompositionPiece> b){
  if(a.Count!=b.Count)return false;
  bool ordered=true;for(int i=0;i<a.Count;i++)if(!SameSurfacePiece(a[i],b[i])){ordered=false;break;}
  if(ordered)return true;
  var matched=new bool[b.Count];
  foreach(var piece in a){bool found=false;for(int i=0;i<b.Count;i++)if(!matched[i]&&SameSurfacePiece(piece,b[i])){matched[i]=true;found=true;break;}if(!found)return false;}
  return true;
 }
 static bool SameSurfacePiece(Game.Prefabs.NetCompositionPiece a,Game.Prefabs.NetCompositionPiece b){
  // Section indices and buffer ordering are assembly bookkeeping, not location.
  // Piece identity, offsets, dimensions and every mesh/section flag still matter.
  a.m_SectionIndex=b.m_SectionIndex=0;return a.Equals(b);
 }
 // Bounds include poles and other objects; they do not describe the painted surface.
 internal static bool SameNodeSurface(EdgeNodeGeometry a,EdgeNodeGeometry b)=>
  Geometry.SameCurve(a.m_Left.m_Left,b.m_Left.m_Left)&&Geometry.SameCurve(a.m_Left.m_Right,b.m_Left.m_Right)&&
  Geometry.SameCurve(a.m_Right.m_Left,b.m_Right.m_Left)&&Geometry.SameCurve(a.m_Right.m_Right,b.m_Right.m_Right)&&Geometry.SameCurve(a.m_Middle,b.m_Middle)&&
  math.all(math.abs(a.m_SyncVertexTargetsLeft-b.m_SyncVertexTargetsLeft)<.000001f)&&math.all(math.abs(a.m_SyncVertexTargetsRight-b.m_SyncVertexTargetsRight)<.000001f)&&math.abs(a.m_MiddleRadius-b.m_MiddleRadius)<.001f;
 internal static bool PedestrianSide(PedestrianLaneFlags flags)=>(flags&PedestrianLaneFlags.SideConnection)!=0;
 internal const CarLaneFlags VisualFlags=CarLaneFlags.Invert|CarLaneFlags.Highway|CarLaneFlags.PublicOnly|CarLaneFlags.Forward|CarLaneFlags.TurnLeft|CarLaneFlags.TurnRight|CarLaneFlags.GentleTurnLeft|CarLaneFlags.GentleTurnRight|CarLaneFlags.UTurnLeft|CarLaneFlags.UTurnRight|CarLaneFlags.Forbidden|CarLaneFlags.SideConnection|CarLaneFlags.Twoway|CarLaneFlags.LeftLimit|CarLaneFlags.RightLimit;
 internal static HashSet<T> DirectScope<T>(IEnumerable<T> roots,Func<T,IEnumerable<T>> neighbors){var seeds=new List<T>(roots);var result=new HashSet<T>(seeds);foreach(var seed in seeds)foreach(var neighbor in neighbors(seed))result.Add(neighbor);return result;}
 // Pedestrian path height is maintained by the walk-height queue. Native lane
 // replacement may retain that height without the old entity's WalkBase stamp.
 // It must not repaint the entire road. Actual road/node surface curves remain
 // fully 3D above; pedestrian footprint, width and identity still invalidate.
 static Bezier4x3 Horizontal(Bezier4x3 c){c.a.y=c.b.y=c.c.y=c.d.y=0;return c;}
 internal static bool SamePaintLane((Bezier4x3 Curve,Entity Prefab,float Width,bool Pedestrian) a,(Bezier4x3 Curve,Entity Prefab,float Width,bool Pedestrian) b){
  if(a.Prefab!=b.Prefab||a.Pedestrian!=b.Pedestrian||!(math.abs(a.Width-b.Width)<.001f))return false;
  if(!a.Pedestrian)return Geometry.SameCurve(a.Curve,b.Curve);
  var x=Horizontal(a.Curve);var y=Horizontal(b.Curve);
  return Geometry.SameCurve(x,y)||Geometry.SameCurve(x,Geometry.Reverse(y));
 }
 internal static bool LanesChanged(List<(Bezier4x3 Curve,Entity Prefab,float Width,bool Pedestrian)> previous,List<(Bezier4x3 Curve,Entity Prefab,float Width,bool Pedestrian)> current)=>!SameLanes(previous,current);
 internal static bool SameLanes(List<(Bezier4x3 Curve,Entity Prefab,float Width,bool Pedestrian)> previous,List<(Bezier4x3 Curve,Entity Prefab,float Width,bool Pedestrian)> current,
   List<(CarLaneFlags Flags,bool Reverse,int Limit)> before=null,List<(CarLaneFlags Flags,bool Reverse,int Limit)> after=null){
  // Match the rules with the actual lane, even if the game reordered the buffer.
  bool Matches(int i,int j)=>(before==null||before[i].Equals(after[j]))&&SamePaintLane(previous[i],current[j]);
  if(previous.Count!=current.Count)return false;
  // Native lane buffers usually keep their order. Avoid the quadratic matching
  // and allocation for the overwhelmingly common unchanged-order case.
  bool ordered=true;for(int i=0;i<previous.Count;i++){if(!Matches(i,i)){ordered=false;break;}}
  if(ordered)return true;
  var matched=new bool[current.Count];
  for(int j=0;j<previous.Count;j++){bool found=false;for(int i=0;i<current.Count;i++){if(!matched[i]&&Matches(j,i)){matched[i]=true;found=true;break;}}if(!found)return false;}return true;
 }
}}


