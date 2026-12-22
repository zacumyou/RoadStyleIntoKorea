using System.Collections.Generic;
using Colossal.Serialization.Entities;
using Colossal.Mathematics;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Game.Simulation;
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
  internal bool ParallelInputBusy=>ParallelPending||parallelDragging||trim!=null;
  Entity parallelDragAsset;
  ParallelDragGuide dragGuide;
  readonly List<float3> strokeConnections=new List<float3>();
  float3 lastParallelPointer;float lastParallelScale;
  UnityEngine.Vector2 acceptedScreenPoint;
  bool ParallelDragMoved(){
   var mouse=UnityEngine.InputSystem.Mouse.current;
   return !dragGuide.Active||mouse!=null&&(mouse.position.ReadValue()-acceptedScreenPoint).sqrMagnitude>=16f;
  }

  readonly List<Bezier4x3> parallelStroke=new List<Bezier4x3>();
  readonly List<Entity> parallelStrokeRoads=new List<Entity>();
  void CancelParallelStroke(){trimModifier=false;parallelStrokeRoads.Clear();parallelDragging=false;parallelStrokeExtended=false;parallelStroke.Clear();dragGuide=default;strokeConnections.Clear();}
  void ParallelStroke(StyleSystem system,Entity target,List<Bezier4x3> paths,Game.Rendering.OverlayRenderSystem.Buffer draw,float scale,float3 pointer){
   lastParallelPointer=pointer;lastParallelScale=scale;
   var mouse=UnityEngine.InputSystem.Mouse.current;if(mouse==null)return;
   if(mouse.rightButton.wasPressedThisFrame){CancelParallelStroke();return;}
   if(!parallelDragging&&(applyAction.WasPressedThisFrame()||mouse.leftButton.wasPressedThisFrame)&&paths!=null&&system.ParallelPrefab()!=Entity.Null){CancelParallelStroke();parallelDragging=true;trimModifier=TrimKey();parallelDragAsset=system.ParallelPrefab();}
   if(parallelDragging&&mouse.leftButton.isPressed&&paths!=null&&paths.Count>0&&(system.ParallelDrawn||!parallelStrokeRoads.Contains(target))){
    system.PreviewReference(target,out var anchor,out float fraction,out float width,out bool custom);
    bool flipStroke=false,flipPath=false;
    bool accepted=!dragGuide.Active||system.DragAdjacent(dragGuide.Owner,target)&&
     math.isfinite(dragGuide.Order(paths[0],paths[paths.Count-1],fraction,width,system.DragAnchorMatches(dragGuide.Anchor),out flipStroke,out flipPath));
    if(accepted&&system.ParallelDrawn){
     foreach(var c in parallelStroke)foreach(var path in paths)
      if(Geometry.SameCurve(c,path)||Geometry.SameCurve(c,Geometry.Reverse(path)))accepted=false;
    }
    if(accepted){
     var nextStart=flipPath?Geometry.Reverse(paths[paths.Count-1]):paths[0];
     var end=flipStroke?dragGuide.Head:dragGuide.Tail;
     bool bridge=dragGuide.Active&&math.distancesq(end.d,nextStart.a)>.0025f;
     if(parallelStroke.Count+paths.Count+(bridge?1:0)<=64){
      if(flipStroke){
       parallelStroke.Reverse();parallelStrokeRoads.Reverse();
       for(int n=0;n<parallelStroke.Count;n++)parallelStroke[n]=Geometry.Reverse(parallelStroke[n]);
       dragGuide.Fraction=1-dragGuide.Fraction;
      }
      if(!dragGuide.Active){dragGuide.Anchor=anchor;dragGuide.Fraction=fraction;dragGuide.StartWidth=width;dragGuide.Custom=custom;}
      else {
       parallelStrokeExtended=true;
       if(!math.isfinite(dragGuide.Fraction)&&math.isfinite(fraction)){
        dragGuide.Fraction=flipPath?1-fraction:fraction;dragGuide.StartWidth=width;
       }
      }
      if(bridge){parallelStroke.Add(ParallelHoverGeometry.Join(end,nextStart));parallelStrokeRoads.Add(Entity.Null);}
      for(int n=0;n<paths.Count;n++){
       parallelStroke.Add(flipPath?Geometry.Reverse(paths[paths.Count-1-n]):paths[n]);parallelStrokeRoads.Add(target);
      }
      acceptedScreenPoint=mouse.position.ReadValue();
      dragGuide.Owner=target;dragGuide.Tail=parallelStroke[parallelStroke.Count-1];dragGuide.Head=Geometry.Reverse(parallelStroke[0]);
      dragGuide.AllowHead=!parallelStrokeExtended;strokeConnections.AddRange(system.previewConnections);
     }
    }
   }
   if(parallelDragging&&system.ParallelBoth&&parallelStroke.Count>0)system.ShowPair(parallelStroke,parallelStrokeRoads,Entity.Null,draw,scale);
   strokeDots.Draw(draw,parallelStroke,new Color(.15f,.75f,1,.70f),scale);
   if(parallelDragging)ParallelDottedOverlay.DrawSnapEndpoint(draw,strokeConnections,pointer,scale);
   if(parallelDragging&&mouse.leftButton.wasReleasedThisFrame){if(system.ParallelEdit||trimModifier||TrimKey()){StartTrim(system);return;}var curves=new List<Bezier4x3>(parallelStroke);var asset=parallelDragAsset;var roads=new List<Entity>(parallelStrokeRoads);TestTrace.Event("PARALLEL_STROKE_COMMIT","curves="+curves.Count);CancelParallelStroke();PlaceStroke(system,curves,asset,roads);}
  }

  Entity parallelConnectStart;Bezier4x3 parallelConnectCurve;
  readonly List<StyleSystem.ParallelEndpoint> parallelEndpoints=new List<StyleSystem.ParallelEndpoint>();
  int parallelEndpointRevision=-1;float3 parallelEndpointCenter;
  void RefreshParallelEndpoints(StyleSystem system,float3 hit){
   if(parallelEndpointRevision==system.ParallelEndRevision&&math.distancesq(hit,parallelEndpointCenter)<16)return;
   system.CollectParallelEndpoints(hit,parallelEndpoints);
   parallelEndpointRevision=system.ParallelEndRevision;parallelEndpointCenter=hit;
  }
  void DrawParallelEndpoint(Game.Rendering.OverlayRenderSystem.Buffer draw,float3 position,Color color,float size){
   position.y+=.12f;draw.DrawCircle(new Color(.03f,.04f,.05f,.7f),position,size*1.35f);draw.DrawCircle(color,position+new float3(0,.015f,0),size);draw.DrawCircle(new Color(1,1,1,.7f),position+new float3(0,.03f,0),size*.25f);
  }
  void ParallelConnectTool(StyleSystem system,Entity placed,float3 hit,Game.Rendering.OverlayRenderSystem.Buffer draw,float scale,Entity surface){
   if(UnityEngine.InputSystem.Mouse.current?.rightButton.wasPressedThisFrame==true){if(parallelConnectStart!=Entity.Null)system.PlayStyleSound(StyleSound.Cancel);parallelConnectStart=Entity.Null;return;}
   if(!OwnedParallel(parallelConnectStart))parallelConnectStart=Entity.Null;
   else {
    var live=EntityManager.GetComponentData<Curve>(parallelConnectStart).m_Bezier;
    if(!Geometry.SameCurve(live,parallelConnectCurve)&&!Geometry.SameCurve(Geometry.Reverse(live),parallelConnectCurve))parallelConnectStart=Entity.Null;
   }
   if(!validParallelRay)CacheParallelMeshBounds();
   RefreshParallelEndpoints(system,hit);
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
   if(candidate==Entity.Null&&parallelConnectStart!=Entity.Null&&surface!=Entity.Null){
    var pointOnRoad=hit;var start=parallelConnectCurve.d;var delta=pointOnRoad-start;float length=math.length(delta);
    if(length<.05f||length>32f||!math.all(math.isfinite(delta)))return;
    var free=math.dot(Geometry.Tangent(parallelConnectCurve,1),delta)<=0
      ?Geometry.Line(start,pointOnRoad):ParallelHoverGeometry.Join(parallelConnectCurve,Geometry.Line(pointOnRoad,pointOnRoad+delta));
    if(!ParallelSafety.Course(free))return;
    DrawParallelEndpoint(draw,pointOnRoad,new Color(.15f,.85f,1,1),.6f);
    connectDots.DrawOne(draw,free,new Color(.15f,.75f,1,.70f),scale);
    if(applyAction.WasPressedThisFrame()){
     var asset=EntityManager.GetComponentData<Game.Tools.EditorContainer>(parallelConnectStart).m_Prefab;
     parallelConnectStart=Entity.Null;BeginParallelPlacement(new List<Bezier4x3>{free},asset,new List<Entity>{surface});
    }
    return;
   }
   placed=candidate;if(placed==Entity.Null)return;
   var curve=EntityManager.GetComponentData<Curve>(placed).m_Bezier;
   DrawParallelEndpoint(draw,nearStart?curve.a:curve.d,new Color(.15f,.65f,1,1),.85f);
   if(parallelConnectStart==Entity.Null){if(applyAction.WasPressedThisFrame()){parallelConnectStart=placed;parallelConnectCurve=nearStart?Geometry.Reverse(curve):curve;system.PlayStyleSound(StyleSound.Point);}return;}
   if(placed==parallelConnectStart)return;
   if(EntityManager.GetComponentData<Game.Tools.EditorContainer>(placed).m_Prefab!=EntityManager.GetComponentData<Game.Tools.EditorContainer>(parallelConnectStart).m_Prefab)return;
   var second=nearStart?curve:Geometry.Reverse(curve);float gap=math.distance(parallelConnectCurve.d,second.a);if(gap<.05f||gap>32)return;
   var bridge=ParallelHoverGeometry.Join(parallelConnectCurve,second);connectDots.DrawOne(draw,bridge,new Color(.15f,.75f,1,.70f),scale);
   if(applyAction.WasPressedThisFrame()){var asset=EntityManager.GetComponentData<Game.Tools.EditorContainer>(placed).m_Prefab;parallelConnectStart=Entity.Null;BeginParallelPlacement(new List<Bezier4x3>{bridge},asset);}
  }
  bool OwnedParallel(Entity e)=>e!=Entity.Null&&EntityManager.Exists(e)&&EntityManager.HasBuffer<ParallelLaneMember>(e)&&EntityManager.HasComponent<Curve>(e)&&EntityManager.HasComponent<Edge>(e)&&EntityManager.HasComponent<Game.Tools.EditorContainer>(e)&&!EntityManager.HasComponent<Owner>(e)&&!EntityManager.HasComponent<Temp>(e)&&!EntityManager.HasComponent<Deleted>(e);
  Entity ParallelHit(Entity hit,Entity owner){if(OwnedParallel(hit))return hit;if(OwnedParallel(owner))return owner;if(EntityManager.Exists(hit)&&EntityManager.HasComponent<Owner>(hit)){var e=EntityManager.GetComponentData<Owner>(hit).m_Owner;if(OwnedParallel(e))return e;}return Entity.Null;}
  bool Links(Entity e,Entity other){
   var group=EntityManager.GetBuffer<ParallelLaneMember>(e,true);
   if(group.Length>64)return false;
   foreach(var member in group)if(member.Value==other)return true;
   return false;
  }
  bool ValidMember(Entity e,Entity target,Entity asset){
   if(!OwnedParallel(e)||!EntityManager.Exists(asset)||!EntityManager.HasComponent<NetLaneGeometryData>(asset)||EntityManager.HasComponent<Deleted>(asset)||!ParallelSafety.Group(Links(e,e),Links(e,target),
      EntityManager.GetComponentData<Game.Tools.EditorContainer>(e).m_Prefab==asset,EntityManager.GetBuffer<ParallelLaneMember>(e,true).Length))return false;
   var edge=EntityManager.GetComponentData<Edge>(e);
   return edge.m_Start!=edge.m_End&&StableNode(edge.m_Start)&&StableNode(edge.m_End)&&ParallelSafety.Course(EntityManager.GetComponentData<Curve>(e).m_Bezier);
  }
  bool StableNode(Entity e)=>EntityManager.Exists(e)&&EntityManager.HasComponent<Node>(e)&&!EntityManager.HasComponent<Temp>(e)&&!EntityManager.HasComponent<Deleted>(e);
  bool StandalonePreview(Entity e)=>!EntityManager.HasComponent<Owner>(e)&&!EntityManager.HasComponent<Deleted>(e)&&!EntityManager.HasComponent<EdgeGeometry>(e);
  bool HasPriorPreview(){
   using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Temp>(),ComponentType.ReadOnly<Edge>(),ComponentType.ReadOnly<Game.Tools.EditorContainer>()))
   using(var entities=q.ToEntityArray(Allocator.Temp))foreach(var e in entities)if(StandalonePreview(e))return true;
   return false;
  }
  void RejectParallel(string reason){
   TestTrace.Event("PARALLEL_REJECT","stage="+parallelStage+" "+reason);
   CancelParallelPlacement();
   World.GetExistingSystemManaged<StyleSystem>().ParallelStatus="RSIK.Parallel.Blocked";
  }
  readonly List<Entity> priorSources=new List<Entity>();
  Entity removalRoot;
  void QueueOldCourses(EntityCommandBuffer commands,List<Entity> old){
   priorSources.Clear();
   foreach(var original in old){
    if(EntityManager.HasComponent<ParallelSourceRoad>(original))priorSources.Add(EntityManager.GetComponentData<ParallelSourceRoad>(original).Road);
    var edge=EntityManager.GetComponentData<Edge>(original);var curve=EntityManager.GetComponentData<Curve>(original).m_Bezier;
    var e=commands.CreateEntity();commands.AddComponent(e,new ParallelLaneDefinition());commands.AddComponent(e,new Updated());
    commands.AddComponent(e,new CreationDefinition{m_Original=original,m_SubPrefab=EntityManager.GetComponentData<Game.Tools.EditorContainer>(original).m_Prefab,m_Flags=CreationFlags.Delete});
    commands.AddComponent(e,new NetCourse{m_Curve=curve,m_Length=Colossal.Mathematics.MathUtils.Length(curve),m_FixedIndex=-1,
     m_StartPosition=new CoursePos{m_Entity=edge.m_Start,m_Position=curve.a,m_Rotation=NetUtils.GetNodeRotation(Geometry.Tangent(curve,0)),m_CourseDelta=0},
     m_EndPosition=new CoursePos{m_Entity=edge.m_End,m_Position=curve.d,m_Rotation=NetUtils.GetNodeRotation(Geometry.Tangent(curve,1)),m_CourseDelta=1}});
   }
  }
  void BeginParallelRemoval(Entity target){
   if(ParallelPending||!OwnedParallel(target))return;
   removalRoot=target;parallelLane=EntityManager.GetComponentData<Game.Tools.EditorContainer>(target).m_Prefab;
   if(HasPriorPreview()||!ValidMember(target,target,parallelLane)){RejectParallel("invalid removal or busy preview "+target);return;}
   parallelPlaced.Clear();parallelRequested=new List<Bezier4x3>();
   foreach(var member in EntityManager.GetBuffer<ParallelLaneMember>(target,true)){
    var value=member.Value;
    if(!OwnedParallel(value)||parallelPlaced.Contains(value))continue;
    if(!ValidMember(value,target,parallelLane)){RejectParallel("group changed "+value);return;}
    parallelPlaced.Add(value);parallelRequested.Add(EntityManager.GetComponentData<Curve>(value).m_Bezier);
   }
   var commands=World.GetOrCreateSystemManaged<ToolOutputBarrier>().CreateCommandBuffer();
   QueueOldCourses(commands,parallelPlaced);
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
  void CancelParallelPlacement(){ClearTrim();parallelEndpointRevision=-1;parallelEndpoints.Clear();parallelConnectStart=Entity.Null;CancelParallelStroke();if(ParallelSafety.CanClear(parallelStage)){ClearParallelDefinitions();applyMode=ApplyMode.Clear;}
   replacingGroup=null;splitPair=0;parallelStage=0;parallelPlaced.Clear();parallelRequested=null;parallelRequestedRoads=null;}
  List<Bezier4x3> parallelRequested;
  List<Entity> parallelRequestedRoads;
  void BeginParallelPlacement(List<Bezier4x3> curves,Entity asset,List<Entity> roads=null,InstalledTrim existing=null,int split=0){
   if(ParallelPending||curves==null||curves.Count==0||curves.Count>64||asset==Entity.Null)return;
   var system=World.GetExistingSystemManaged<StyleSystem>();
   if(!system.Live(asset)||!EntityManager.HasComponent<NetLaneGeometryData>(asset)||roads!=null&&roads.Count!=curves.Count||HasPriorPreview()){
    RejectParallel("asset unavailable or busy preview "+asset);return;
   }
   for(int i=0;i<curves.Count;i++){
    if(!ParallelSafety.Course(curves[i])||roads!=null&&roads[i]!=Entity.Null&&!system.Live(roads[i])){RejectParallel("invalid course/source "+i);return;}
   }
   if(!GetContainers(GetContainerQuery(),out var container,out _)||container==Entity.Null){system.ParallelStatus="RSIK.Parallel.Unavailable";return;}
   var heights=World.GetOrCreateSystemManaged<TerrainSystem>().GetHeightData(false);
   float ElevationAt(float3 p){
    float ground=TerrainUtils.SampleHeight(ref heights,p);
    return math.isfinite(ground)?ParallelHoverGeometry.CourseElevation(p.y,ground):float.NaN;
   }
   var levels=new float3[curves.Count];
   for(int i=0;i<curves.Count;i++){
    var c=curves[i];levels[i]=new float3(ElevationAt(c.a),ElevationAt(Geometry.Position(c,.5f)),ElevationAt(c.d));
    if(!math.all(math.isfinite(levels[i]))){RejectParallel("terrain sample "+i);return;}
   }
   parallelRequested=curves;parallelRequestedRoads=roads;
   var commands=World.GetOrCreateSystemManaged<ToolOutputBarrier>().CreateCommandBuffer();
   replacingGroup=existing;splitPair=split;
   if(existing!=null)QueueOldCourses(commands,existing.Members);
   int courseIndex=0;
   foreach(var curve in curves){
    var level=levels[courseIndex];float start=level.x,middle=level.y,end=level.z;
    TestTrace.Event("PARALLEL_COURSE","i="+courseIndex+" road="+(roads==null?Entity.Null:roads[courseIndex])+
     " asset="+asset+" worldY="+curve.y.abcd+" relative="+new float3(start,middle,end));
    courseIndex++;
    var e=commands.CreateEntity();commands.AddComponent(e,new ParallelLaneDefinition());commands.AddComponent(e,new Updated());
    commands.AddComponent(e,new CreationDefinition{m_Prefab=container,m_SubPrefab=asset,m_Flags=CreationFlags.SubElevation,m_RandomSeed=1});
    commands.AddComponent(e,new NetCourse{m_Curve=curve,m_Elevation=middle,m_Length=Colossal.Mathematics.MathUtils.Length(curve),m_FixedIndex=-1,
     m_StartPosition=new CoursePos{m_Position=curve.a,m_Elevation=start,m_Rotation=NetUtils.GetNodeRotation(Geometry.Tangent(curve,0)),m_CourseDelta=0,m_ParentMesh=-1,m_Flags=CoursePosFlags.IsFirst},
     m_EndPosition=new CoursePos{m_Position=curve.d,m_Elevation=end,m_Rotation=NetUtils.GetNodeRotation(Geometry.Tangent(curve,1)),m_CourseDelta=1,m_ParentMesh=-1,m_Flags=CoursePosFlags.IsLast}});
   }
   // No owner, original, endpoint entity, or connection is copied from the road.
   parallelDeleting=false;parallelLane=asset;parallelExpected=curves.Count;parallelDeadline=UnityEngine.Time.realtimeSinceStartup+8;parallelStage=1;parallelPlaced.Clear();applyMode=ApplyMode.Clear;
   system.ParallelStatus="RSIK.Parallel.Building";TestTrace.Event("PARALLEL_BEGIN","curves="+curves.Count+" asset="+asset);
  }
  void UpdateParallelPlacement(){
   applyMode=ApplyMode.None;var system=World.GetExistingSystemManaged<StyleSystem>();
   if(parallelStage==1){
    if(!system.Live(parallelLane)||!EntityManager.HasComponent<NetLaneGeometryData>(parallelLane)){RejectParallel("prefab retired");return;}
    if(parallelRequestedRoads!=null)foreach(var road in parallelRequestedRoads)if(road!=Entity.Null&&!system.Live(road)){RejectParallel("source retired "+road);return;}
    if(UnityEngine.InputSystem.Mouse.current?.rightButton.wasPressedThisFrame==true){CancelParallelPlacement();system.ParallelStatus="RSIK.Parallel.Pick";return;}
    using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Temp>(),ComponentType.ReadOnly<Edge>()))using(var entities=q.ToEntityArray(Allocator.Temp)){
     parallelPlaced.Clear();
     var removing=new HashSet<Entity>();
     if(replacingGroup!=null&&!GroupCurrent(replacingGroup)){RejectParallel("original changed during trim");return;}
     foreach(var e in entities){
      var temp=EntityManager.GetComponentData<Temp>(e);
      if(replacingGroup!=null&&replacingGroup.Members.Contains(temp.m_Original)){
       if(!ParallelSafety.Remove(temp.m_Flags)||!removing.Add(temp.m_Original)){RejectParallel("conflicting edit");return;}
       continue;
      }
      if(!EntityManager.HasComponent<Game.Tools.EditorContainer>(e)||!StandalonePreview(e))continue;
      if(EntityManager.GetComponentData<Game.Tools.EditorContainer>(e).m_Prefab!=parallelLane||
         !ParallelSafety.Fresh(temp.m_Flags,temp.m_Original!=Entity.Null,EntityManager.HasBuffer<ParallelLaneMember>(e)||EntityManager.HasComponent<ParallelSourceRoad>(e))){
       RejectParallel("mixed preview "+e+" flags="+temp.m_Flags);return;
      }
      parallelPlaced.Add(e);
     }
     if(replacingGroup!=null&&removing.Count!=replacingGroup.Members.Count){
      if(UnityEngine.Time.realtimeSinceStartup>parallelDeadline)RejectParallel("edit preview incomplete");
      return;
     }
    }
    if(parallelPlaced.Count>parallelExpected){RejectParallel("extra previews");return;}
    if(parallelPlaced.Count==parallelExpected){
     if(!GetAllowApply()){CancelParallelPlacement();system.ParallelStatus="RSIK.Parallel.Blocked";TestTrace.Event("PARALLEL_REJECT","native placement validation");return;}
     // A native preview must still describe the requested world-space curves before applying the group.
     var claimed=new bool[parallelExpected];var sources=new int[parallelPlaced.Count];
     for(int i=0;i<parallelPlaced.Count;i++){
      var entity=parallelPlaced[i];int match=-1;
      if(EntityManager.HasComponent<Curve>(entity)){
       var actual=EntityManager.GetComponentData<Curve>(entity).m_Bezier;
       for(int k=0;k<parallelExpected;k++)if(!claimed[k]&&ParallelHoverGeometry.MatchesCourse(actual,parallelRequested[k])){match=k;break;}
      }
      if(match<0){TestTrace.Event("PARALLEL_REJECT","native curve differs from preview edge="+entity+" asset="+parallelLane);CancelParallelPlacement();system.ParallelStatus="RSIK.Parallel.Blocked";return;}
      claimed[match]=true;sources[i]=match;
      TestTrace.Event("PARALLEL_TEMP","i="+match+" edge="+entity+" worldY="+EntityManager.GetComponentData<Curve>(entity).m_Bezier.y.abcd);
     }
     if(parallelRequestedRoads!=null)for(int i=0;i<parallelPlaced.Count;i++){
      var road=parallelRequestedRoads[sources[i]];
      if(road!=Entity.Null&&system.IsRoad(road))EntityManager.AddComponentData(parallelPlaced[i],new ParallelSourceRoad{Road=road});
     }
     // Each side remains independently editable. Keep the original stroke order.
     var ordered=new Entity[parallelExpected];
     for(int i=0;i<parallelPlaced.Count;i++)ordered[sources[i]]=parallelPlaced[i];
     for(int i=0;i<ordered.Length;i++){
      var buffer=EntityManager.AddBuffer<ParallelLaneMember>(ordered[i]);
      for(int j=0;j<ordered.Length;j++)if((i<splitPair)==(j<splitPair))buffer.Add(new ParallelLaneMember{Value=ordered[j]});
     }
     applyMode=ApplyMode.Apply;ClearParallelDefinitions();parallelStage=2;return;
    }
   }else if(parallelStage==2){
    bool complete=parallelPlaced.Count>0;foreach(var e in parallelPlaced)if(!EntityManager.Exists(e)||EntityManager.HasComponent<Temp>(e)||EntityManager.HasComponent<Deleted>(e))complete=false;
    if(replacingGroup!=null)foreach(var old in replacingGroup.Members)if(EntityManager.Exists(old)&&!EntityManager.HasComponent<Deleted>(old))complete=false;
    if(complete){
     system.InvalidateChevronWalls();
     replacingGroup=null;splitPair=0;
     system.PlayStyleSound(StyleSound.Build);parallelPickUntil=0;TestTrace.Event("PARALLEL_APPLIED","standalone edges="+parallelPlaced.Count);parallelStage=0;parallelPlaced.Clear();system.ParallelStatus="RSIK.Parallel.Created";return;}
   }
   if(parallelDeleting&&parallelStage==3){
    for(int i=0;i<parallelPlaced.Count;i++){
     var e=parallelPlaced[i];
     if(!ValidMember(e,removalRoot,parallelLane)||!Links(removalRoot,e)||!Geometry.SameCurve(EntityManager.GetComponentData<Curve>(e).m_Bezier,parallelRequested[i])){
      RejectParallel("removal target changed "+e);return;
     }
    }
    var found=new HashSet<Entity>();
    using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Temp>(),ComponentType.ReadOnly<Edge>()))using(var entities=q.ToEntityArray(Allocator.Temp))foreach(var e in entities){var t=EntityManager.GetComponentData<Temp>(e);if(parallelPlaced.Contains(t.m_Original)){
     if(!ParallelSafety.Remove(t.m_Flags)||!found.Add(t.m_Original)){RejectParallel("conflicting removal "+e);return;}
    }else if(EntityManager.HasComponent<Game.Tools.EditorContainer>(e)&&StandalonePreview(e)){RejectParallel("foreign removal "+e);return;}}
    if(found.Count==parallelPlaced.Count){if(!GetAllowApply()){CancelParallelPlacement();system.ParallelStatus="RSIK.Parallel.Blocked";return;}applyMode=ApplyMode.Apply;ClearParallelDefinitions();parallelStage=4;return;}
   }else if(parallelDeleting&&parallelStage==4){
    bool complete=true;foreach(var e in parallelPlaced)if(EntityManager.Exists(e)&&!EntityManager.HasComponent<Deleted>(e))complete=false;
    if(complete){system.InvalidateChevronWalls();system.PlayStyleSound(StyleSound.Remove);parallelPickUntil=0;TestTrace.Event("PARALLEL_REMOVED","edges="+parallelPlaced.Count);parallelStage=0;parallelPlaced.Clear();system.ParallelStatus="RSIK.Parallel.Pick";return;}
   }
   if(UnityEngine.Time.realtimeSinceStartup>parallelDeadline){CancelParallelPlacement();system.ParallelStatus="RSIK.Parallel.Unavailable";TestTrace.Event("PARALLEL_TIMEOUT","no automatic retry");}
  }
 }
}
