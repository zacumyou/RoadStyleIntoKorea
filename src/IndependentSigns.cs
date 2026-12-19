using System;
using System.Collections.Generic;
using Game.Common;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
using Transform=Game.Objects.Transform;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  static readonly HashSet<string> signSurfaces=SignSurfaceNames();
  static HashSet<string> SignSurfaceNames(){
   var result=new HashSet<string>(StringComparer.Ordinal){"CSKRSignMountSocket"};
   foreach(var table in new[]{ModularSignCatalog.Names,ModularSignCatalog.LargeNames,
      ModularSignCatalog.LedNames,ModularSignCatalog.LargeLedNames})
    foreach(var name in table)if(name.Length!=0)result.Add(name);
   return result;
  }
  bool IndependentHost(Entity target){
   if(!Live(target)||!EntityManager.HasComponent<Game.Objects.Static>(target)||
      !EntityManager.HasComponent<Transform>(target)||!EntityManager.HasComponent<ObjectGeometryData>(Prefab(target))||
      signSurfaces.Contains(assets.Name(Prefab(target))))return false;
   // A prop can have a road as its parent (stops, attached props). The actual
   // network light stays on the road workflow even when the ray hits its mesh.
   var original=target;
   for(int i=0;i<16;i++){
    if(!Live(target)||EntityManager.HasComponent<GeneratedPaint>(target)||
       EntityManager.HasComponent<Game.Tools.Hidden>(target)||EntityManager.HasComponent<Overridden>(target))return false;
    if(EntityManager.HasComponent<Game.Net.Edge>(target)||EntityManager.HasComponent<Game.Net.Node>(target)||
       EntityManager.HasComponent<Game.Net.Lane>(target)||IsRoad(target))
     return i>0&&!NetworkPole(original,out _,out _);
    if(!EntityManager.HasComponent<Owner>(target))return true;
    target=EntityManager.GetComponentData<Owner>(target).m_Owner;
    if(target==Entity.Null)return true;
   }
   return false;
  }

  internal static bool LoosePropHit(Colossal.Mathematics.Line3.Segment ray,Transform pose,
    Colossal.Mathematics.Bounds3 box,out float t,out float3 point,out float3 normal){
   t=0;point=normal=default;
   var q=math.inverse(pose.m_Rotation);
   var local=new Colossal.Mathematics.Line3.Segment(math.rotate(q,ray.a-pose.m_Position),math.rotate(q,ray.b-pose.m_Position));
   var pad=math.cmax(box.max.xz-box.min.xz)<.8f?.11f:.015f;
   var margin=new float3(pad,0,pad);
   var expanded=new Colossal.Mathematics.Bounds3(box.min-margin,box.max+margin);
   if(!Colossal.Mathematics.MathUtils.Intersect(expanded,local,out var hit))return false;
   t=hit.x;if(!(t>0&&t<=1))return false;
   var p=math.lerp(local.a,local.b,t);
   var d=math.min(math.abs(p-expanded.min),math.abs(p-expanded.max));
   if(d.y<math.min(d.x,d.z)&&pad<.1f)return false;
   var side=d.x<d.z?new float3(1,0,0):new float3(0,0,1);
   normal=math.rotate(pose.m_Rotation,side);
   point=pose.m_Position+math.rotate(pose.m_Rotation,math.clamp(p,box.min,box.max));
   return true;
  }

  internal bool IndependentTarget(Entity target,float3 point,float3 normal,float3 camera,bool precise,out SocketPick pick){
   pick=default;
   if(!IndependentHost(target)||!math.all(math.isfinite(point))||!math.all(math.isfinite(normal)))return false;
   var pose=EntityManager.GetComponentData<Transform>(target);
   var bounds=EntityManager.GetComponentData<ObjectGeometryData>(Prefab(target)).m_Bounds;
   float height=bounds.max.y;
   if(!(height>.3f)||!math.isfinite(height))return false;
   float3 eye=camera-point;eye.y=0;
   float3 face=math.normalizesafe(eye,new float3(0,0,1));
   bool pole=SocketPosition(target,out _)||
    (height>=1.2f&&math.cmax(math.max(math.abs(bounds.min.xz),math.abs(bounds.max.xz)))<=.32f);
   if(pole){
    float h=precise?point.y-pose.m_Position.y:1.8f;
    pick=new SocketPick{Host=target,Base=pose.m_Position,Height=math.min(64,height),PointerHeight=h,Travel=-face};
   }else{
    // Only a vertical face supports an upright panel. Reject roofs and floors.
    if(math.abs(normal.y)>.65f)return false;
    if(math.lengthsq(normal.xz)<.01f)normal=face;
    normal.y=0;normal=math.normalize(normal);
    if(math.dot(face,normal)<0)normal=-normal;
    float low=math.max(pose.m_Position.y+bounds.min.y,point.y-32);
    float high=math.min(pose.m_Position.y+height,point.y+32);
    if(!math.isfinite(low)||high<=low||point.y<low-.1f||point.y>high+.1f)return false;
    pick=new SocketPick{Host=target,Base=new float3(point.x,low,point.z),Height=high-low,
     PointerHeight=point.y-low,Travel=-normal,Wall=true};
   }
   return true;
  }

  internal void IndependentSignTool(SocketPick pick,Game.Rendering.OverlayRenderSystem.Buffer overlay,bool apply){
   ModularTarget=0;automaticSize=0;SignAdvice.ClearRoadSpeed();
   var anchor=new ManualDecalChoice{Kind=ManualDecalChoice.Modular,Width=1};
   // No road speed or lane count is inferred from a previously hovered road.
   var batch=LayoutSockets(anchor,pick.Height,pick.PointerHeight,0,out bool fits,out bool valid);
   float radius=pick.Wall?-.042f:SocketFront(pick.Host);
   for(int i=0;i<batch.Count;i++)
    DrawSignDraft(overlay,pick.Base,pick.Travel,batch.At(i),!fits||!valid,radius,i==0,!pick.Wall);
   if(!apply)return;
   if(!valid||!fits){ModularFailure=valid?"space":"speed";return;}
   var pose=EntityManager.GetComponentData<Transform>(pick.Host);
   var hostPrefab=Prefab(pick.Host);
   QueueIndependentSigns(pick,batch,radius,pose,hostPrefab);
  }

  struct LoosePart {
   internal Entity Prefab;
   internal Transform Pose;
  }
  // Ignore another click on the same point while the game completes registration.
  // A moved or bulldozed prop must never block another placement.
  Entity lastLooseHost;
  int lastLooseTime;
  List<LoosePart> lastLooseParts;
  List<Entity> lastLooseItems;
  void RememberLoosePlacement(Entity host,List<Entity> created,List<LoosePart> parts){
   lastLooseHost=host;lastLooseItems=created;lastLooseParts=parts;lastLooseTime=Environment.TickCount;
  }
  bool RecentLoosePlacement(Entity host,List<LoosePart> parts){
   if(lastLooseHost!=host||lastLooseParts==null||lastLooseParts.Count!=parts.Count||
      unchecked((uint)(Environment.TickCount-lastLooseTime))>=8000)return false;
   for(int i=0;i<parts.Count;i++){
    var p=parts[i];var old=lastLooseParts[i];var e=lastLooseItems[i];
    if(p.Prefab!=old.Prefab||math.distancesq(p.Pose.m_Position,old.Pose.m_Position)>=.0025f||
       !Live(e)||Prefab(e)!=p.Prefab||!EntityManager.HasComponent<Transform>(e)||
       !EntityManager.GetComponentData<Transform>(e).Equals(old.Pose))return false;
   }
   return true;
  }
  void QueueIndependentSigns(SocketPick pick,SocketBatch batch,float radius,Transform before,Entity hostPrefab){
   localStyleCommands.Enqueue(()=>{
    if(saving||!IndependentHost(pick.Host)||hostPrefab!=Prefab(pick.Host)||
       !before.Equals(EntityManager.GetComponentData<Transform>(pick.Host))){ModularFailure="changed";return;}
    var rotation=ChevronPolicy.Orientation(pick.Travel,default,false);
    var parts=new List<LoosePart>(batch.Count*4);
    bool ready=true;
    void Add(string name,float3 offset){
     if(pick.Wall&&name=="CSKRSignMountSocket")return;
     var prefab=assets.Get(name);
     if(!RoadSignReady(name)||!EntityManager.HasComponent<ObjectGeometryData>(prefab)){ready=false;return;}
     if(pick.Wall){
      // Rest the back of the model (including integral clamps) against the wall.
      var box=EntityManager.GetComponentData<ObjectGeometryData>(prefab).m_Bounds;
      offset.z=.018f-box.min.z;
     }
     var pos=pick.Base+math.rotate(rotation,offset);
     if(!math.all(math.isfinite(pos))){ready=false;return;}
     parts.Add(new LoosePart{Prefab=prefab,Pose=new Transform(pos,rotation)});
    }
    for(int i=0;i<batch.Count;i++){
     var c=batch.At(i);
     SignParts(c.Symbol,0,Add,c.SocketHeight,radius);
    }
    if(!ready||parts.Count==0){ModularFailure="asset";return;}
    if(RecentLoosePlacement(pick.Host,parts)){ModularFailure="space";return;}
    // Native standalone objects. No RSIK records, owner links or generated-paint tags.
    var created=new List<Entity>(parts.Count);
    try{
     foreach(var part in parts){
      var e=EntityManager.CreateEntity(EntityManager.GetComponentData<ObjectData>(part.Prefab).m_Archetype);
      created.Add(e);
      EntityManager.SetComponentData(e,new PrefabRef{m_Prefab=part.Prefab});
      EntityManager.SetComponentData(e,part.Pose);
      if(EntityManager.HasComponent<Owner>(e))EntityManager.RemoveComponent<Owner>(e);
      if(EntityManager.HasComponent<Game.Objects.Elevation>(e))EntityManager.SetComponentData(e,default(Game.Objects.Elevation));
      else EntityManager.AddComponent<Game.Objects.Elevation>(e);
      if(!EntityManager.HasComponent<Created>(e))EntityManager.AddComponent<Created>(e);
      if(!EntityManager.HasComponent<Updated>(e))EntityManager.AddComponent<Updated>(e);
     }
    }catch{
     foreach(var e in created)if(EntityManager.Exists(e))EntityManager.DestroyEntity(e);
     ModularFailure="asset";throw;
    }
    for(int i=0;i<created.Count;i++)RegisterLoose(created[i],parts[i].Prefab);
    RememberLoosePlacement(pick.Host,created,parts);
    ModularFailure="";
    TestTrace.Event("SIGN_PROP",$"target={pick.Host} prefab={hostPrefab} wall={pick.Wall} signs={batch.Count} objects={parts.Count}");
   });
  }
 }
}
