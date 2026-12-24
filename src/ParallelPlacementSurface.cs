using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  ParallelPaths parallelSurfaceOwner;
  ParallelPath parallelFittedPath;
  float parallelFittedOffset,parallelFittedHeight;
  bool parallelFittedReverse;
  readonly List<SidewalkFootprint> parallelSurfaces=new List<SidewalkFootprint>();
  readonly List<Bezier4x3> parallelReference=new List<Bezier4x3>();
  readonly List<Bezier4x3> parallelPlacement=new List<Bezier4x3>();

  // At junctions the game warps the section across its width along the bend.
  static Bezier4x3 ParallelNodeBoundary(Segment segment,float x,float height,NodeSurfaceSync sync){
   float3 Point(float t){
    float fraction=sync.Map(x,t,segment.m_Left,segment.m_Right);
    return math.lerp(Geometry.Position(segment.m_Left,t),Geometry.Position(segment.m_Right,t),fraction)+new float3(0,height,0);
   }
   var a=Point(0);var u=Point(1f/3)-a;var v=Point(2f/3)-a;var w=Point(1)-a;
   return new Bezier4x3(a,a+(18*u-9*v+2*w)/6,a+(-9*u+18*v-5*w)/6,a+w);
  }

  HashSet<Entity> CarriagewayPiecePrefabs(Entity composition){
   var result=new HashSet<Entity>();
   if(EntityManager.HasBuffer<NetCompositionPiece>(composition))
    foreach(var piece in EntityManager.GetBuffer<NetCompositionPiece>(composition,true))
     if(ParallelSurfacePiece(piece)&&(piece.m_PieceFlags&NetPieceFlags.HasRoadLanes)!=0)result.Add(piece.m_Piece);
   return result;
  }

  void CollectPlacementSurface(Entity owner,List<SidewalkFootprint> surfaces,bool carriagewayOnly){
   void Pieces(Entity composition,Segment first,Segment second,float origin,float width,bool node,NodeSurfaceSync sync,HashSet<Entity> approachPieces=null){
    if(width<.1f||!EntityManager.HasBuffer<NetCompositionPiece>(composition))return;
    foreach(var piece in EntityManager.GetBuffer<NetCompositionPiece>(composition,true)){
     if(!ParallelSurfacePiece(piece)||piece.m_Size.z<.01f)continue;
     bool roadPiece=(piece.m_PieceFlags&NetPieceFlags.HasRoadLanes)!=0||approachPieces?.Contains(piece.m_Piece)==true;
     if(carriagewayOnly&&!roadPiece)continue;
     var name=PieceName(piece.m_Piece);
     if(!roadPiece&&(piece.m_SectionFlags&NetSectionFlags.Median)==0&&PavingPolicy.Kind(name)==0&&!SideRoadUV.AsphaltSource(name))continue;
     var template=NativePavingTemplate(piece.m_Piece);
     if(template==null||template.AllIndices.Length==0)continue;
     var offset=piece.m_Offset;offset.x-=origin+width*.5f;
     var sign=new float2((piece.m_SectionFlags&NetSectionFlags.Invert)!=0?1:-1,(piece.m_SectionFlags&NetSectionFlags.FlipMesh)!=0?1:-1);
     if((piece.m_SectionFlags&NetSectionFlags.HalfLength)!=0){sign.y*=2;offset.z+=piece.m_Size.z*.5f;}
     var mesh=sidewalkMaskCache.Get(template.Vertices,template.AllIndices,template.Rims,offset,sign,piece.m_Size.z,width,
      first.m_Left,first.m_Right,second.m_Left,second.m_Right,node,sync,out _);
     surfaces.Add(mesh);
    }
   }
   if(EntityManager.HasComponent<EdgeGeometry>(owner)&&EntityManager.HasComponent<Composition>(owner)){
    var cp=EntityManager.GetComponentData<Composition>(owner).m_Edge;
    if(!EntityManager.HasComponent<NetCompositionData>(cp))return;
    float width=EntityManager.GetComponentData<NetCompositionData>(cp).m_Width;
    var g=EntityManager.GetComponentData<EdgeGeometry>(owner);Pieces(cp,g.m_Start,g.m_End,-width*.5f,width,false,default);
   }else if(EntityManager.HasBuffer<ConnectedEdge>(owner)){
    foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(owner,true)){
     var road=link.m_Edge;if(!IsRoad(road)||!EntityManager.HasComponent<Composition>(road)||InvisibleStyleEdge(road))continue;
     bool start=EntityManager.GetComponentData<Edge>(road).m_Start==owner;
     if(start?!EntityManager.HasComponent<StartNodeGeometry>(road):!EntityManager.HasComponent<EndNodeGeometry>(road))continue;
     var cp=EntityManager.GetComponentData<Composition>(road);var composition=start?cp.m_StartNode:cp.m_EndNode;
     if(!EntityManager.HasComponent<NetCompositionData>(composition))continue;
     var data=EntityManager.GetComponentData<NetCompositionData>(composition);
     var g=start?EntityManager.GetComponentData<StartNodeGeometry>(road).m_Geometry:EntityManager.GetComponentData<EndNodeGeometry>(road).m_Geometry;
     if(g.m_MiddleRadius>0)continue;
     // The same drive mesh can lose HasRoadLanes in the node composition.
     var approachPieces=carriagewayOnly?CarriagewayPiecePrefabs(cp.m_Edge):null;
     Pieces(composition,g.m_Left,g.m_Left,-data.m_Width*.5f,data.m_Width*.5f+data.m_MiddleOffset,true,new NodeSurfaceSync{Enabled=true,Source=data.m_SyncVertexOffsetsLeft,Target=g.m_SyncVertexTargetsLeft},approachPieces);
     Pieces(composition,g.m_Right,g.m_Right,data.m_MiddleOffset,data.m_Width*.5f-data.m_MiddleOffset,true,new NodeSurfaceSync{Enabled=true,Source=data.m_SyncVertexOffsetsRight,Target=g.m_SyncVertexTargetsRight},approachPieces);
    }
   }
  }

  // A single cubic can bridge over a change of grade. Split only when a measured
  // surface point departs from the fit; keep the native stroke budget bounded.
  internal static void FitParallelSurface(Bezier4x3 curve,System.Func<float3,float?> height,List<Bezier4x3> result,int depth=0){
   var fit=DrawnLinePolicy.FollowSurface(curve,height);
   if(depth<2&&math.distance(curve.a.xz,curve.d.xz)>2){
    for(int i=1;i<8;i++){
     float t=i/8f;var p=Geometry.Position(curve,t);var y=height(p);
     if(!y.HasValue||math.abs(Geometry.Position(fit,t).y-y.Value)<=.04f)continue;
     FitParallelSurface(Geometry.Cut(curve,0,.5f),height,result,depth+1);
     FitParallelSurface(Geometry.Cut(curve,.5f,1),height,result,depth+1);
     return;
    }
   }
   result.Add(fit);
  }

  List<Bezier4x3> ParallelPlacementCurves(Entity owner,ParallelPath path){
   if(parallelFittedPath==path&&parallelFittedOffset==ParallelOffset&&parallelFittedHeight==ParallelHeight&&parallelFittedReverse==ParallelReverse)return parallelPlacement;
   if(parallelSurfaceOwner!=path.Owner){
    parallelSurfaceOwner=path.Owner;
    parallelSurfaces.Clear();
    if(!ParallelDrawn)CollectPlacementSurface(owner,parallelSurfaces,false);
   }
   float SurfaceTop(float3 p){
    float top=float.NegativeInfinity;
    var probe=p+new float3(0,.75f,0);
    foreach(var mesh in parallelSurfaces)if(mesh.TryHeight(probe,out float y,1.75f))top=math.max(top,y);
    return top;
   }
   float? Height(float3 p){
    float top=SurfaceTop(p);
    // Curved exterior mesh triangles can end just inside the mathematical outline.
    if(!math.isfinite(top)&&path.Anchor==ParallelAnchor.Outer){
     const float reach=.12f;
     top=math.max(math.max(SurfaceTop(p+new float3(reach,0,0)),SurfaceTop(p-new float3(reach,0,0))),
                  math.max(SurfaceTop(p+new float3(0,0,reach)),SurfaceTop(p-new float3(0,0,reach))));
    }
    if(math.isfinite(top))return top;
    // Outside the mesh keep the road curve grade, including cuttings and viaducts.
    return p.y;
   }
   parallelReference.Clear();parallelPlacement.Clear();
   foreach(var source in path.Curves){
    if(ParallelDrawn||path.Anchor==ParallelAnchor.Rail)parallelReference.Add(source);
    else FitParallelSurface(source,Height,parallelReference);
    if(ParallelOffset==0)continue;
    // Compute the lateral offset once per original curve so fit subdivisions do
    // not introduce seams. Sample its new horizontal position before adding height.
    var shifted=DrawnLinePolicy.OffsetFollowing(source,ParallelOffset);
    if(ParallelDrawn||path.Anchor==ParallelAnchor.Rail)parallelPlacement.Add(shifted);
    else FitParallelSurface(shifted,Height,parallelPlacement);
   }
   if(ParallelOffset==0)parallelPlacement.AddRange(parallelReference);
   for(int i=0;i<parallelPlacement.Count;i++)parallelPlacement[i]=RenderReusePolicy.Raise(parallelPlacement[i],ParallelHeight);
   if(ParallelReverse){parallelPlacement.Reverse();for(int i=0;i<parallelPlacement.Count;i++)parallelPlacement[i]=Geometry.Reverse(parallelPlacement[i]);}
   parallelFittedPath=path;parallelFittedOffset=ParallelOffset;parallelFittedHeight=ParallelHeight;parallelFittedReverse=ParallelReverse;
   return parallelPlacement;
  }
 }
}
