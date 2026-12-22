using Game.Tools;
using System.Collections.Generic;
using System.Globalization;
using Colossal.Mathematics;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  // Work out each extension once, using the same authored anchors and surface
  // fitting as a normal stroke. No additional network query while dragging.
  internal List<ParallelTrim.Part> TrimExtension(Entity owner,Bezier4x3 outward,ParallelAnchor anchor,List<Entity> selected){
   var result=new List<ParallelTrim.Part>();
   if(ParallelDrawn||owner==Entity.Null)return result;
   if(EntityManager.HasComponent<Node>(owner)){
    if(NeighbourAt(owner,Entity.Null,out _)!=2)return result;
    var links=EntityManager.GetBuffer<ConnectedEdge>(owner,true);
    foreach(var link in links){
     var arm=link.m_Edge;
     if(!IsRoad(arm)||selected.Contains(arm))continue;
     var candidate=FitTrimExtension(arm,owner,outward,anchor);
     if(candidate.Count==0)continue;
     if(result.Count>0){result.Clear();return result;}
     result=candidate;
    }
    return result;
   }
   if(!IsRoad(owner)||!EntityManager.HasComponent<EdgeGeometry>(owner))return result;
   var shape=EntityManager.GetComponentData<EdgeGeometry>(owner);
   var edge=EntityManager.GetComponentData<Edge>(owner);
   bool start=EndSectionDistance(shape,true,outward.d)<EndSectionDistance(shape,false,outward.d);
   var node=start?edge.m_Start:edge.m_End;
   int degree=NeighbourAt(node,owner,out var next);
   if(degree==1){
    var tangent=Geometry.Tangent(outward,1);
    if(math.abs(tangent.y)<.5f)result.Add(new ParallelTrim.Part(Geometry.Line(outward.d,outward.d+8*tangent),owner));
    return result;
   }
   return degree==2&&next!=Entity.Null&&!selected.Contains(next)?FitTrimExtension(next,node,outward,anchor):result;
  }
  List<ParallelTrim.Part> FitTrimExtension(Entity next,Entity node,Bezier4x3 outward,ParallelAnchor anchor){
   var result=new List<ParallelTrim.Part>();
   if(InvisibleStyleEdge(next)||!EntityManager.HasComponent<EdgeGeometry>(next))return result;
   var candidates=CacheParallelPaths(next);
   float best=float.PositiveInfinity;ParallelPath chosen=null;
   foreach(var path in candidates){
    if(!ParallelAnchorMatches(anchor,path.Anchor)||path.Curves.Count==0)continue;
    float error=math.min(ParallelHoverGeometry.DragJoinError(outward,DragCurve(path.Curves[0])),
                         ParallelHoverGeometry.DragJoinError(outward,Geometry.Reverse(DragCurve(path.Curves[path.Curves.Count-1]))));
    if(error<best){best=error;chosen=path;}
   }
   if(chosen==null)return result;
   var pieces=ParallelPlacementCurves(next,chosen);
   if(pieces.Count==0)return result;
   var forward=pieces[0];var reverse=Geometry.Reverse(pieces[pieces.Count-1]);
   bool flip=ParallelHoverGeometry.DragJoinError(outward,reverse)<ParallelHoverGeometry.DragJoinError(outward,forward);
   var from=flip?reverse:forward;
   if(!math.isfinite(ParallelHoverGeometry.DragJoinError(outward,from)))return result;
   if(math.distancesq(outward.d,from.a)>.0025f)result.Add(new ParallelTrim.Part(ParallelHoverGeometry.Join(outward,from),node));
   for(int i=0;i<pieces.Count;i++)result.Add(new ParallelTrim.Part(flip?Geometry.Reverse(pieces[pieces.Count-1-i]):pieces[i],next));
   foreach(var item in result)if(!ParallelSafety.Course(item.Curve)){result.Clear();break;}
   return result;
  }
 }

 public partial class EdgeStyleTool {
  ParallelTrim trim;
  bool trimModifier,trimConfirm;
  int trimHandle,trimToken;
  Entity trimAsset;
  Vector2 trimMouse;
  internal string ParallelTrimUI {get;private set;}="";
  readonly Dictionary<Entity,EdgeGeometry> trimEdges=new Dictionary<Entity,EdgeGeometry>();
  readonly Dictionary<Entity,Node> trimNodes=new Dictionary<Entity,Node>();
  readonly float[] trimScreen=new float[9],trimPublished=new float[9];
  internal void ConfirmTrim(int token){
   if(trim!=null&&trimToken==token&&trimHandle==0)trimConfirm=true;
  }
  void ClearTrim(){
   editingGroup=null;trim=null;trimAsset=Entity.Null;trimHandle=0;trimConfirm=false;
   trimEdges.Clear();trimNodes.Clear();ParallelTrimUI="";
  }
  static bool TrimKey(){
   var keys=Keyboard.current;
   return keys!=null&&(keys.leftCtrlKey.isPressed||keys.rightCtrlKey.isPressed);
  }
  void StartTrim(StyleSystem system){
   if(parallelStroke.Count==0){CancelParallelStroke();return;}
   var head=editingGroup!=null?system.ResumeWall(parallelStrokeRoads[0],Geometry.Reverse(parallelStroke[0]),parallelStrokeRoads):system.TrimExtension(parallelStrokeRoads[0],Geometry.Reverse(parallelStroke[0]),dragGuide.Anchor,parallelStrokeRoads);
   int last=parallelStroke.Count-1;
   var tail=editingGroup!=null?system.ResumeWall(parallelStrokeRoads[last],parallelStroke[last],parallelStrokeRoads):system.TrimExtension(parallelStrokeRoads[last],parallelStroke[last],dragGuide.Anchor,parallelStrokeRoads);
   if(head.Count>0&&tail.Count>0&&head[head.Count-1].Road==tail[tail.Count-1].Road&&
      !parallelStrokeRoads.Contains(head[head.Count-1].Road))tail.Clear();
   var plan=new ParallelTrim();
   bool valid=plan.Init(head,parallelStroke,parallelStrokeRoads,tail);
   trimAsset=parallelDragAsset;
   void Observe(Entity e){
    if(e==Entity.Null)return;
    if(EntityManager.HasComponent<EdgeGeometry>(e))trimEdges[e]=EntityManager.GetComponentData<EdgeGeometry>(e);
    if(EntityManager.HasComponent<Node>(e))trimNodes[e]=EntityManager.GetComponentData<Node>(e);
   }
   foreach(var e in parallelStrokeRoads)Observe(e);
   foreach(var item in head)Observe(item.Road);
   foreach(var item in tail)Observe(item.Road);
   CancelParallelStroke();system.ResetParallelHover();
   if(!valid){ClearTrim();system.ParallelStatus="RSIK.Parallel.Blocked";return;}
   trim=plan;trimToken=trimToken==int.MaxValue?1:trimToken+1;
   system.PlayStyleSound(StyleSound.Point);
   TestTrace.Event("PARALLEL_TRIM_BEGIN","pieces="+trim.Curves.Count+" step="+trim.Step+" samples="+trim.Samples);
  }
  bool TrimValid(StyleSystem system){
   if((editingGroup==null?trimAsset!=system.ParallelPrefab():!GroupCurrent(editingGroup))||!system.Live(trimAsset)||system.ParallelConnect)return false;
   foreach(var pair in trimEdges)if(!system.Live(pair.Key)||!EntityManager.HasComponent<EdgeGeometry>(pair.Key)||
      !pair.Value.Equals(EntityManager.GetComponentData<EdgeGeometry>(pair.Key)))return false;
   foreach(var pair in trimNodes)if(!system.Live(pair.Key)||!EntityManager.HasComponent<Node>(pair.Key)||
      !pair.Value.Equals(EntityManager.GetComponentData<Node>(pair.Key)))return false;
   return true;
  }
  // Screen coordinates share the active camera with the pointer ray. The
  // JS layer draws constant-size handles, with only the check button interactive.
  Vector2 TrimProject(Camera camera,float3 p,float3 tangent,int index){
   Vector3 a=camera.WorldToScreenPoint((Vector3)p);
   Vector3 b=camera.WorldToScreenPoint((Vector3)(p+tangent));
   float x=a.z<=camera.nearClipPlane?-10:a.x/camera.pixelWidth;
   float y=1-a.y/camera.pixelHeight;
   trimScreen[index]=math.round(x*10000)*.0001f;
   trimScreen[index+1]=math.round(y*10000)*.0001f;
   trimScreen[index+2]=math.round(math.degrees(math.atan2(a.y-b.y,b.x-a.x)));
   return new Vector2(x*camera.pixelWidth,a.y);
  }
  void PublishTrim(Camera camera){
   TrimProject(camera,trim.First,Geometry.Tangent(trim.Curves[0],0),0);
   TrimProject(camera,trim.Last,Geometry.Tangent(trim.Curves[trim.Curves.Count-1],1),3);
   TrimProject(camera,trim.Middle,trim.Along,6);
   bool dirty=ParallelTrimUI.Length==0;
   for(int i=0;i<9;i++){
    if(!math.isfinite(trimScreen[i])){ParallelTrimUI="";return;}
    dirty|=trimScreen[i]!=trimPublished[i];
   }
   if(!dirty)return;
   System.Array.Copy(trimScreen,trimPublished,9);
   ParallelTrimUI=string.Format(CultureInfo.InvariantCulture,"[{0},{1:F4},{2:F4},{3},{4:F4},{5:F4},{6},{7:F4},{8:F4},{9}]",
    trimToken,trimScreen[0],trimScreen[1],trimScreen[2],trimScreen[3],trimScreen[4],trimScreen[5],trimScreen[6],trimScreen[7],trimScreen[8]);
  }
  void UpdateTrim(StyleSystem system){
   applyMode=ApplyMode.None;
   if(system==null||!IsParallelLaneMode){ClearTrim();return;}
   var mouse=Mouse.current;var keys=Keyboard.current;var input=Game.Input.InputManager.instance;
   bool focused=Application.isFocused&&!input.hasInputFieldFocus&&!input.overlayActive&&!system.MenuSearchFocused;
   if(!focused){trimHandle=0;trimConfirm=false;}
   if(focused&&(keys?.escapeKey.wasPressedThisFrame==true||mouse?.rightButton.wasPressedThisFrame==true)){
    ClearTrim();system.ParallelStatus="RSIK.Parallel.Pick";system.PlayStyleSound(StyleSound.Cancel);return;
   }
   if(focused&&trimHandle==0&&(trimConfirm||keys?.enterKey.wasPressedThisFrame==true||keys?.numpadEnterKey.wasPressedThisFrame==true)){
    if(!TrimValid(system)){ClearTrim();system.ParallelStatus="RSIK.Parallel.Blocked";return;}
    var plan=trim;var asset=trimAsset;var existing=editingGroup;ClearTrim();
    if(existing!=null&&plan.Start==plan.OriginalStart&&plan.End==plan.OriginalEnd){system.ParallelStatus="RSIK.Parallel.Pick";return;}
    TestTrace.Event("PARALLEL_TRIM_CONFIRM","curves="+plan.Curves.Count+" length="+(plan.End-plan.Start));
    PlaceStroke(system,plan.Curves,asset,plan.Roads,existing);return;
   }
   var camera=World.GetExistingSystemManaged<Game.Rendering.CameraUpdateSystem>()?.activeCamera;
   if(camera==null||camera.pixelHeight<1||camera.pixelWidth<1){ParallelTrimUI="";trimHandle=0;return;}
   parallelCamera=camera;
   if(focused&&mouse!=null){
    var cursor=mouse.position.ReadValue();
    if(trimHandle==0&&input.controlOverWorld&&mouse.leftButton.wasPressedThisFrame){
     var a=TrimProject(camera,trim.First,Geometry.Tangent(trim.Curves[0],0),0);
     var b=TrimProject(camera,trim.Last,Geometry.Tangent(trim.Curves[trim.Curves.Count-1],1),3);
     float x=(cursor-a).sqrMagnitude,y=(cursor-b).sqrMagnitude;
     float radius=math.clamp(camera.pixelHeight/60f,14,36);
     if(math.min(x,y)<=radius*radius){trimHandle=x<=y?1:2;trimMouse=cursor;}
    }
    if(trimHandle!=0){
     if((mouse.leftButton.isPressed||mouse.leftButton.wasReleasedThisFrame)&&input.controlOverWorld&&(trimMouse-cursor).sqrMagnitude>=.25f){
      var ray=ToolRaycastSystem.CalculateRaycastLine(camera);
      bool first=trimHandle==1;
      trim.Move(first,trim.Pick(ray.a,ray.b-ray.a,first?trim.Start:trim.End));
      trimMouse=cursor;
     }
     if(!mouse.leftButton.isPressed)trimHandle=0;
    }
   }
   PublishTrim(camera);
   var render=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();
   var draw=render.GetBuffer(out var writer);writer.Complete();
   float width=math.clamp(ParallelPixelScale(trim.Middle)*3f,.08f,1f);
   if(editingGroup==null&&system.ParallelBoth)system.ShowPair(trim.Curves,trim.Roads,Entity.Null,draw,ParallelPixelScale(trim.Middle));
   foreach(var c in trim.Curves)draw.DrawCurve(new Color(.16f,.83f,1f,.95f),RenderReusePolicy.Raise(c,.03f),width,new float2(0));
   render.AddBufferWriter(default);
  }
 }
}
