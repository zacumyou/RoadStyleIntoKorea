using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  internal readonly List<float3> previewConnections=new List<float3>(2);
  internal bool DragAdjacent(Entity from,Entity to){
   if(from==to)return ParallelDrawn;
   bool a=EntityManager.HasComponent<Edge>(from),b=EntityManager.HasComponent<Edge>(to);
   if(!a&&!b)return false;
   var edge=EntityManager.GetComponentData<Edge>(a?from:to);
   if(!a||!b){var node=a?to:from;return edge.m_Start==node||edge.m_End==node;}
   var next=EntityManager.GetComponentData<Edge>(to);
   var shared=edge.m_Start==next.m_Start||edge.m_Start==next.m_End?edge.m_Start:
    edge.m_End==next.m_Start||edge.m_End==next.m_End?edge.m_End:Entity.Null;
   return shared!=Entity.Null&&NeighbourAt(shared,from,out var other)==2&&other==to;
  }
  Bezier4x3 DragCurve(Bezier4x3 c)=>RenderReusePolicy.Raise(ParallelOffset==0?c:DrawnLinePolicy.OffsetFollowing(c,ParallelOffset),ParallelHeight);
  float DragFraction(Entity owner,Bezier4x3 first,out float width){
   width=0;if(!EntityManager.HasComponent<EdgeGeometry>(owner))return float.NaN;
   var shape=EntityManager.GetComponentData<EdgeGeometry>(owner);
   bool start=EndSectionDistance(shape,true,first.a)<=EndSectionDistance(shape,false,first.a);
   var left=start?shape.m_Start.m_Left.a:shape.m_End.m_Left.d;
   var right=start?shape.m_Start.m_Right.a:shape.m_End.m_Right.d;
   var across=right.xz-left.xz;width=math.length(across);
   if(width<.1f)return float.NaN;
   float t=math.dot(first.a.xz-left.xz,across)/(width*width);
   return math.dot(across,Geometry.Left(Geometry.Tangent(first,0)).xz)>=0?t:1-t;
  }
  internal void PreviewReference(Entity owner,out ParallelAnchor anchor,out float fraction,out float width,out bool custom){
   anchor=hoverPath.Anchor;
   var shifted=ParallelReverse?Geometry.Reverse(DragCurve(hoverPath.Curves[hoverPath.Curves.Count-1])):DragCurve(hoverPath.Curves[0]);
   fraction=DragFraction(owner,shifted,out width);
   custom=hoverPath.FromInstalled&&math.isfinite(fraction);
  }
  static ParallelPath DragExtension(ParallelPaths cache,int i,float fraction){
   var path=cache.DragExtensions[i];
   if(path!=null&&path.CrossFraction==fraction)return path;
   path=new ParallelPath{Owner=cache,CrossFraction=fraction,FromInstalled=true};
   foreach(var segment in new[]{cache.Shape.m_Start,cache.Shape.m_End}){
    var c=Between(segment.m_Left,segment.m_Right,fraction,0);path.Curves.Add(c);path.Arcs.Add(new ParallelSnapArc(new Geometry.Arc(c)));
   }
   cache.DragExtensions[i]=path;return path;
  }
  internal bool DragAnchorMatches(ParallelAnchor anchor)=>ParallelAnchorMatches(anchor,hoverPath.Anchor);
 }
}
