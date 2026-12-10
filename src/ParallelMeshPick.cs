using System.Collections.Generic;using Colossal.Mathematics;using Game.Common;using Game.Net;using Game.Prefabs;using Game.Tools;using Unity.Collections;using Unity.Entities;using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class EdgeStyleTool {
 struct ParallelPickBox {internal Entity Owner;internal float3 Origin;internal quaternion Inverse;internal Bounds3 Local;}
 struct ParallelPickGroup {internal Entity Owner;internal Bounds3 Bounds;internal int Start,End;}
 readonly List<ParallelPickGroup> parallelPickGroups=new List<ParallelPickGroup>();
 readonly List<ParallelPickBox> parallelPickBoxes=new List<ParallelPickBox>();float parallelPickUntil;
 readonly Dictionary<Entity,float3> parallelProfiles=new Dictionary<Entity,float3>();
 Line3.Segment parallelPointerRay;bool validParallelRay,parallelMarkerOnly;
 UnityEngine.Camera parallelCamera;
 float ParallelPixelScale(float3 position){
  var camera=parallelCamera;if(camera==null||camera.pixelHeight<1)return .08f;
  float halfHeight=camera.orthographic?camera.orthographicSize:camera.WorldToScreenPoint((UnityEngine.Vector3)position).z*math.tan(math.radians(camera.fieldOfView)*.5f);
  return math.max(.001f,2f*halfHeight/camera.pixelHeight);
 }
 bool TryParallelPrefabBounds(Entity prefab,out Bounds3 bounds){
   float3 min=new float3(float.MaxValue),max=new float3(float.MinValue);
   if(EntityManager.HasBuffer<SubMesh>(prefab))foreach(var mesh in EntityManager.GetBuffer<SubMesh>(prefab,true))if(EntityManager.HasComponent<MeshData>(mesh.m_SubMesh)){
    var b=EntityManager.GetComponentData<MeshData>(mesh.m_SubMesh).m_Bounds;
    for(int k=0;k<8;k++){var p=math.rotate(mesh.m_Rotation,new float3((k&1)==0?b.min.x:b.max.x,(k&2)==0?b.min.y:b.max.y,(k&4)==0?b.min.z:b.max.z))+mesh.m_Position;min=math.min(min,p);max=math.max(max,p);}
   }
   if(min.x>max.x){if(!EntityManager.HasComponent<NetLaneGeometryData>(prefab)){bounds=default;return false;}var size=EntityManager.GetComponentData<NetLaneGeometryData>(prefab).m_Size;min=new float3(-size.x*.5f,0,0);max=new float3(size.x*.5f,size.y,0);}
   bounds=new Bounds3(min,max);return true;
 }
 void CacheParallelMeshBounds(){
  if(UnityEngine.Time.realtimeSinceStartup<parallelPickUntil)return;parallelPickUntil=UnityEngine.Time.realtimeSinceStartup+.4f;parallelPickBoxes.Clear();parallelPickGroups.Clear();parallelProfiles.Clear();
  var style=World.GetExistingSystemManaged<StyleSystem>();
  style?.ResetParallelEndIndex();
  var prefabBounds=new Dictionary<Entity,Bounds3>();
  using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ParallelLaneMember>(),ComponentType.ReadOnly<Curve>(),ComponentType.ReadOnly<Edge>()))using(var items=q.ToEntityArray(Allocator.Temp))foreach(var e in items){
   if(!OwnedParallel(e))continue;var prefab=EntityManager.GetComponentData<Game.Tools.EditorContainer>(e).m_Prefab;
   var road=EntityManager.HasComponent<ParallelSourceRoad>(e)?EntityManager.GetComponentData<ParallelSourceRoad>(e).Road:Entity.Null;
   style?.IndexParallelEnds(e,prefab,road,EntityManager.GetComponentData<Curve>(e).m_Bezier);
   if(!prefabBounds.TryGetValue(prefab,out var bounds)){
    if(!TryParallelPrefabBounds(prefab,out bounds))continue;
    prefabBounds.Add(prefab,bounds);
   }
   var min=bounds.min;var max=bounds.max;
   parallelProfiles[e]=new float3(min.x,max.x,max.y);
   var curve=EntityManager.GetComponentData<Curve>(e);int first=parallelPickBoxes.Count;var controls=curve.m_Bezier;float expand=math.max(math.cmax(math.abs(min)),math.cmax(math.abs(max)))+.1f;
   var overall=new Bounds3(math.min(math.min(controls.a,controls.b),math.min(controls.c,controls.d))-expand,math.max(math.max(controls.a,controls.b),math.max(controls.c,controls.d))+expand);int count=math.clamp((int)math.ceil(curve.m_Length/2),1,128);
   var next=Geometry.Position(controls,0);
   for(int i=0;i<count;i++){var a=next;var b=next=Geometry.Position(controls,(float)(i+1)/count);float length=math.distance(a,b);if(length<.001f)continue;
    var rotation=quaternion.LookRotationSafe(b-a,new float3(0,1,0));parallelPickBoxes.Add(new ParallelPickBox{Owner=e,Origin=a,Inverse=math.inverse(rotation),Local=new Bounds3(new float3(min.x,min.y,0),new float3(max.x,max.y,length))});
   }
   parallelPickGroups.Add(new ParallelPickGroup{Owner=e,Bounds=overall,Start=first,End=parallelPickBoxes.Count});
  }
 }
 bool ParallelRaycast(out Entity owner,out RaycastHit hit){
  bool found=GetRaycastResult(out owner,out hit);if(!IsParallelLaneMode)return found;
  parallelCamera=World.GetExistingSystemManaged<Game.Rendering.CameraUpdateSystem>()?.activeCamera;
  parallelMarkerOnly=false;validParallelRay=false;if(parallelCamera==null)return found;
  var ray=ToolRaycastSystem.CalculateRaycastLine(parallelCamera);float length=math.distance(ray.a,ray.b);
  if(length<.001f)return found;parallelPointerRay=ray;validParallelRay=true;
  CacheParallelMeshBounds();
  // The road deck, terrain and buildings all occlude lanes behind them.
  // m_Position may be snapped. Project the pointer to the native hit height.
  float3 surface=ParallelHoverGeometry.PointerAtHeight(ray,hit.m_HitPosition);
  float visible=found?math.min(1,(math.distance(ray.a,surface)+.12f)/length):1;
  var tip=math.lerp(ray.a,ray.b,visible);
  var visibleRay=new Line3.Segment(ray.a,tip);
  bool allowMargin=!found||EntityManager.HasComponent<Game.Common.Terrain>(owner)||EntityManager.HasComponent<Game.Net.Road>(owner)||
   EntityManager.HasComponent<Game.Net.Node>(owner)||ParallelHit(hit.m_HitEntity,owner)!=Entity.Null;
  float bestPad=float.PositiveInfinity,best=1;Entity picked=Entity.Null;
  foreach(var group in parallelPickGroups){
   const float maxPad=.30f;
   if(group.Start==group.End||!MathUtils.Intersect(new Bounds3(group.Bounds.min-maxPad,group.Bounds.max+maxPad),visibleRay,out _)||!OwnedParallel(group.Owner))continue;
   float limit=allowMargin?math.clamp(ParallelPixelScale(found?surface:parallelPickBoxes[group.Start].Origin)*4f,.08f,maxPad):0;
   for(int index=group.Start;index<group.End;index++){
    var box=parallelPickBoxes[index];
    var local=new Line3.Segment(math.rotate(box.Inverse,ray.a-box.Origin),math.rotate(box.Inverse,tip-box.Origin));
    float pad=ParallelHoverGeometry.MeshPadding(box.Local,local,limit,out float depth);
    if(!ParallelHoverGeometry.PreferMesh(pad,depth,bestPad,best))continue;
    bestPad=pad;best=depth;picked=box.Owner;
   }
  }
  if(picked==Entity.Null){
   if(found){var native=ParallelHit(hit.m_HitEntity,owner);parallelMarkerOnly=native!=Entity.Null&&parallelProfiles.ContainsKey(native);}
   return found;
  }
  owner=picked;best*=visible;var point=math.lerp(ray.a,ray.b,best);hit=new RaycastHit{m_HitEntity=picked,m_HitPosition=point,m_Position=point,m_NormalizedDistance=best};return true;
 }
}}
