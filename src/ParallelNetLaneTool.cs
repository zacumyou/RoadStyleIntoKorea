using System.Collections.Generic;
using Colossal.Serialization.Entities;
using Colossal.Mathematics;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
namespace RoadStyleIntoKorea {
 // Only transient definitions carry this tag. Placed networks are ordinary native containers.
 public struct ParallelLaneDefinition:IComponentData {}
 public partial class EdgeStyleTool {
  readonly ParallelDottedOverlay strokeDots=new ParallelDottedOverlay(),connectDots=new ParallelDottedOverlay();
  bool parallelDeleting,parallelDragging,parallelStrokeExtended;
  internal bool ParallelInputBusy=>ParallelPending||parallelDragging;
  Entity parallelDragAsset,parallelDragTarget;
  readonly List<Bezier4x3> parallelStroke=new List<Bezier4x3>();
  void CancelParallelStroke(){parallelDragging=false;parallelStrokeExtended=false;parallelStroke.Clear();parallelDragTarget=Entity.Null;}
  void ParallelStroke(StyleSystem system,Entity target,List<Bezier4x3> paths,Game.Rendering.OverlayRenderSystem.Buffer draw,float scale){
   var mouse=UnityEngine.InputSystem.Mouse.current;if(mouse==null)return;
   if(mouse.rightButton.wasPressedThisFrame){CancelParallelStroke();return;}
   if(!parallelDragging&&(applyAction.WasPressedThisFrame()||mouse.leftButton.wasPressedThisFrame)&&paths!=null&&system.ParallelPrefab()!=Entity.Null){CancelParallelStroke();parallelDragging=true;parallelDragAsset=system.ParallelPrefab();}
   if(parallelDragging&&mouse.leftButton.isPressed&&paths!=null&&parallelStroke.Count+paths.Count+1<=64){
    bool duplicate=false;foreach(var c in parallelStroke)foreach(var p in paths)if(Geometry.SameCurve(c,p)||Geometry.SameCurve(c,Geometry.Reverse(p)))duplicate=true;
    if(!duplicate){var next=new List<Bezier4x3>(paths);bool accepted=parallelStroke.Count==0;
     if(!accepted){var end=parallelStroke[parallelStroke.Count-1];
      float tail=math.min(math.distancesq(end.d,next[0].a),math.distancesq(end.d,next[next.Count-1].d));float head=math.min(math.distancesq(parallelStroke[0].a,next[0].a),math.distancesq(parallelStroke[0].a,next[next.Count-1].d));
      if(!parallelStrokeExtended&&head+.01f<tail){parallelStroke.Reverse();for(int n=0;n<parallelStroke.Count;n++)parallelStroke[n]=Geometry.Reverse(parallelStroke[n]);end=parallelStroke[parallelStroke.Count-1];}
      if(math.distancesq(end.d,next[next.Count-1].d)<math.distancesq(end.d,next[0].a)){next.Reverse();for(int n=0;n<next.Count;n++)next[n]=Geometry.Reverse(next[n]);}
      bool connected=target==parallelDragTarget;
      if(EntityManager.HasComponent<Edge>(target)&&EntityManager.HasComponent<Edge>(parallelDragTarget)){var a=EntityManager.GetComponentData<Edge>(target);var b=EntityManager.GetComponentData<Edge>(parallelDragTarget);var shared=a.m_Start==b.m_Start||a.m_Start==b.m_End?a.m_Start:a.m_End==b.m_Start||a.m_End==b.m_End?a.m_End:Entity.Null;connected=false;if(shared!=Entity.Null&&EntityManager.HasBuffer<ConnectedEdge>(shared)){int roads=0;foreach(var item in EntityManager.GetBuffer<ConnectedEdge>(shared,true))if(system.IsRoad(item.m_Edge))roads++;connected=roads==2;}}
      else if(EntityManager.HasComponent<Edge>(target)){var e=EntityManager.GetComponentData<Edge>(target);connected=e.m_Start==parallelDragTarget||e.m_End==parallelDragTarget;}
      else if(EntityManager.HasComponent<Edge>(parallelDragTarget)){var e=EntityManager.GetComponentData<Edge>(parallelDragTarget);connected=e.m_Start==target||e.m_End==target;}
      float gap=math.distance(end.d,next[0].a);accepted=connected&&gap<32&&math.dot(math.normalizesafe(Geometry.Tangent(end,1)),math.normalizesafe(Geometry.Tangent(next[0],0)))>.5f;
      if(accepted&&gap>.05f)parallelStroke.Add(StyleSystem.ParallelJoin(end,next[0]));
     }
     if(accepted){if(parallelStroke.Count>0)parallelStrokeExtended=true;parallelStroke.AddRange(next);parallelDragTarget=target;}
    }
   }
   strokeDots.Draw(draw,parallelStroke,new Color(.15f,.75f,1,.70f),scale);
   if(parallelDragging&&mouse.leftButton.wasReleasedThisFrame){var curves=new List<Bezier4x3>(parallelStroke);var asset=parallelDragAsset;TestTrace.Event("PARALLEL_STROKE_COMMIT","curves="+curves.Count);CancelParallelStroke();BeginParallelPlacement(curves,asset);}
  }

