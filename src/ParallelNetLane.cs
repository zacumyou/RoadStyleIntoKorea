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
  internal bool ParallelBoth,ParallelEdit,ParallelDrawn,ParallelReverse,ParallelConnect;internal float ParallelOffset,ParallelHeight;
  internal string ParallelAsset="",ParallelStatus="RSIK.Parallel.Pick";
  internal string ParallelCatalog="[]";
  readonly Dictionary<string,Entity> parallelAssets=new Dictionary<string,Entity>(StringComparer.Ordinal);
  static bool ParallelAnchorMatches(ParallelAnchor a,ParallelAnchor b)=>a==b||
   a==ParallelAnchor.SharedRoadside&&(b==ParallelAnchor.Curb||b==ParallelAnchor.Shoulder)||
   b==ParallelAnchor.SharedRoadside&&(a==ParallelAnchor.Curb||a==ParallelAnchor.Shoulder);
  sealed class ParallelPath {internal bool RailRight;internal float2 RailProfile;internal bool FromInstalled;internal float CrossFraction;internal ContinuationCache Continuation;internal ParallelAnchor Anchor;internal ParallelPaths Owner;internal readonly List<Bezier4x3> Curves=new List<Bezier4x3>();internal readonly List<ParallelSnapArc> Arcs=new List<ParallelSnapArc>();}
  sealed class ParallelPaths {
   internal readonly List<ParallelPath> Items=new List<ParallelPath>();
   internal readonly List<ParallelPath> Extensions=new List<ParallelPath>();
   internal int ExtensionRevision=-1;internal Entity ExtensionAsset;internal float ExtensionHeight;
   internal readonly ParallelPath[] DragExtensions=new ParallelPath[2];
   internal EdgeGeometry Shape;internal int NodeSignature;
  }
  readonly Dictionary<Entity,ParallelPaths> pathCache=new Dictionary<Entity,ParallelPaths>();
  int parallelRevision=-1;bool parallelCachedDrawn;
  readonly ParallelDottedOverlay previewDots=new ParallelDottedOverlay(),sourceDots=new ParallelDottedOverlay();
  readonly HashSet<Entity> consideredParallelOwners=new HashSet<Entity>();
  Entity hoverPathOwner;ParallelPath hoverPath;
  internal void ResetParallelHover(){previewConnections.Clear();hoverPath=null;hoverPathOwner=Entity.Null;}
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
  internal void SetParallelOffset(float v){if(math.isfinite(v))ParallelOffset=ParallelPair.Offset(v);}
  internal void SetParallelHeight(float v){if(math.isfinite(v))ParallelHeight=math.clamp(math.round(v*10)/10,-3,10);}
  static void AddParallelPath(List<ParallelPath> parallelPaths,params Bezier4x3[] curves)=>AddParallelPath(parallelPaths,ParallelAnchor.Other,curves);
  static void AddParallelPath(List<ParallelPath> parallelPaths,ParallelAnchor anchor,params Bezier4x3[] curves){
   if(parallelPaths.Count>=96)return;var path=new ParallelPath{Anchor=anchor};
   foreach(var c in curves){if(!math.all(math.isfinite(c.a))||!math.all(math.isfinite(c.b))||!math.all(math.isfinite(c.c))||!math.all(math.isfinite(c.d)))return;var arc=new Geometry.Arc(c);if(arc.Length<.2f)continue;if(arc.Length>1024)return;path.Curves.Add(c);path.Arcs.Add(new ParallelSnapArc(arc));}
   if(path.Curves.Count>0)parallelPaths.Add(path);
  }
  List<ParallelPath> CacheParallelPaths(Entity target){
   if(parallelRevision!=toolRevision||parallelCachedDrawn!=ParallelDrawn||cachedRailMode!=RailMode||cachedRailAsset!=ParallelAsset){
    RefreshRailProfile();
    pathCache.Clear();parallelRevision=toolRevision;parallelCachedDrawn=ParallelDrawn;ResetParallelHover();
   }
   var shape=EntityManager.HasComponent<EdgeGeometry>(target)?EntityManager.GetComponentData<EdgeGeometry>(target):default;
   int signature=EntityManager.HasComponent<Composition>(target)?EntityManager.GetComponentData<Composition>(target).GetHashCode():0;
   if(EntityManager.HasBuffer<ConnectedEdge>(target)&&!EntityManager.HasComponent<Edge>(target)){
    unchecked{foreach(var item in EntityManager.GetBuffer<ConnectedEdge>(target,true)){
     var road=item.m_Edge;signature=signature*31+road.GetHashCode();
     if(EntityManager.HasComponent<Composition>(road))signature=signature*31+EntityManager.GetComponentData<Composition>(road).GetHashCode();
     if(EntityManager.HasComponent<EdgeGeometry>(road))signature=signature*31+EntityManager.GetComponentData<EdgeGeometry>(road).GetHashCode();
     if(EntityManager.HasComponent<Edge>(road)&&EntityManager.GetComponentData<Edge>(road).m_Start==target){
      if(EntityManager.HasComponent<StartNodeGeometry>(road))signature=signature*31+EntityManager.GetComponentData<StartNodeGeometry>(road).GetHashCode();
     }else if(EntityManager.HasComponent<EndNodeGeometry>(road))signature=signature*31+EntityManager.GetComponentData<EndNodeGeometry>(road).GetHashCode();
    }}
   }
   if(pathCache.TryGetValue(target,out var cached)&&cached.Shape.Equals(shape)&&cached.NodeSignature==signature)return cached.Items;
   if(pathCache.Count>=24)pathCache.Clear();
   cached=new ParallelPaths{Shape=shape,NodeSignature=signature};pathCache[target]=cached;
   BuildParallelPaths(target,shape,cached.Items);foreach(var path in cached.Items)path.Owner=cached;return cached.Items;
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
    if(edges.Count==2&&ThroughPaths(target,parallelPaths))return;
    AddParallelNodePaths(target,edges,parallelPaths);
    if(edges.Count!=2)return;
    var ends=new List<(Bezier4x3 curve,ParallelAnchor kind)>[2];
    for(int n=0;n<2;n++){var roadPaths=CacheParallelPaths(edges[n]);ends[n]=new List<(Bezier4x3,ParallelAnchor)>();var edge=EntityManager.GetComponentData<Edge>(edges[n]);foreach(var path in roadPaths){var c=edge.m_End==target?path.Curves[path.Curves.Count-1]:Geometry.Reverse(path.Curves[0]);ends[n].Add((c,path.Anchor));}}
    foreach(var source in ends[0]){var a=source.curve;int best=-1;float distance=1024;for(int n=0;n<ends[1].Count;n++){if(!ParallelAnchorMatches(ends[1][n].kind,source.kind))continue;var b=ends[1][n].curve;float d=math.distancesq(a.d,b.d);if(d<distance&&math.dot(math.normalizesafe(Geometry.Tangent(a,1)),math.normalizesafe(Geometry.Tangent(b,1)))<-.5f){distance=d;best=n;}}
     if(best<0||distance<.0025f)continue;var other=ends[1][best].curve;bool nearest=true;foreach(var candidate in ends[0])if(ParallelAnchorMatches(candidate.kind,ends[1][best].kind)&&math.distancesq(candidate.curve.d,other.d)+.001f<distance){nearest=false;break;}if(nearest)AddParallelPath(parallelPaths,source.kind,ParallelHoverGeometry.Join(a,Geometry.Reverse(other)));
    }return;
   }
   if(!IsRoad(target)||!EntityManager.HasComponent<EdgeGeometry>(target)||InvisibleStyleEdge(target))return;
   AddParallelPath(parallelPaths,ParallelAnchor.Outer,shape.m_Start.m_Left,shape.m_End.m_Left);
   AddParallelPath(parallelPaths,ParallelAnchor.Outer,shape.m_Start.m_Right,shape.m_End.m_Right);
   if(!EntityManager.HasComponent<Composition>(target))return;var cp=EntityManager.GetComponentData<Composition>(target).m_Edge;
   if(!EntityManager.HasComponent<NetCompositionData>(cp))return;
   var data=EntityManager.GetComponentData<NetCompositionData>(cp);float width=data.m_Width;if(width<1)return;
   void At(float x,float y,ParallelAnchor kind){float t=.5f+x/width;if(t<0||t>1)return;AddParallelPath(parallelPaths,kind,Between(shape.m_Start.m_Left,shape.m_Start.m_Right,t,y),Between(shape.m_End.m_Left,shape.m_End.m_Right,t,y));}
   AddRailPaths(cp,shape,width,parallelPaths);
   At(0,data.m_SurfaceHeight.min,ParallelAnchor.Center);
   var strips=ParallelRoadsideStrips(cp);
   var lanes=ParallelLaneBounds(cp);
   foreach(bool right in new[]{false,true}){
    float outer=(right?.5f:-.5f)*width;
    var rim=right?shape.m_Start.m_Right:shape.m_Start.m_Left;
    if(ParallelRoadsidePaths(target,Geometry.Position(rim,.5f),strips,right,outer,lanes.HasRoad,lanes.Side(right),lanes.NativePaintReach(right),out var curb,out var shoulder)){
     At(curb.x,curb.y,lanes.HasRoad&&curb.x==shoulder.x?ParallelAnchor.SharedRoadside:ParallelAnchor.Curb);
     if(shoulder.x!=curb.x)At(shoulder.x,shoulder.y,ParallelAnchor.Shoulder);
    }
   }
   // Keep painted strip and median edges selectable outside the primary snap band.
   foreach(var region in PavingRegions(target)){
    At(region.Min,region.Height,ParallelAnchor.Other);At(region.Max,region.Height,ParallelAnchor.Other);
   }
   foreach(var boundary in RoadBoundaries(target,includeOuter:false))AddParallelPath(parallelPaths,Geometry.Offset(boundary.Curve,(boundary.Left?1:-1)*boundary.Width*.5f));
   if(EntityManager.HasBuffer<DrawnLineChoice>(target))foreach(var choice in EntityManager.GetBuffer<DrawnLineChoice>(target,true))if(choice.Style>=0&&!DrawnLinePolicy.IsFillBoundary(choice.Style)&&!RedPavingPolicy.IsRed(choice.Style))AddParallelPath(parallelPaths,LineTransform(target,choice.Local,false));
  }
  ParallelLaneLimits ParallelLaneBounds(Entity composition){
   var limits=new ParallelLaneLimits();
   if(!EntityManager.HasBuffer<NetCompositionLane>(composition))return limits;
   foreach(var lane in EntityManager.GetBuffer<NetCompositionLane>(composition,true)){
    var flags=lane.m_Flags;
    // Some custom sections list the native painted edge as a secondary geometry lane.
    if((flags&(LaneFlags.Virtual|LaneFlags.Master))==0&&EntityManager.HasComponent<NetLaneGeometryData>(lane.m_Lane)&&
       assets.Name(lane.m_Lane).IndexOf("Edge Line",StringComparison.OrdinalIgnoreCase)>=0)limits.IncludeEdgePaint(lane.m_Position.x);
    if((flags&(LaneFlags.Master|LaneFlags.Secondary|LaneFlags.Virtual))!=0||
       (flags&(LaneFlags.Road|LaneFlags.Track|LaneFlags.Parking))==0||!EntityManager.HasComponent<NetLaneData>(lane.m_Lane))continue;
    bool road=(flags&LaneFlags.Road)!=0&&(flags&LaneFlags.Parking)==0&&MotorLanePrefab(lane.m_Lane);
    limits.Include(lane.m_Position.x,lane.m_Position.y,EntityManager.GetComponentData<NetLaneData>(lane.m_Lane).m_Width,road);
   }
   return limits;
  }
  bool ParallelRoadsidePaths(Entity road,float3 rim,List<float3> strips,bool right,float outside,bool hasLane,float2 lane,float nativePaintReach,out float2 primary,out float2 shoulder){
   bool hasCurb=NodeSideRoadPolicy.Exterior(strips,right,outside,out float lo,out float hi,out float top);
   var style=hasLane?JunctionEdgeStyle(road,rim):EdgeStyle.Original;
   bool painted=style!=EdgeStyle.None&&style!=EdgeStyle.Original;
   return ParallelRoadsideGeometry.Paths(right,outside,hasLane,lane,hasCurb,new float2(right?lo:hi,top),
    painted?2*EdgePaintHalfWidth(style)+math.clamp(S.EdgeLaneGap,0,1):style==EdgeStyle.Original?nativePaintReach:0,out primary,out shoulder);
  }
  List<float3> ParallelRoadsideStrips(Entity composition){
   var strips=new List<float3>();
   if(!EntityManager.HasBuffer<NetCompositionPiece>(composition))return strips;
   foreach(var piece in EntityManager.GetBuffer<NetCompositionPiece>(composition,true)){
    if(!ParallelSurfacePiece(piece)||(piece.m_SectionFlags&NetSectionFlags.Median)!=0)continue;
    int kind=PavingPolicy.Kind(PieceName(piece.m_Piece));
    if(kind!=1&&kind!=2)continue;
    strips.Add(new float3(piece.m_Offset.x-piece.m_Size.x*.5f,piece.m_Offset.x+piece.m_Size.x*.5f,piece.m_Offset.y));
   }
   return strips;
  }
  static bool ParallelSurfacePiece(NetCompositionPiece piece)=>
   (piece.m_SectionFlags&(NetSectionFlags.Hidden|NetSectionFlags.HiddenSurface|NetSectionFlags.Underground|NetSectionFlags.Overhead))==0&&
   (piece.m_PieceFlags&(NetPieceFlags.Side|NetPieceFlags.Bottom))==0;
  bool ThroughDeck(Entity node,out EdgeGeometry deck,out Entity first){
   deck=default;first=Entity.Null;
   if(!LineNode(node)||NeighbourAt(node,Entity.Null,out var other)!=2)return false;
   if(NeighbourAt(node,other,out var road)!=2||road==other||InvisibleStyleEdge(road)||InvisibleStyleEdge(other))return false;
   if(EntityManager.GetComponentData<Edge>(road).m_Start==node){var tmp=other;other=road;road=tmp;}
   first=road;
   bool Half(Entity e,out EdgeNodeGeometry half){
    half=default;
    if(EntityManager.GetComponentData<Edge>(e).m_Start==node){
     if(!EntityManager.HasComponent<StartNodeGeometry>(e))return false;
     half=EntityManager.GetComponentData<StartNodeGeometry>(e).m_Geometry;
    }else{
     if(!EntityManager.HasComponent<EndNodeGeometry>(e))return false;
     half=EntityManager.GetComponentData<EndNodeGeometry>(e).m_Geometry;
    }
    return true;
   }
   return Half(road,out var a)&&Half(other,out var b)&&ParallelPair.Through(a,b,out deck);
  }
  bool ThroughPaths(Entity node,List<ParallelPath> paths){
   if(!ThroughDeck(node,out var deck,out var first))return false;
   bool end=EntityManager.GetComponentData<Edge>(first).m_End==node;
   var left=deck.m_Start.m_Left.a;var right=deck.m_Start.m_Right.a;
   var span=right.xz-left.xz;float width=math.lengthsq(span);
   if(width<1)return false;
   ThroughRails(node,first,deck,paths);
   foreach(var path in CacheParallelPaths(first)){
    if(path.Anchor==ParallelAnchor.Rail)continue;
    var p=end?path.Curves[path.Curves.Count-1].d:path.Curves[0].a;
    float f=math.dot(p.xz-left.xz,span)/width;
    if(f<-.01f||f>1.01f||math.distancesq(p.xz,math.lerp(left.xz,right.xz,f))>.04f)continue;
    float y=p.y-math.lerp(left.y,right.y,f);
    AddParallelPath(paths,path.Anchor,Between(deck.m_Start.m_Left,deck.m_Start.m_Right,f,y),
     Between(deck.m_End.m_Left,deck.m_End.m_Right,f,y));
   }
   return paths.Count>0;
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
    var strips=ParallelRoadsideStrips(composition);
    var lanes=ParallelLaneBounds(composition);
    var edgeLanes=lanes.HasRoad?default:ParallelLaneBounds(cp.m_Edge);
    foreach(bool right in new[]{false,true}){
     var segment=right?shape.m_Right:shape.m_Left;
     float origin=right?data.m_MiddleOffset:-data.m_Width*.5f;
     float width=right?data.m_Width*.5f-data.m_MiddleOffset:data.m_Width*.5f+data.m_MiddleOffset;
     if(width<.1f)continue;
     AddParallelPath(parallelPaths,ParallelAnchor.Outer,right?segment.m_Right:segment.m_Left);
     var rim=right?segment.m_Right:segment.m_Left;
     float outside=right?origin+width:origin;
     var lane=lanes.Side(right);bool hasLane=lanes.HasRoad;float paintReach=lanes.NativePaintReach(right);
     if(!hasLane&&edgeLanes.HasRoad&&EntityManager.HasComponent<EdgeGeometry>(edge)&&EntityManager.HasComponent<NetCompositionData>(cp.m_Edge)){
      // A node composition can omit lanes or reverse the segment's left and right.
      // Match its exterior to the physical ends of the approaching road.
      var roadShape=EntityManager.GetComponentData<EdgeGeometry>(edge);
      var leftEnd=start?roadShape.m_Start.m_Left.a:roadShape.m_End.m_Left.d;
      var rightEnd=start?roadShape.m_Start.m_Right.a:roadShape.m_End.m_Right.d;
      float Distance(float3 p)=>math.min(math.distancesq(p.xz,rim.a.xz),math.distancesq(p.xz,rim.d.xz));
      float dl=Distance(leftEnd),dr=Distance(rightEnd);
      if(math.abs(dl-dr)>.01f){
       bool edgeRight=dr<dl;
       lane=ParallelRoadsideGeometry.FromEdge(right,outside,edgeRight,EntityManager.GetComponentData<NetCompositionData>(cp.m_Edge).m_Width,edgeLanes.Side(edgeRight));
       paintReach=edgeLanes.NativePaintReach(edgeRight);
       hasLane=right?lane.x>=origin:lane.x<=origin+width;
      }
     }
     if(ParallelRoadsidePaths(edge,Geometry.Position(rim,.5f),strips,right,outside,hasLane,lane,paintReach,out var curb,out var shoulder)){
      var sync=new NodeSurfaceSync{Enabled=true,Source=right?data.m_SyncVertexOffsetsRight:data.m_SyncVertexOffsetsLeft,Target=right?shape.m_SyncVertexTargetsRight:shape.m_SyncVertexTargetsLeft};
      void Add(float2 point,ParallelAnchor kind){
       float t=(point.x-origin)/width;
       if(t>=0&&t<=1)AddParallelPath(parallelPaths,kind,ParallelNodeBoundary(segment,t,point.y,sync));
      }
      Add(curb,hasLane&&curb.x==shoulder.x?ParallelAnchor.SharedRoadside:ParallelAnchor.Curb);
      if(shoulder.x!=curb.x)Add(shoulder,ParallelAnchor.Shoulder);
     }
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
   // A drag can snap at 6 m. Include the 2 m reuse margin on each side.
   var margin=new float3(8,4,8);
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
  internal List<Bezier4x3> ParallelPreview(ref Entity target,float3 hit,float scale,bool nearbySearch,Game.Common.CollisionMask layers,Game.Rendering.OverlayRenderSystem.Buffer draw,ParallelDragGuide drag){
   previewConnections.Clear();
   float radius=ParallelHoverGeometry.Radius(scale),best=float.PositiveInfinity,previous=float.PositiveInfinity;
   ParallelPath chosen=null;Entity pathOwner=Entity.Null;
   var asset=ParallelPrefab();
   if(drag.Active)radius+=1f;
   consideredParallelOwners.Clear();
   void Consider(Entity owner){
    if(!consideredParallelOwners.Add(owner)||!LineOwner(owner))return;
    if(drag.Active&&!DragAdjacent(drag.Owner,owner))return;
    var ordinary=CacheParallelPaths(owner);
    bool lockRail=drag.Active&&drag.Anchor==ParallelAnchor.Rail&&ordinary.Exists(p=>p.Anchor==ParallelAnchor.Rail);
    void ScorePath(ParallelPath path,bool extension){
     if(lockRail&&path.Anchor!=ParallelAnchor.Rail)return;
     float dragCost=-1;
     foreach(var arc in path.Arcs){
     if(!arc.TryPoint(hit,radius,out var point))continue;
     float distance=path.Anchor==ParallelAnchor.Rail&&!lockRail?ParallelRail.Score(point,hit,radius):ParallelHoverGeometry.Score(point,hit,extension&&!drag.Active?math.min(radius,1.45f):radius,extension||path.Anchor!=ParallelAnchor.Other);
     if(path.Anchor!=ParallelAnchor.Rail&&math.isfinite(distance)&&math.distancesq(point.xz,hit.xz)<4f&&asset!=Entity.Null&&!ParallelDrawn){
      var match=PathContinuation(owner,path,asset);
      if(match.First.Found||match.Last.Found)distance-=.85f*math.saturate(1f-.55f*match.Error)*math.saturate(2f-math.distance(point.xz,hit.xz));
     }
     if(drag.Active&&math.isfinite(distance)){
      if(dragCost<0){
       var first=DragCurve(path.Curves[0]);var last=DragCurve(path.Curves[path.Curves.Count-1]);
       float fraction=DragFraction(owner,first,out float width);
       dragCost=drag.Order(first,last,fraction,width,ParallelAnchorMatches(drag.Anchor,path.Anchor),out _,out _);
      }
      distance=distance*.5f+dragCost;
     }
     if(owner==hoverPathOwner&&path==hoverPath)previous=math.min(previous,distance);
     if(distance<best){best=distance;chosen=path;pathOwner=owner;}
     }
    }
    foreach(var path in ordinary)ScorePath(path,false);
    if(drag.Custom&&ordinary.Count>0&&IsRoad(owner)&&ParallelOffset==0&&!ParallelDrawn){
     var cache=ordinary[0].Owner;
     for(int i=0;i<2;i++)ScorePath(DragExtension(cache,i,i==0?drag.Fraction:1-drag.Fraction),true);
    }
    if(ordinary.Count>0&&!ParallelDrawn&&ParallelOffset==0&&asset!=Entity.Null&&installedEnds.Count>0&&IsRoad(owner))
     foreach(var path in ExtensionPaths(owner,ordinary[0].Owner,asset))ScorePath(path,true);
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
   var result=ParallelPlacementCurves(pathOwner,chosen);
   if(chosen.Anchor!=ParallelAnchor.Rail&&!ParallelDrawn&&asset!=Entity.Null&&result.Count>0){
    var matches=PathContinuation(pathOwner,chosen,asset);
    if(matches.First.Found||matches.Last.Found)result=ContinueParallelPath(result,matches);
   }
   if(!drag.Active){
    if(math.abs(ParallelOffset)>.02f||math.abs(ParallelHeight)>.02f)
     sourceDots.Draw(draw,parallelReference,new Color(.70f,.83f,.87f,.45f),scale);
    if(ParallelBoth&&!ShowPair(result,null,pathOwner,draw,scale)){ParallelStatus="RSIK.Parallel.Blocked";return null;}
    previewDots.Draw(draw,result,new Color(.15f,.75f,1,.70f),scale);
    ParallelDottedOverlay.DrawSnapEndpoint(draw,previewConnections,hit,scale);
   }
   ParallelStatus=ParallelPrefab()==Entity.Null?"RSIK.Parallel.SelectAsset":"RSIK.Parallel.Place";return result;
  }
 }
}
