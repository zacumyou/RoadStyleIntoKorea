using System;
using System.Collections.Generic;
using Colossal.Mathematics;
using Colossal.Collections;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using Newtonsoft.Json;
namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  internal bool ParallelDrawn,ParallelReverse,ParallelConnect;internal float ParallelOffset,ParallelHeight;
  internal string ParallelAsset="",ParallelStatus="RSIK.Parallel.Pick";
  internal string ParallelCatalog="[]";
  readonly Dictionary<string,Entity> parallelAssets=new Dictionary<string,Entity>(StringComparer.Ordinal);
  sealed class ParallelPath {internal readonly List<Bezier4x3> Curves=new List<Bezier4x3>();internal readonly List<Geometry.Arc> Arcs=new List<Geometry.Arc>();}
  sealed class ParallelPaths {
   internal readonly List<ParallelPath> Items=new List<ParallelPath>();
   internal EdgeGeometry Shape;internal int NodeSignature;
  }
  readonly Dictionary<Entity,ParallelPaths> pathCache=new Dictionary<Entity,ParallelPaths>();
  int parallelRevision=-1;bool parallelCachedDrawn;
  readonly ParallelDottedOverlay previewDots=new ParallelDottedOverlay(),sourceDots=new ParallelDottedOverlay();
  readonly HashSet<Entity> consideredParallelOwners=new HashSet<Entity>();
  Entity hoverPathOwner;ParallelPath hoverPath;
  internal void ResetParallelHover(){hoverPath=null;hoverPathOwner=Entity.Null;}
  internal void RefreshParallelAssets(){
   ParallelDrawn=false;parallelAssets.Clear();var rows=new List<object>();var ps=World.GetExistingSystemManaged<PrefabSystem>();
   using(var query=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<NetLaneGeometryData>(),ComponentType.ReadOnly<PrefabData>()))using(var entities=query.ToEntityArray(Allocator.Temp))foreach(var e in entities){
    if(!ps.TryGetPrefab<NetLaneGeometryPrefab>(e,out var p)||p==null||p.m_Meshes==null||p.m_Meshes.Length==0||parallelAssets.ContainsKey(p.name))continue;
    parallelAssets.Add(p.name,e);rows.Add(new{icon=p.GetComponent<UIObject>()?.m_Icon??"",id=p.name,key="Assets.NAME["+p.name+"]",cskr=p.name.IndexOf("CSKR",StringComparison.OrdinalIgnoreCase)>=0});
   }
   ParallelCatalog=JsonConvert.SerializeObject(rows);
   foreach(var id in (Mod.Options?.RecentParallelLanes??"").Split('\n'))if(parallelAssets.ContainsKey(id)){ParallelAsset=id;break;}
   if(!parallelAssets.ContainsKey(ParallelAsset)){ParallelAsset="";foreach(var name in parallelAssets.Keys)if(name.IndexOf("CSKR",StringComparison.OrdinalIgnoreCase)>=0&&(ParallelAsset.Length==0||string.CompareOrdinal(name,ParallelAsset)<0))ParallelAsset=name;}
   parallelRevision=-1;TestTrace.Event("PARALLEL_CATALOG","assets="+rows.Count);
  }
  internal void SetParallelAsset(string name){if(parallelAssets.ContainsKey(name??""))ParallelAsset=name;}
  internal Entity ParallelPrefab()=>parallelAssets.TryGetValue(ParallelAsset,out var e)&&Live(e)&&EntityManager.HasComponent<NetLaneGeometryData>(e)?e:Entity.Null;
  internal void SetParallelOffset(float v){if(math.isfinite(v))ParallelOffset=math.clamp(math.round(v*4)/4,-10,10);}
  internal void SetParallelHeight(float v){if(math.isfinite(v))ParallelHeight=math.clamp(math.round(v*10)/10,-3,10);}
  static void AddParallelPath(List<ParallelPath> parallelPaths,params Bezier4x3[] curves){
   if(parallelPaths.Count>=96)return;var path=new ParallelPath();
   foreach(var c in curves){if(!math.all(math.isfinite(c.a))||!math.all(math.isfinite(c.b))||!math.all(math.isfinite(c.c))||!math.all(math.isfinite(c.d)))return;var arc=new Geometry.Arc(c);if(arc.Length<.2f)continue;if(arc.Length>1024)return;path.Curves.Add(c);path.Arcs.Add(arc);}
   if(path.Curves.Count>0)parallelPaths.Add(path);
  }
  List<ParallelPath> CacheParallelPaths(Entity target){
   if(parallelRevision!=toolRevision||parallelCachedDrawn!=ParallelDrawn){
    pathCache.Clear();parallelRevision=toolRevision;parallelCachedDrawn=ParallelDrawn;ResetParallelHover();
   }
   var shape=EntityManager.HasComponent<EdgeGeometry>(target)?EntityManager.GetComponentData<EdgeGeometry>(target):default;
   int signature=0;
   if(EntityManager.HasBuffer<ConnectedEdge>(target)&&!EntityManager.HasComponent<Edge>(target)){
    unchecked{foreach(var item in EntityManager.GetBuffer<ConnectedEdge>(target,true)){
     var road=item.m_Edge;signature=signature*31+road.GetHashCode();
     if(EntityManager.HasComponent<EdgeGeometry>(road))signature=signature*31+EntityManager.GetComponentData<EdgeGeometry>(road).GetHashCode();
     if(EntityManager.HasComponent<Edge>(road)&&EntityManager.GetComponentData<Edge>(road).m_Start==target){
      if(EntityManager.HasComponent<StartNodeGeometry>(road))signature=signature*31+EntityManager.GetComponentData<StartNodeGeometry>(road).GetHashCode();
     }else if(EntityManager.HasComponent<EndNodeGeometry>(road))signature=signature*31+EntityManager.GetComponentData<EndNodeGeometry>(road).GetHashCode();
    }}
   }
   if(pathCache.TryGetValue(target,out var cached)&&cached.Shape.Equals(shape)&&cached.NodeSignature==signature)return cached.Items;
   if(pathCache.Count>=24)pathCache.Clear();
   cached=new ParallelPaths{Shape=shape,NodeSignature=signature};pathCache[target]=cached;
   BuildParallelPaths(target,shape,cached.Items);return cached.Items;
  }
  void BuildParallelPaths(Entity target,EdgeGeometry shape,List<ParallelPath> parallelPaths){
   if(ParallelDrawn){
    var owners=new HashSet<Entity>{target};
    if(EntityManager.HasComponent<Edge>(target)){var e=EntityManager.GetComponentData<Edge>(target);owners.Add(e.m_Start);owners.Add(e.m_End);}
    else if(EntityManager.HasBuffer<ConnectedEdge>(target))foreach(var e in EntityManager.GetBuffer<ConnectedEdge>(target,true)){if(owners.Count>=24)break;owners.Add(e.m_Edge);}
    foreach(var owner in owners)if(LineOwner(owner)&&EntityManager.HasBuffer<DrawnLineChoice>(owner))foreach(var c in EntityManager.GetBuffer<DrawnLineChoice>(owner,true)){
     if(c.Style<0||DrawnLinePolicy.IsFillBoundary(c.Style)||RedPavingPolicy.IsRed(c.Style))continue;
     AddParallelPath(parallelPaths,LineTransform(owner,c.Local,false));
    }
    return;
   }
   if(EntityManager.HasBuffer<ConnectedEdge>(target)&&!EntityManager.HasComponent<Edge>(target)){
    var edges=new List<Entity>();foreach(var item in EntityManager.GetBuffer<ConnectedEdge>(target,true))if(IsRoad(item.m_Edge)&&!InvisibleStyleEdge(item.m_Edge))edges.Add(item.m_Edge);
    // Actual node geometry is selectable even at long or multi-road junctions.
    AddParallelNodePaths(target,edges,parallelPaths);
    if(edges.Count!=2)return;
    var ends=new List<Bezier4x3>[2];
    for(int n=0;n<2;n++){var roadPaths=CacheParallelPaths(edges[n]);ends[n]=new List<Bezier4x3>();var edge=EntityManager.GetComponentData<Edge>(edges[n]);foreach(var path in roadPaths){var c=edge.m_End==target?path.Curves[path.Curves.Count-1]:Geometry.Reverse(path.Curves[0]);ends[n].Add(c);}}
    foreach(var a in ends[0]){int best=-1;float distance=1024;for(int n=0;n<ends[1].Count;n++){var b=ends[1][n];float d=math.distancesq(a.d,b.d);if(d<distance&&math.dot(math.normalizesafe(Geometry.Tangent(a,1)),math.normalizesafe(Geometry.Tangent(b,1)))<-.5f){distance=d;best=n;}}
     if(best<0||distance<.0025f)continue;var other=ends[1][best];bool nearest=true;foreach(var candidate in ends[0])if(math.distancesq(candidate.d,other.d)+.001f<distance){nearest=false;break;}if(nearest)AddParallelPath(parallelPaths,ParallelJoin(a,Geometry.Reverse(other)));
    }return;
   }
   if(!IsRoad(target)||!EntityManager.HasComponent<EdgeGeometry>(target)||InvisibleStyleEdge(target))return;
   AddParallelPath(parallelPaths,shape.m_Start.m_Left,shape.m_End.m_Left);AddParallelPath(parallelPaths,shape.m_Start.m_Right,shape.m_End.m_Right);
   if(!EntityManager.HasComponent<Composition>(target))return;var cp=EntityManager.GetComponentData<Composition>(target).m_Edge;
   if(!EntityManager.HasComponent<NetCompositionData>(cp))return;float width=EntityManager.GetComponentData<NetCompositionData>(cp).m_Width;if(width<1)return;
   void At(float x,float y){float t=.5f+x/width;if(t<0||t>1)return;AddParallelPath(parallelPaths,Between(shape.m_Start.m_Left,shape.m_Start.m_Right,t,y),Between(shape.m_End.m_Left,shape.m_End.m_Right,t,y));}
   // Reuse existing sidewalk/shoulder geometry, without creating or changing any paint.
   foreach(var region in PavingRegions(target)){float y=region.Height;At(region.Min,y);At(region.Max,y);}
   if(EntityManager.HasBuffer<NetCompositionLane>(cp)){
    float min=float.MaxValue,max=float.MinValue,minY=0,maxY=0;
    foreach(var lane in EntityManager.GetBuffer<NetCompositionLane>(cp,true)){
     if((lane.m_Flags&LaneFlags.Road)==0||(lane.m_Flags&(LaneFlags.Master|LaneFlags.Secondary|LaneFlags.Virtual|LaneFlags.Parking))!=0||!EntityManager.HasComponent<NetLaneData>(lane.m_Lane))continue;
     float half=EntityManager.GetComponentData<NetLaneData>(lane.m_Lane).m_Width*.5f;
     if(lane.m_Position.x-half<min){min=lane.m_Position.x-half;minY=lane.m_Position.y;}
     if(lane.m_Position.x+half>max){max=lane.m_Position.x+half;maxY=lane.m_Position.y;}
    }
    if(min<=max){At(min,minY);At(max,maxY);}
   }
   foreach(var boundary in RoadBoundaries(target,includeOuter:false))AddParallelPath(parallelPaths,Geometry.Offset(boundary.Curve,(boundary.Left?1:-1)*boundary.Width*.5f));
   if(EntityManager.HasBuffer<DrawnLineChoice>(target))foreach(var choice in EntityManager.GetBuffer<DrawnLineChoice>(target,true))if(choice.Style>=0&&!DrawnLinePolicy.IsFillBoundary(choice.Style)&&!RedPavingPolicy.IsRed(choice.Style))AddParallelPath(parallelPaths,LineTransform(target,choice.Local,false));
  }
  void AddParallelNodePaths(Entity node,List<Entity> edges,List<ParallelPath> parallelPaths){
   foreach(var edge in edges){
    if(!EntityManager.HasComponent<Composition>(edge))continue;
    var ends=EntityManager.GetComponentData<Edge>(edge);bool start=ends.m_Start==node;
    if(start&&!EntityManager.HasComponent<StartNodeGeometry>(edge)||!start&&!EntityManager.HasComponent<EndNodeGeometry>(edge))continue;
    var cp=EntityManager.GetComponentData<Composition>(edge);var composition=start?cp.m_StartNode:cp.m_EndNode;
    if(!EntityManager.HasComponent<NetCompositionData>(composition))continue;
    var data=EntityManager.GetComponentData<NetCompositionData>(composition);
    var shape=start?EntityManager.GetComponentData<StartNodeGeometry>(edge).m_Geometry:EntityManager.GetComponentData<EndNodeGeometry>(edge).m_Geometry;
    if(shape.m_MiddleRadius>0)continue;
    foreach(bool right in new[]{false,true}){
     var segment=right?shape.m_Right:shape.m_Left;
     float origin=right?data.m_MiddleOffset:-data.m_Width*.5f;
     float width=right?data.m_Width*.5f-data.m_MiddleOffset:data.m_Width*.5f+data.m_MiddleOffset;
     if(width<.1f)continue;
     AddParallelPath(parallelPaths,right?segment.m_Right:segment.m_Left);
     if(!EntityManager.HasBuffer<NetCompositionPiece>(composition))continue;
     foreach(var piece in EntityManager.GetBuffer<NetCompositionPiece>(composition,true)){
      if(PavingPolicy.Kind(PieceName(piece.m_Piece))==0||(piece.m_SectionFlags&(NetSectionFlags.Hidden|NetSectionFlags.HiddenSurface|NetSectionFlags.Underground|NetSectionFlags.Overhead))!=0||(piece.m_PieceFlags&(NetPieceFlags.Side|NetPieceFlags.Bottom))!=0)continue;
      foreach(float x in new[]{piece.m_Offset.x-piece.m_Size.x*.5f,piece.m_Offset.x+piece.m_Size.x*.5f}){
       float t=(x-origin)/width;if(t<0||t>1)continue;
       AddParallelPath(parallelPaths,Between(segment.m_Left,segment.m_Right,t,piece.m_Offset.y));
      }
     }
    }
   }
   TestTrace.Event("PARALLEL_NODE_PATHS","node="+node+" roads="+edges.Count+" paths="+parallelPaths.Count);
  }
  internal static Bezier4x3 ParallelJoin(Bezier4x3 a,Bezier4x3 b){float length=math.distance(a.d,b.a)/3;return new Bezier4x3(a.d,a.d+math.normalizesafe(Geometry.Tangent(a,1))*length,b.a-math.normalizesafe(Geometry.Tangent(b,0))*length,b.a);}
  static bool NearNodeHalf(Segment half,float3 hit,float radius){
   var a=half.m_Left;var b=half.m_Right;
   var low=math.min(math.min(math.min(a.a,a.b),math.min(a.c,a.d)),math.min(math.min(b.a,b.b),math.min(b.c,b.d)));
   var high=math.max(math.max(math.max(a.a,a.b),math.max(a.c,a.d)),math.max(math.max(b.a,b.b),math.max(b.c,b.d)));
   var margin=new float3(radius,2f,radius);
   return math.all(hit>=low-margin)&&math.all(hit<=high+margin);
  }
  struct NearbyRoads:INativeQuadTreeIterator<Entity,QuadTreeBoundsXZ>{
   internal Bounds3 Box;internal NativeList<Entity> Items;
   public bool Intersect(QuadTreeBoundsXZ b)=>MathUtils.Intersect(Box,b.m_Bounds);
   public void Iterate(QuadTreeBoundsXZ b,Entity e){if(Intersect(b))Items.Add(e);}
  }

  readonly List<Entity> nearbyParallelOwners=new List<Entity>();
  float3 nearbyParallelCenter;float nearbyParallelUntil;int nearbyParallelRevision=-1;
  void RefreshNearbyParallelOwners(float3 hit){
   if(nearbyParallelRevision==toolRevision&&UnityEngine.Time.unscaledTime<nearbyParallelUntil&&math.distancesq(hit,nearbyParallelCenter)<=4)return;
   nearbyParallelCenter=hit;nearbyParallelUntil=UnityEngine.Time.unscaledTime+.25f;nearbyParallelRevision=toolRevision;
   nearbyParallelOwners.Clear();
   // Includes the 5 m snap radius plus 2 m of reuse, including vertical movement.
   var margin=new float3(7,4,7);
   var tree=World.GetOrCreateSystemManaged<Game.Net.SearchSystem>().GetNetSearchTree(true,out var deps);
   deps.Complete();
   using(var nearby=new NativeList<Entity>(Allocator.Temp)){
    var query=new NearbyRoads{Box=new Bounds3(hit-margin,hit+margin),Items=nearby};tree.Iterate(ref query);
    foreach(var e in nearby)nearbyParallelOwners.Add(e);
   }
  }
  bool ParallelLayer(Entity road,Game.Common.CollisionMask layers){
   if(!IsRoad(road)||!EntityManager.HasComponent<Composition>(road))return false;
   var cp=EntityManager.GetComponentData<Composition>(road).m_Edge;
   return EntityManager.HasComponent<NetCompositionData>(cp)&&(NetUtils.GetCollisionMask(EntityManager.GetComponentData<NetCompositionData>(cp),false)&layers)!=0;
  }
  internal List<Bezier4x3> ParallelPreview(ref Entity target,float3 hit,float scale,bool nearbySearch,Game.Common.CollisionMask layers,Game.Rendering.OverlayRenderSystem.Buffer draw,bool show=true){
   float radius=ParallelHoverGeometry.Radius(scale),best=float.PositiveInfinity,previous=float.PositiveInfinity;
   ParallelPath chosen=null;Entity pathOwner=Entity.Null;
   consideredParallelOwners.Clear();
   void Consider(Entity owner){
    if(!consideredParallelOwners.Add(owner)||!LineOwner(owner))return;
    foreach(var path in CacheParallelPaths(owner))foreach(var arc in path.Arcs){
     if(!arc.MayBeNear(hit,radius,2))continue;
     var point=Geometry.Position(arc.Curve,arc.Nearest(hit));
     float distance=ParallelHoverGeometry.Score(point,hit,radius);
     if(owner==hoverPathOwner&&path==hoverPath)previous=math.min(previous,distance);
     if(distance<best){best=distance;chosen=path;pathOwner=owner;}
    }
   }
   if(nearbySearch){
    RefreshNearbyParallelOwners(hit);
    foreach(var e in nearbyParallelOwners){
     if(!Live(e))continue;
     if(ParallelLayer(e,layers)){Consider(e);ConsiderEnds(e);}
     else if(EntityManager.HasComponent<Node>(e)&&EntityManager.HasBuffer<ConnectedEdge>(e)){
      foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(e,true))if(ParallelLayer(link.m_Edge,layers)){Consider(e);break;}
     }
    }
   }else if(LineOwner(target)){
    Consider(target);
    if(IsRoad(target))ConsiderEnds(target);
    else if(EntityManager.HasBuffer<ConnectedEdge>(target))
     foreach(var e in EntityManager.GetBuffer<ConnectedEdge>(target,true))if(IsRoad(e.m_Edge))Consider(e.m_Edge);
   }
   void ConsiderEnds(Entity edge){
    if(ParallelDrawn)return;
    var ends=EntityManager.GetComponentData<Edge>(edge);
    void End(Entity node,EdgeNodeGeometry shape){
     if(NearNodeHalf(shape.m_Left,hit,radius)||NearNodeHalf(shape.m_Right,hit,radius))Consider(node);
    }
    if(EntityManager.HasComponent<StartNodeGeometry>(edge))End(ends.m_Start,EntityManager.GetComponentData<StartNodeGeometry>(edge).m_Geometry);
    if(EntityManager.HasComponent<EndNodeGeometry>(edge))End(ends.m_End,EntityManager.GetComponentData<EndNodeGeometry>(edge).m_Geometry);
   }
   if(chosen==null){ResetParallelHover();ParallelStatus="RSIK.Parallel.Pick";return null;}
   if(ParallelHoverGeometry.KeepPrevious(previous,best,scale)){chosen=hoverPath;pathOwner=hoverPathOwner;}
   hoverPath=chosen;hoverPathOwner=pathOwner;target=pathOwner;
   var result=new List<Bezier4x3>();foreach(var curve in chosen.Curves){
    var c=DrawnLinePolicy.OffsetFollowing(curve,ParallelOffset);var h=new float3(0,ParallelHeight,0);c=new Bezier4x3(c.a+h,c.b+h,c.c+h,c.d+h);result.Add(c);
   }
   if(ParallelReverse){result.Reverse();for(int i=0;i<result.Count;i++)result[i]=Geometry.Reverse(result[i]);}
   if(show){
    if(math.abs(ParallelOffset)>.02f||math.abs(ParallelHeight)>.02f)
     sourceDots.Draw(draw,chosen.Curves,new Color(.70f,.83f,.87f,.45f),scale);
    previewDots.Draw(draw,result,new Color(.15f,.75f,1,.70f),scale);
   }
   ParallelStatus=ParallelPrefab()==Entity.Null?"RSIK.Parallel.SelectAsset":"RSIK.Parallel.Place";return result;
  }
 }
}