  Entity parallelConnectStart;Bezier4x3 parallelConnectCurve;
  struct ParallelEndpoint {internal Entity Entity;internal bool Start;internal float3 Position;}
  readonly List<ParallelEndpoint> parallelEndpoints=new List<ParallelEndpoint>();
  float parallelEndpointTime;float3 parallelEndpointCenter;
  void RefreshParallelEndpoints(float3 hit){
   if(UnityEngine.Time.realtimeSinceStartup<parallelEndpointTime&&math.distancesq(hit,parallelEndpointCenter)<16)return;
   parallelEndpointTime=UnityEngine.Time.realtimeSinceStartup+.4f;parallelEndpointCenter=hit;parallelEndpoints.Clear();
   using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ParallelLaneMember>(),ComponentType.ReadOnly<Curve>(),ComponentType.ReadOnly<Edge>()))using(var entities=q.ToEntityArray(Allocator.Temp))foreach(var e in entities){
    if(!OwnedParallel(e))continue;var c=EntityManager.GetComponentData<Curve>(e).m_Bezier;
    if(math.distancesq(c.a,hit)<400)parallelEndpoints.Add(new ParallelEndpoint{Entity=e,Start=true,Position=c.a});
    if(math.distancesq(c.d,hit)<400)parallelEndpoints.Add(new ParallelEndpoint{Entity=e,Start=false,Position=c.d});
   }
  }
  void DrawParallelEndpoint(Game.Rendering.OverlayRenderSystem.Buffer draw,float3 position,Color color,float size){
   position.y+=.12f;draw.DrawCircle(new Color(.03f,.04f,.05f,.7f),position,size*1.35f);draw.DrawCircle(color,position+new float3(0,.015f,0),size);draw.DrawCircle(new Color(1,1,1,.7f),position+new float3(0,.03f,0),size*.25f);
  }
  void ParallelConnectTool(StyleSystem system,Entity placed,float3 hit,Game.Rendering.OverlayRenderSystem.Buffer draw,float scale){
   if(UnityEngine.InputSystem.Mouse.current?.rightButton.wasPressedThisFrame==true){if(parallelConnectStart!=Entity.Null)system.PlayStyleSound(StyleSound.Cancel);parallelConnectStart=Entity.Null;return;}
   if(!OwnedParallel(parallelConnectStart))parallelConnectStart=Entity.Null;
   RefreshParallelEndpoints(hit);
   Entity candidate=Entity.Null;bool nearStart=false;float radius=math.clamp(scale*10,1.5f,2.5f),best=radius*radius;
   foreach(var endpoint in parallelEndpoints){
    if(!OwnedParallel(endpoint.Entity)||endpoint.Entity==parallelConnectStart)continue;
    var current=EntityManager.GetComponentData<Curve>(endpoint.Entity).m_Bezier;var point=endpoint.Start?current.a:current.d;
    if(math.distancesq(point,hit)>400)continue;
    if(parallelConnectStart!=Entity.Null){if(EntityManager.GetComponentData<Game.Tools.EditorContainer>(endpoint.Entity).m_Prefab!=EntityManager.GetComponentData<Game.Tools.EditorContainer>(parallelConnectStart).m_Prefab)continue;float candidateGap=math.distance(parallelConnectCurve.d,point);if(candidateGap<.05f||candidateGap>32)continue;}
    DrawParallelEndpoint(draw,point,new Color(.15f,.65f,1,1),.55f);
    float distance=math.distancesq(point,hit);if(distance<best){best=distance;candidate=endpoint.Entity;nearStart=endpoint.Start;}
   }
   if(parallelConnectStart!=Entity.Null)DrawParallelEndpoint(draw,parallelConnectCurve.d,new Color(1,.8f,.2f,.7f),.85f);
   placed=candidate;if(placed==Entity.Null)return;
   var curve=EntityManager.GetComponentData<Curve>(placed).m_Bezier;
   DrawParallelEndpoint(draw,nearStart?curve.a:curve.d,new Color(.15f,.65f,1,1),.85f);
   if(parallelConnectStart==Entity.Null){if(applyAction.WasPressedThisFrame()){parallelConnectStart=placed;parallelConnectCurve=nearStart?Geometry.Reverse(curve):curve;system.PlayStyleSound(StyleSound.Point);}return;}
   if(placed==parallelConnectStart)return;
   if(EntityManager.GetComponentData<Game.Tools.EditorContainer>(placed).m_Prefab!=EntityManager.GetComponentData<Game.Tools.EditorContainer>(parallelConnectStart).m_Prefab)return;
   var second=nearStart?curve:Geometry.Reverse(curve);float gap=math.distance(parallelConnectCurve.d,second.a);if(gap<.05f||gap>32)return;
   var bridge=StyleSystem.ParallelJoin(parallelConnectCurve,second);connectDots.DrawOne(draw,bridge,new Color(.15f,.75f,1,.70f),scale);
   if(applyAction.WasPressedThisFrame()){var asset=EntityManager.GetComponentData<Game.Tools.EditorContainer>(placed).m_Prefab;parallelConnectStart=Entity.Null;BeginParallelPlacement(new List<Bezier4x3>{bridge},asset);}
  }
  bool OwnedParallel(Entity e)=>e!=Entity.Null&&EntityManager.Exists(e)&&EntityManager.HasBuffer<ParallelLaneMember>(e)&&EntityManager.HasComponent<Edge>(e)&&EntityManager.HasComponent<Game.Tools.EditorContainer>(e)&&!EntityManager.HasComponent<Owner>(e)&&!EntityManager.HasComponent<Temp>(e)&&!EntityManager.HasComponent<Deleted>(e);
  Entity ParallelHit(Entity hit,Entity owner){if(OwnedParallel(hit))return hit;if(OwnedParallel(owner))return owner;if(EntityManager.Exists(hit)&&EntityManager.HasComponent<Owner>(hit)){var e=EntityManager.GetComponentData<Owner>(hit).m_Owner;if(OwnedParallel(e))return e;}return Entity.Null;}
  void BeginParallelRemoval(Entity target){
   if(ParallelPending||!OwnedParallel(target))return;
   parallelPlaced.Clear();foreach(var member in EntityManager.GetBuffer<ParallelLaneMember>(target,true))if(OwnedParallel(member.Value)&&!parallelPlaced.Contains(member.Value))parallelPlaced.Add(member.Value);
   if(!parallelPlaced.Contains(target))parallelPlaced.Add(target);
   var commands=World.GetOrCreateSystemManaged<ToolOutputBarrier>().CreateCommandBuffer();
   foreach(var original in parallelPlaced){
    var edge=EntityManager.GetComponentData<Edge>(original);var curve=EntityManager.GetComponentData<Curve>(original).m_Bezier;
    var e=commands.CreateEntity();commands.AddComponent(e,new ParallelLaneDefinition());commands.AddComponent(e,new Updated());
    commands.AddComponent(e,new CreationDefinition{m_Original=original,m_SubPrefab=EntityManager.GetComponentData<Game.Tools.EditorContainer>(original).m_Prefab,m_Flags=CreationFlags.Delete});
    commands.AddComponent(e,new NetCourse{m_Curve=curve,m_Length=Colossal.Mathematics.MathUtils.Length(curve),m_FixedIndex=-1,
     m_StartPosition=new CoursePos{m_Entity=edge.m_Start,m_Position=curve.a,m_Rotation=NetUtils.GetNodeRotation(Geometry.Tangent(curve,0)),m_CourseDelta=0},
     m_EndPosition=new CoursePos{m_Entity=edge.m_End,m_Position=curve.d,m_Rotation=NetUtils.GetNodeRotation(Geometry.Tangent(curve,1)),m_CourseDelta=1}});
   }
   parallelDeleting=true;parallelStage=3;parallelDeadline=UnityEngine.Time.realtimeSinceStartup+8;applyMode=ApplyMode.Clear;
   TestTrace.Event("PARALLEL_REMOVE_BEGIN","edges="+parallelPlaced.Count);
  }

  int parallelStage,parallelExpected;float parallelDeadline;Entity parallelLane;
  readonly List<Entity> parallelPlaced=new List<Entity>();
  internal bool ParallelPending=>parallelStage!=0;
  internal bool IsParallelLaneMode=>(prefab as EdgeToolPrefab)?.ParallelLane==true;
  void ClearParallelDefinitions(){
   using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ParallelLaneDefinition>()))using(var entities=q.ToEntityArray(Allocator.Temp)){
    if(entities.Length==0)return;var commands=World.GetOrCreateSystemManaged<ToolOutputBarrier>().CreateCommandBuffer();foreach(var e in entities)commands.DestroyEntity(e);
   }
  }
  void CancelParallelPlacement(){parallelEndpointTime=0;parallelEndpoints.Clear();parallelConnectStart=Entity.Null;CancelParallelStroke();if(parallelStage!=0){ClearParallelDefinitions();applyMode=ApplyMode.Clear;}parallelStage=0;parallelPlaced.Clear();}
  void BeginParallelPlacement(List<Bezier4x3> curves,Entity asset){
   if(ParallelPending||curves==null||curves.Count==0||curves.Count>64||asset==Entity.Null)return;
   var system=World.GetExistingSystemManaged<StyleSystem>();
   if(!GetContainers(GetContainerQuery(),out var container,out _)||container==Entity.Null){system.ParallelStatus="RSIK.Parallel.Unavailable";return;}
   var commands=World.GetOrCreateSystemManaged<ToolOutputBarrier>().CreateCommandBuffer();
   foreach(var curve in curves){
    var e=commands.CreateEntity();commands.AddComponent(e,new ParallelLaneDefinition());commands.AddComponent(e,new Updated());
    commands.AddComponent(e,new CreationDefinition{m_Prefab=container,m_SubPrefab=asset,m_Flags=CreationFlags.SubElevation,m_RandomSeed=1});
    commands.AddComponent(e,new NetCourse{m_Curve=curve,m_Length=Colossal.Mathematics.MathUtils.Length(curve),m_FixedIndex=-1,
     m_StartPosition=new CoursePos{m_Position=curve.a,m_Rotation=NetUtils.GetNodeRotation(Geometry.Tangent(curve,0)),m_CourseDelta=0,m_ParentMesh=-1,m_Flags=CoursePosFlags.IsFirst},
     m_EndPosition=new CoursePos{m_Position=curve.d,m_Rotation=NetUtils.GetNodeRotation(Geometry.Tangent(curve,1)),m_CourseDelta=1,m_ParentMesh=-1,m_Flags=CoursePosFlags.IsLast}});
   }
   // No owner, original, endpoint entity, or connection is copied from the road.
   parallelDeleting=false;parallelLane=asset;parallelExpected=curves.Count;parallelDeadline=UnityEngine.Time.realtimeSinceStartup+8;parallelStage=1;parallelPlaced.Clear();applyMode=ApplyMode.Clear;
   system.ParallelStatus="RSIK.Parallel.Building";TestTrace.Event("PARALLEL_BEGIN","curves="+curves.Count+" asset="+asset);
  }
  void UpdateParallelPlacement(){
   applyMode=ApplyMode.None;var system=World.GetExistingSystemManaged<StyleSystem>();
   if(parallelStage==1){
    if(UnityEngine.InputSystem.Mouse.current?.rightButton.wasPressedThisFrame==true){CancelParallelPlacement();system.ParallelStatus="RSIK.Parallel.Pick";return;}
    using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Temp>(),ComponentType.ReadOnly<Edge>(),ComponentType.ReadOnly<Game.Tools.EditorContainer>()))using(var entities=q.ToEntityArray(Allocator.Temp)){
     parallelPlaced.Clear();foreach(var e in entities){var temp=EntityManager.GetComponentData<Temp>(e);if(EntityManager.GetComponentData<Game.Tools.EditorContainer>(e).m_Prefab==parallelLane&&temp.m_Original==Entity.Null&&(temp.m_Flags&TempFlags.Create)!=0&&!EntityManager.HasComponent<Owner>(e)&&!EntityManager.HasComponent<Deleted>(e))parallelPlaced.Add(e);}
    }
    if(parallelPlaced.Count>=parallelExpected){
     if(!GetAllowApply()){CancelParallelPlacement();system.ParallelStatus="RSIK.Parallel.Blocked";TestTrace.Event("PARALLEL_REJECT","native placement validation");return;}
     foreach(var e in parallelPlaced){var buffer=EntityManager.AddBuffer<ParallelLaneMember>(e);foreach(var member in parallelPlaced)buffer.Add(new ParallelLaneMember{Value=member});}
     applyMode=ApplyMode.Apply;ClearParallelDefinitions();parallelStage=2;return;
    }
   }else if(parallelStage==2){
    bool complete=parallelPlaced.Count>0;foreach(var e in parallelPlaced)if(!EntityManager.Exists(e)||EntityManager.HasComponent<Temp>(e)||EntityManager.HasComponent<Deleted>(e))complete=false;
    if(complete){
     system.PlayStyleSound(StyleSound.Build);parallelPickUntil=0;TestTrace.Event("PARALLEL_APPLIED","standalone edges="+parallelPlaced.Count);parallelStage=0;parallelPlaced.Clear();system.ParallelStatus="RSIK.Parallel.Created";return;}
   }
   if(parallelDeleting&&parallelStage==3){
    var found=new HashSet<Entity>();
    using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Temp>(),ComponentType.ReadOnly<Edge>()))using(var entities=q.ToEntityArray(Allocator.Temp))foreach(var e in entities){var t=EntityManager.GetComponentData<Temp>(e);if((t.m_Flags&TempFlags.Delete)!=0&&parallelPlaced.Contains(t.m_Original))found.Add(t.m_Original);}
    if(found.Count==parallelPlaced.Count){if(!GetAllowApply()){CancelParallelPlacement();system.ParallelStatus="RSIK.Parallel.Blocked";return;}applyMode=ApplyMode.Apply;ClearParallelDefinitions();parallelStage=4;return;}
   }else if(parallelDeleting&&parallelStage==4){
    bool complete=true;foreach(var e in parallelPlaced)if(EntityManager.Exists(e)&&!EntityManager.HasComponent<Deleted>(e))complete=false;
    if(complete){system.PlayStyleSound(StyleSound.Remove);parallelPickUntil=0;TestTrace.Event("PARALLEL_REMOVED","edges="+parallelPlaced.Count);parallelStage=0;parallelPlaced.Clear();system.ParallelStatus="RSIK.Parallel.Pick";return;}
   }
   if(UnityEngine.Time.realtimeSinceStartup>parallelDeadline){CancelParallelPlacement();system.ParallelStatus="RSIK.Parallel.Unavailable";TestTrace.Event("PARALLEL_TIMEOUT","no automatic retry");}
  }
 }
}
