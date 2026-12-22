using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Collections;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  struct InstalledEnd {
   internal Entity Lane,Asset,Road;
   internal int Order;
   internal Bezier4x3 Incoming;
  }
  struct EndMatch {
   internal bool Found,Through;
   internal float Error;
   internal Bezier4x3 Incoming;
  }
  struct ContinuationCache {
   internal int Revision;internal Entity Asset;internal float Offset,Height;
   internal EndMatch First,Last;
   internal float Error=>math.min(First.Found?First.Error:float.PositiveInfinity,Last.Found?Last.Error:float.PositiveInfinity);
  }
  readonly Dictionary<int2,List<InstalledEnd>> installedEnds=new Dictionary<int2,List<InstalledEnd>>();
  readonly List<List<InstalledEnd>> freeEndBuckets=new List<List<InstalledEnd>>();
  readonly List<Bezier4x3> continuedPlacement=new List<Bezier4x3>();
  readonly Dictionary<Entity,Entity> nearbyDeadEnds=new Dictionary<Entity,Entity>();
  internal int ParallelEndRevision=>endRevision;
  int endRevision,indexedLaneCount;
  static int2 EndCell(float3 point)=>(int2)math.floor(point.xz/16f);

  internal void ResetParallelEndIndex(){
   foreach(var bucket in installedEnds.Values){bucket.Clear();freeEndBuckets.Add(bucket);}
   installedEnds.Clear();nearbyDeadEnds.Clear();endRevision++;indexedLaneCount=0;
  }
  internal void IndexParallelEnds(Entity lane,Entity asset,Entity road,Bezier4x3 curve){
   int startOrder=2*indexedLaneCount++;
   void Add(Bezier4x3 incoming,int order){
    var key=EndCell(incoming.d);
    if(!installedEnds.TryGetValue(key,out var list)){
     int last=freeEndBuckets.Count-1;
     if(last<0)list=new List<InstalledEnd>();
     else{list=freeEndBuckets[last];freeEndBuckets.RemoveAt(last);}
     installedEnds.Add(key,list);
    }
    list.Add(new InstalledEnd{Lane=lane,Asset=asset,Road=road,Incoming=incoming,Order=order});
   }
   Add(curve,startOrder+1);Add(Geometry.Reverse(curve),startOrder);
  }
  internal struct ParallelEndpoint {
   internal Entity Entity;
   internal int Order;
   internal bool Start=>(Order&1)==0;
  }
  internal void CollectParallelEndpoints(float3 hit,List<ParallelEndpoint> results){
   // Include the 4 m cursor reuse margin around the 20 m display radius.
   const float radius=24f;
   var lo=EndCell(hit-radius);var hi=EndCell(hit+radius);
   results.Clear();
   for(int x=lo.x;x<=hi.x;x++)for(int z=lo.y;z<=hi.y;z++)
    if(installedEnds.TryGetValue(new int2(x,z),out var ends))foreach(var end in ends)
     if(math.distancesq(end.Incoming.d,hit)<=radius*radius)
      results.Add(new ParallelEndpoint{Entity=end.Lane,Order=end.Order});
   // Keep the native enumeration tie-break for coincident endpoints.
   results.Sort((a,b)=>a.Order.CompareTo(b.Order));
  }
  bool OccupiedEnd(InstalledEnd end){
   var p=end.Incoming.d;var lo=EndCell(p-.09f);var hi=EndCell(p+.09f);
   for(int x=lo.x;x<=hi.x;x++)for(int z=lo.y;z<=hi.y;z++)
    if(installedEnds.TryGetValue(new int2(x,z),out var list))foreach(var other in list)
     if(other.Lane!=end.Lane&&other.Asset==end.Asset&&math.distancesq(other.Incoming.d,p)<.0064f)return true;
   return false;
  }
  // The trimmed end cross-section is often several metres away from the road node.
  static float EndSectionDistance(EdgeGeometry shape,bool start,float3 p){
   float3 left=start?shape.m_Start.m_Left.a:shape.m_End.m_Left.d;
   float3 right=start?shape.m_Start.m_Right.a:shape.m_End.m_Right.d;
   var across=right.xz-left.xz;
   float t=math.saturate(math.dot(p.xz-left.xz,across)/math.max(.001f,math.lengthsq(across)));
   return math.distance(p.xz,math.lerp(left.xz,right.xz,t));
  }
  int NeighbourAt(Entity node,Entity owner,out Entity neighbour){
   neighbour=Entity.Null;int count=0;
   if(EntityManager.HasBuffer<ConnectedEdge>(node))foreach(var item in EntityManager.GetBuffer<ConnectedEdge>(node,true)){
    if(!IsRoad(item.m_Edge)||!Live(item.m_Edge))continue;
    count++;if(item.m_Edge!=owner)neighbour=item.m_Edge;
   }
   return count;
  }
  // Old placements have no road ID. A disconnected legacy match needs one
  // unambiguous, same-prefab dead end in the small volume around this node.
  Entity LegacyDeadEnd(Entity owner,Entity node){
   if(nearbyDeadEnds.TryGetValue(node,out var found))return found;
   var p=EntityManager.GetComponentData<Node>(node).m_Position;
   var tree=World.GetOrCreateSystemManaged<Game.Net.SearchSystem>().GetNetSearchTree(true,out var deps);
   deps.Complete();int count=0;
   using(var items=new NativeList<Entity>(Allocator.Temp)){
    var query=new NearbyRoads{Box=new Bounds3(p-8f,p+8f),Items=items};tree.Iterate(ref query);
    foreach(var other in items){
     if(other==node||!Live(other)||!EntityManager.HasComponent<Node>(other)||
        math.distancesq(p,EntityManager.GetComponentData<Node>(other).m_Position)>64f||
        NeighbourAt(other,Entity.Null,out var road)!=1||road==owner||Prefab(road)!=Prefab(owner))continue;
     if(other==found)continue;
     found=other;if(++count>1){found=Entity.Null;break;}
    }
   }
   nearbyDeadEnds[node]=found;return found;
  }
  bool SourceMatches(InstalledEnd end,Entity owner,Entity node,Entity neighbour,int degree){
   if(end.Road==owner)return false;
   if(degree==2){
    if(!EntityManager.HasComponent<EdgeGeometry>(neighbour)||Prefab(neighbour)!=Prefab(owner))return false;
    if(end.Road!=Entity.Null&&Live(end.Road))return end.Road==neighbour;
    // Legacy saves carry no source entity. Match the adjacent road's actual end face.
    bool start=EntityManager.GetComponentData<Edge>(neighbour).m_Start==node;
    return EndSectionDistance(EntityManager.GetComponentData<EdgeGeometry>(neighbour),start,end.Incoming.d)<1.1f;
   }
   if(degree!=1)return false;
   if(!Live(end.Road)){
    var other=LegacyDeadEnd(owner,node);
    if(other==Entity.Null||NeighbourAt(other,Entity.Null,out var road)!=1||!EntityManager.HasComponent<EdgeGeometry>(road))return false;
    return EndSectionDistance(EntityManager.GetComponentData<EdgeGeometry>(road),EntityManager.GetComponentData<Edge>(road).m_Start==other,end.Incoming.d)<1.1f;
   }
   if(!IsRoad(end.Road)||Prefab(end.Road)!=Prefab(owner))return false;
   var sourceEdge=EntityManager.GetComponentData<Edge>(end.Road);
   var position=EntityManager.GetComponentData<Node>(node).m_Position;
   bool FacingDeadEnd(Entity other)=>EntityManager.HasComponent<Node>(other)&&
    math.distancesq(EntityManager.GetComponentData<Node>(other).m_Position,position)<=64f&&NeighbourAt(other,end.Road,out _)==1;
   return FacingDeadEnd(sourceEdge.m_Start)||FacingDeadEnd(sourceEdge.m_End);
  }
  EndMatch FindContinuation(Entity owner,Entity asset,Bezier4x3 outgoing){
   var result=new EndMatch();var point=outgoing.a;
   var lo=EndCell(point-24.2f);var hi=EndCell(point+24.2f);
   var edge=EntityManager.GetComponentData<Edge>(owner);
   var shape=EntityManager.GetComponentData<EdgeGeometry>(owner);
   float startDistance=EndSectionDistance(shape,true,point),endDistance=EndSectionDistance(shape,false,point);
   // Ignore guides that terminate in the interior of a segment.
   if(math.min(startDistance,endDistance)>math.abs(ParallelOffset)+1.25f)return result;
   var node=startDistance<endDistance?edge.m_Start:edge.m_End;
   int degree=NeighbourAt(node,owner,out var neighbour);
   if(degree!=1&&degree!=2)return result;
   for(int x=lo.x;x<=hi.x;x++)for(int z=lo.y;z<=hi.y;z++){
    if(!installedEnds.TryGetValue(new int2(x,z),out var ends))continue;
    foreach(var end in ends){
     if(end.Asset!=asset)continue;
     float error=ParallelHoverGeometry.ContinuationError(end.Incoming,outgoing,degree==2);
     if(!math.isfinite(error)||(result.Found&&error>=result.Error)||!SourceMatches(end,owner,node,neighbour,degree)||OccupiedEnd(end))continue;
     result=new EndMatch{Found=true,Through=degree==2,Error=error,Incoming=end.Incoming};
    }
   }
   return result;
  }
  // Reconstruct an installed custom offset even if the offset slider is now zero.
  List<ParallelPath> ExtensionPaths(Entity owner,ParallelPaths paths,Entity asset){
   if(paths.ExtensionRevision==endRevision&&paths.ExtensionAsset==asset&&paths.ExtensionHeight==ParallelHeight)return paths.Extensions;
   paths.ExtensionRevision=endRevision;paths.ExtensionAsset=asset;paths.ExtensionHeight=ParallelHeight;
   var shape=paths.Shape;var edge=EntityManager.GetComponentData<Edge>(owner);
   int used=0;
   void Collect(bool start){
    var left=start?shape.m_Start.m_Left.a:shape.m_End.m_Left.d;
    var right=start?shape.m_Start.m_Right.a:shape.m_End.m_Right.d;
    var tangent=start?shape.m_Start.m_Left.b-left:shape.m_End.m_Left.c-left;
    var span=right.xz-left.xz;
    var node=start?edge.m_Start:edge.m_End;
    int degree=NeighbourAt(node,owner,out var neighbour);
    if(degree!=1&&degree!=2)return;
    var lo=EndCell(math.min(left,right)-25f);var hi=EndCell(math.max(left,right)+25f);
    for(int x=lo.x;x<=hi.x;x++)for(int z=lo.y;z<=hi.y;z++){
     if(!installedEnds.TryGetValue(new int2(x,z),out var ends))continue;
     foreach(var end in ends){
      if(end.Asset!=asset||end.Road==owner||used>=12)continue;
      var forward=math.normalizesafe((end.Incoming.d-end.Incoming.c).xz);
      var toward=math.normalizesafe(tangent.xz);
      if(math.dot(forward,toward)<.87f)continue;
      if(!ParallelHoverGeometry.TryCrossFraction(left.xz,right.xz,end.Incoming.d.xz,math.normalizesafe(forward+toward),out float t))continue;
      var first=Between(shape.m_Start.m_Left,shape.m_Start.m_Right,t,0);
      var last=Between(shape.m_End.m_Left,shape.m_End.m_Right,t,0);
      var outward=RenderReusePolicy.Raise(start?first:Geometry.Reverse(last),ParallelHeight);
      if(!math.isfinite(ParallelHoverGeometry.ContinuationError(end.Incoming,outward,degree==2))||
         !SourceMatches(end,owner,node,neighbour,degree)||OccupiedEnd(end))continue;
      int i=0;while(i<paths.Extensions.Count&&math.abs(paths.Extensions[i].CrossFraction-t)*math.length(span)>.02f)i++;
      if(i<used)continue;
      if(i==paths.Extensions.Count){
       var candidate=new ParallelPath{Owner=paths,CrossFraction=t,FromInstalled=true};
       foreach(var c in new[]{first,last}){candidate.Curves.Add(c);candidate.Arcs.Add(new ParallelSnapArc(new Geometry.Arc(c)));}
       paths.Extensions.Add(candidate);
      }
      var swap=paths.Extensions[used];paths.Extensions[used]=paths.Extensions[i];paths.Extensions[i]=swap;used++;
     }
    }
   }
   Collect(true);Collect(false);
   if(used<paths.Extensions.Count)paths.Extensions.RemoveRange(used,paths.Extensions.Count-used);
   return paths.Extensions;
  }
  ContinuationCache PathContinuation(Entity owner,ParallelPath path,Entity asset){
   var cached=path.Continuation;
   if(cached.Revision==endRevision&&cached.Asset==asset&&cached.Offset==ParallelOffset&&cached.Height==ParallelHeight)return cached;
   cached=new ContinuationCache{Revision=endRevision,Asset=asset,Offset=ParallelOffset,Height=ParallelHeight};
   if(installedEnds.Count!=0&&EntityManager.HasComponent<EdgeGeometry>(owner)&&IsRoad(owner)){
    Bezier4x3 Shift(Bezier4x3 c)=>RenderReusePolicy.Raise(ParallelOffset==0?c:DrawnLinePolicy.OffsetFollowing(c,ParallelOffset),ParallelHeight);
    cached.First=FindContinuation(owner,asset,Shift(path.Curves[0]));
    cached.Last=FindContinuation(owner,asset,Geometry.Reverse(Shift(path.Curves[path.Curves.Count-1])));
   }
   path.Continuation=cached;return cached;
  }
  List<Bezier4x3> ContinueParallelPath(List<Bezier4x3> fitted,ContinuationCache matches){
   continuedPlacement.Clear();continuedPlacement.AddRange(fitted);
   void Join(EndMatch match,bool start){
    if(!match.Found)return;
    int index=start?0:continuedPlacement.Count-1;
    var outgoing=start?continuedPlacement[index]:Geometry.Reverse(continuedPlacement[index]);
    var incoming=match.Incoming;
    // Recheck the fitted world heights. Only the winner has its deck mesh sampled.
    if(!math.isfinite(ParallelHoverGeometry.ContinuationError(incoming,outgoing,match.Through)))return;
    previewConnections.Add(incoming.d);
    var delta=outgoing.a-incoming.d;
    var tangent=math.normalizesafe(outgoing.b-outgoing.a);
    float ahead=math.dot(delta,tangent);
    if(ahead<1f){
     var shift=incoming.d+tangent*math.max(0,ahead)-outgoing.a;
     outgoing.a+=shift;outgoing.b+=shift;
    }
    if(math.distancesq(incoming.d,outgoing.a)<=.0064f){
     outgoing.b+=incoming.d-outgoing.a;outgoing.a=incoming.d;
    }else{
     var bridge=ParallelHoverGeometry.Join(incoming,outgoing);
     if(start){continuedPlacement.Insert(0,bridge);index++;}
     else continuedPlacement.Add(Geometry.Reverse(bridge));
    }
    continuedPlacement[index]=start?outgoing:Geometry.Reverse(outgoing);
   }
   Join(ParallelReverse?matches.Last:matches.First,true);
   Join(ParallelReverse?matches.First:matches.Last,false);
   return continuedPlacement;
  }
 }
}
