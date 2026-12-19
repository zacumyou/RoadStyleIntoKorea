using Colossal.Collections;
using Colossal.Mathematics;
using Game.Common;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 public partial class EdgeStyleTool {
  bool SocketPlacementMode()=>ManualDecalKind==ManualDecalChoice.Modular&&
   ModularSignSpec.Mount(World.GetExistingSystemManaged<StyleSystem>()?.ModularSelection??0)==1;

  bool StyleRaycast(StyleSystem system,out Entity owner,out RaycastHit hit,out StyleSystem.SocketPick socket){
   socket=default;
   if(!SocketPlacementMode())return ParallelRaycast(out owner,out hit);
   owner=Entity.Null;hit=default;
   if(system.SignSearchFocused)return false;
   var camera=World.GetExistingSystemManaged<Game.Rendering.CameraUpdateSystem>()?.activeCamera;
   if(camera==null)return false;
   var keyboard=UnityEngine.InputSystem.Keyboard.current;
   bool precise=keyboard!=null&&(keyboard.leftCtrlKey.isPressed||keyboard.rightCtrlKey.isPressed);
   var ray=ToolRaycastSystem.CalculateRaycastLine(camera);
   float length=math.length(ray.b-ray.a);
   if(!math.isfinite(length)||length<.001f)return false;
   bool found=GetRaycastResult(out owner,out hit);
   var layers=requireUnderground?CollisionMask.Underground:CollisionMask.OnGround|CollisionMask.Overground;
   if(found){
    var target=hit.m_HitEntity!=Entity.Null?hit.m_HitEntity:owner;
    bool network=system.NetworkPole(target,out var road,out var foot);
    if(network&&!precise){
     owner=road;
     socket=new StyleSystem.SocketPick{Road=road,Host=target,Base=foot};
     hit=new RaycastHit{m_HitEntity=road,m_HitPosition=foot,m_Position=foot};return true;
    }
    if(!network&&system.IndependentTarget(target,hit.m_HitPosition,hit.m_HitDirection,ray.a,precise,out socket))return true;
    var point=ParallelHoverGeometry.PointerAtHeight(ray,hit.m_HitPosition);
    float distance=math.distance(ray.a,point);
    distance=system.VisibleSocketDistance(owner,ray,distance);
    if(owner!=target)distance=system.VisibleSocketDistance(target,ray,distance);
    ray=new Line3.Segment(ray.a,math.lerp(ray.a,ray.b,math.min(1,(distance+(network?.45f:.12f))/length)));
    if(!network&&system.PickLooseProp(ray,layers,precise,out socket))return true;
    if(!precise)return true;
   }else{
    if(system.PickLooseProp(ray,layers,precise,out socket))return true;
    if(!precise)return false;
   }
   socket=system.PickSocket(ray,layers);
   if(socket.Host==Entity.Null){
    system.ModularTarget=0;
    return false;
   }
   // Keep the saved road-relative anchor at ground level, even at the pole tip.
   owner=socket.Road;
   hit=new RaycastHit{m_HitEntity=owner,m_HitPosition=socket.Base,m_Position=socket.Base};
   return true;
  }
 }

 public partial class StyleSystem {
  // A narrow prop over asphalt may lose the native pick to the road. Search only
  // the visible segment and test the actual prop in its rotated local frame.
  struct SocketProps:INativeQuadTreeIterator<Entity,QuadTreeBoundsXZ>{
   internal Line3.Segment Ray;
   internal NativeList<Entity> Items;
   public bool Intersect(QuadTreeBoundsXZ b)=>MathUtils.Intersect(MathUtils.Expand(b.m_Bounds,new float3(.12f)),Ray,out _);
   public void Iterate(QuadTreeBoundsXZ b,Entity e){if(Intersect(b))Items.Add(e);}
  }
  internal bool PickLooseProp(Line3.Segment ray,CollisionMask layers,bool precise,out SocketPick best){
   best=default;
   var search=World.GetExistingSystemManaged<Game.Objects.SearchSystem>();
   if(search==null)return false;
   var tree=search.GetStaticSearchTree(true,out var deps);
   deps.Complete();
   using(var items=new NativeList<Entity>(Allocator.Temp)){
    var query=new SocketProps{Ray=ray,Items=items};
    tree.Iterate(ref query);
    float nearest=1.0001f;
    foreach(var e in items){
     if(!Live(e)||!EntityManager.HasComponent<Game.Objects.Static>(e)||!EntityManager.HasComponent<Game.Objects.Transform>(e))continue;
     var prefab=Prefab(e);
     if(!EntityManager.HasComponent<Game.Prefabs.ObjectGeometryData>(prefab))continue;
     var data=EntityManager.GetComponentData<Game.Prefabs.ObjectGeometryData>(prefab);
     var size=data.m_Bounds.max-data.m_Bounds.min;
     if(size.y<.55f||math.cmax(size.xz)>8||math.cmin(size.xz)>1.8f||
        (data.m_Flags&(Game.Objects.GeometryFlags.Marker|Game.Objects.GeometryFlags.HasLot))!=0)continue;
     var mask=EntityManager.HasComponent<Game.Objects.Elevation>(e)?
      Game.Objects.ObjectUtils.GetCollisionMask(data,EntityManager.GetComponentData<Game.Objects.Elevation>(e),true):
      Game.Objects.ObjectUtils.GetCollisionMask(data,true);
     if((mask&layers)==0)continue;
     var pose=EntityManager.GetComponentData<Game.Objects.Transform>(e);
     if(!LoosePropHit(ray,pose,data.m_Bounds,out float t,out var point,out var normal)||t>=nearest)continue;
     if(!IndependentTarget(e,point,normal,ray.a,precise,out var candidate))continue;
     best=candidate;nearest=t;
    }
   }
   return best.Host!=Entity.Null;
  }

  struct SocketRoads:INativeQuadTreeIterator<Entity,QuadTreeBoundsXZ>{
   internal Line3.Segment Ray;
   internal NativeList<Entity> Items;
   public bool Intersect(QuadTreeBoundsXZ b){
    var area=b.m_Bounds;
    return MathUtils.Intersect(new Bounds3(area.min-1f,area.max+new float3(1,64,1)),Ray,out _);
   }
   public void Iterate(QuadTreeBoundsXZ b,Entity e){if(Intersect(b))Items.Add(e);}
  }
  readonly System.Collections.Generic.HashSet<Entity> socketOwners=new System.Collections.Generic.HashSet<Entity>();
  internal SocketPick PickSocket(Line3.Segment ray,CollisionMask layers){
   var best=default(SocketPick);
   var tree=World.GetOrCreateSystemManaged<Game.Net.SearchSystem>().GetNetSearchTree(true,out var deps);
   deps.Complete();
   using(var items=new NativeList<Entity>(Allocator.Temp)){
    var query=new SocketRoads{Ray=ray,Items=items};
    tree.Iterate(ref query);
    socketOwners.Clear();
    void Consider(Entity owner){
     if(!socketOwners.Add(owner)||!Live(owner)||!EntityManager.HasBuffer<Game.Objects.SubObject>(owner))return;
     var candidate=best;
     ConsiderSocketOwner(owner,ray,.35f,ref candidate);
     if(candidate.Host!=best.Host&&ParallelLayer(candidate.Road,layers))best=candidate;
    }
    // A moved far-side display can extend beyond the node search bounds.
    foreach(var owner in items){
     Consider(owner);
     if(!IsRoad(owner)||!EntityManager.HasComponent<Game.Net.Edge>(owner))continue;
     var edge=EntityManager.GetComponentData<Game.Net.Edge>(owner);
     Consider(edge.m_Start);
     Consider(edge.m_End);
    }
   }
   return best;
  }
 }
}
