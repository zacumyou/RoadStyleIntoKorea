using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  // A previously shortened wall may end midway along its own source road.
  internal List<ParallelTrim.Part> ResumeWall(Entity owner,Bezier4x3 outward,List<Entity> selected){
   var parts=new List<ParallelTrim.Part>();
   if(!IsRoad(owner)||!EntityManager.HasComponent<EdgeGeometry>(owner)){
    if(owner!=Entity.Null)return TrimExtension(owner,outward,ParallelAnchor.Outer,selected);
    var tangent=Geometry.Tangent(outward,1);
    if(math.abs(tangent.y)<.5f)parts.Add(new ParallelTrim.Part(Geometry.Line(outward.d,outward.d+tangent*8),owner));
    return parts;
   }
   var shape=EntityManager.GetComponentData<EdgeGeometry>(owner);
   var rims=new[]{shape.m_Start.m_Left,shape.m_End.m_Left,shape.m_Start.m_Right,shape.m_End.m_Right};
   float best=float.MaxValue,t=0;int index=0;
   for(int i=0;i<4;i++){
    var arc=new Geometry.Arc(rims[i]);var u=arc.Nearest(outward.d);
    float d=math.distancesq(Geometry.Position(rims[i],u).xz,outward.d.xz);
    if(d<best){best=d;t=u;index=i;}
   }
   var c=rims[index];var dir=Geometry.Tangent(c,t);
   bool reverse=math.dot(dir,Geometry.Tangent(outward,1))<0;
   if(reverse){c=Geometry.Reverse(c);t=1-t;}
   var delta=outward.d-Geometry.Position(c,t);
   float shift=math.dot(delta,Geometry.Left(Geometry.Tangent(c,t)));
   void Add(Bezier4x3 segment){
    if(math.distance(segment.a,segment.d)<.08f)return;
    var fit=RenderReusePolicy.Raise(DrawnLinePolicy.OffsetFollowing(segment,shift),delta.y);
    var start=parts.Count==0?outward.d:parts[parts.Count-1].Curve.d;
    if(math.distance(start,fit.a)>.35f)return;
    fit.b+=start-fit.a;fit.a=start;
    if(ParallelSafety.Course(fit))parts.Add(new ParallelTrim.Part(fit,owner));
   }
   Add(Geometry.Cut(c,t,1));
   if(reverse&&index%2==1)Add(Geometry.Reverse(rims[index-1]));
   if(!reverse&&index%2==0)Add(rims[index+1]);
   if(parts.Count>0)return parts;
   return TrimExtension(owner,outward,ParallelAnchor.Outer,selected);
  }
  readonly ParallelDottedOverlay pairedDots=new ParallelDottedOverlay();
  readonly List<Bezier4x3> oppositePreview=new List<Bezier4x3>();
  internal bool PairPaths(List<Bezier4x3> curves,List<Entity> roads,Entity single,List<Bezier4x3> pair){
   pair.Clear();if(curves.Count==0||curves.Count>32)return false;
   for(int i=0;i<curves.Count;i++){
    var road=roads==null?single:roads[i];
    EdgeGeometry shape;
    bool edge=IsRoad(road)&&EntityManager.HasComponent<EdgeGeometry>(road);
    if(edge)shape=EntityManager.GetComponentData<EdgeGeometry>(road);
    else if(road==Entity.Null||!ThroughDeck(road,out shape,out _)){
     if(i==0||i==curves.Count-1)return false;
     pair.Add(default);continue;
    }
    if(!ParallelPair.Mirror(shape,curves[i],out var reflected)){
     // Continuation bridges are appended to an edge path, but span its node.
     if(!edge)return false;
     var ends=EntityManager.GetComponentData<Edge>(road);
     var mid=Geometry.Position(curves[i],.5f);
     var node=EndSectionDistance(shape,true,mid)<EndSectionDistance(shape,false,mid)?ends.m_Start:ends.m_End;
     if(!ThroughDeck(node,out var joint,out _)||!ParallelPair.Mirror(joint,curves[i],out reflected))return false;
    }
    pair.Add(reflected);
   }
   for(int i=1;i<pair.Count;i++){
    if(!ParallelSafety.Course(pair[i])){
     if(i+1==pair.Count||!ParallelSafety.Course(pair[i+1]))return false;
     pair[i]=ParallelHoverGeometry.Join(pair[i-1],pair[i+1]);
     if(!ParallelSafety.Course(pair[i]))return false;
    }
    if(math.distance(pair[i-1].d,pair[i].a)>.1f)return false;
   }
   pair.Reverse();for(int i=0;i<pair.Count;i++)pair[i]=Geometry.Reverse(pair[i]);
   return true;
  }
  internal bool ShowPair(List<Bezier4x3> curves,List<Entity> roads,Entity single,Game.Rendering.OverlayRenderSystem.Buffer draw,float scale){
   if(!PairPaths(curves,roads,single,oppositePreview))return false;
   pairedDots.Draw(draw,oppositePreview,new UnityEngine.Color(.15f,.75f,1,.70f),scale);
   return true;
  }
 }
 public partial class EdgeStyleTool {
  int splitPair;
  sealed class InstalledTrim {
   internal Entity Root,Asset;
   internal readonly List<Entity> Members=new List<Entity>();
   internal readonly List<Bezier4x3> Curves=new List<Bezier4x3>();
  }
  InstalledTrim editingGroup,replacingGroup;
  bool GroupCurrent(InstalledTrim group){
   if(!OwnedParallel(group.Root)||EntityManager.GetBuffer<ParallelLaneMember>(group.Root,true).Length!=group.Members.Count)return false;
   for(int i=0;i<group.Members.Count;i++){
    var e=group.Members[i];
    if(!ValidMember(e,group.Root,group.Asset)||!Links(group.Root,e)||EntityManager.GetBuffer<ParallelLaneMember>(e,true).Length!=group.Members.Count||
       !Geometry.SameCurve(EntityManager.GetComponentData<Curve>(e).m_Bezier,group.Curves[i]))return false;
    foreach(var member in EntityManager.GetBuffer<ParallelLaneMember>(e,true))if(!group.Members.Contains(member.Value))return false;
    var edge=EntityManager.GetComponentData<Edge>(e);
    foreach(var node in new[]{edge.m_Start,edge.m_End})if(EntityManager.HasBuffer<ConnectedEdge>(node))
     foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true))if(!group.Members.Contains(link.m_Edge))return false;
   }
   return true;
  }
  void EditInstalled(StyleSystem system,Entity target){
   CancelParallelStroke();ClearTrim();
   var group=new InstalledTrim{Root=target,Asset=EntityManager.GetComponentData<Game.Tools.EditorContainer>(target).m_Prefab};
   foreach(var value in EntityManager.GetBuffer<ParallelLaneMember>(target,true)){
    if(!OwnedParallel(value.Value)||group.Members.Contains(value.Value)){RejectParallel("invalid member");return;}
    group.Members.Add(value.Value);group.Curves.Add(EntityManager.GetComponentData<Curve>(value.Value).m_Bezier);
   }
   if(!group.Members.Contains(target)||!GroupCurrent(group)||!ParallelPair.Order(group.Curves,out var order)){RejectParallel("disconnected or shared group");return;}
   foreach(int index in order){
    var e=group.Members[index];
    var road=EntityManager.HasComponent<ParallelSourceRoad>(e)?EntityManager.GetComponentData<ParallelSourceRoad>(e).Road:Entity.Null;
    parallelStroke.Add(group.Curves[index]);parallelStrokeRoads.Add(system.Live(road)?road:Entity.Null);
   }
   editingGroup=group;parallelDragAsset=group.Asset;dragGuide.Anchor=ParallelAnchor.Outer;
   StartTrim(system);
  }
  void PlaceStroke(StyleSystem system,List<Bezier4x3> curves,Entity asset,List<Entity> roads,InstalledTrim existing=null){
   int split=0;
   if(existing==null&&system.ParallelBoth){
    var pair=new List<Bezier4x3>();
    if(!system.PairPaths(curves,roads,Entity.Null,pair)){RejectParallel("no opposite road side");return;}
    split=curves.Count;curves.AddRange(pair);
    for(int i=split-1;i>=0;i--)roads.Add(roads[i]);
   }
   BeginParallelPlacement(curves,asset,roads,existing,split);
  }
 }
}
