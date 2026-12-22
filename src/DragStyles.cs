using System.Collections.Generic;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
namespace RoadStyleIntoKorea {
 public partial class EdgeStyleTool {
  readonly HashSet<Entity> dragRoads=new HashSet<Entity>();bool dragging;Entity dragLastRoad;
  readonly DragNodeSelection dragNodes=new DragNodeSelection();
  bool DragMode=>IsLocalStylesMode||IsApproachMode||IsDiagnosticMode;
  void CancelStyleDrag(){CancelSolidDividerStroke();dragging=false;dragRoads.Clear();dragNodes.Clear();dragLastRoad=Entity.Null;}
  bool UpdateStyleDrag(StyleSystem system){
   if(!DragMode){CancelStyleDrag();return false;}
   var input=Game.Input.InputManager.instance;var mouse=UnityEngine.InputSystem.Mouse.current;
   if(!Application.isFocused||input.hasInputFieldFocus||mouse==null){CancelStyleDrag();return true;}
   if(secondaryApplyAction.WasPressedThisFrame()){bool wasDragging=dragging;CancelStyleDrag();if(wasDragging)return true;return false;}
   bool addAll=(prefab as EdgeToolPrefab)?.AddAll==true;
   void SelectRoad(Entity candidate){
    if(dragRoads.Count>=256||(addAll&&!system.StyleRoad(candidate))||!dragRoads.Add(candidate))return;
    if(addAll){var ends=EntityManager.GetComponentData<Edge>(candidate);dragNodes.AddRoad(candidate,ends.m_Start,ends.m_End);}
   }
   if(dragging&&!mouse.leftButton.isPressed){
    if(input.controlOverWorld&&!input.overlayActive)system.QueueDraggedStyles(dragRoads,IsDiagnosticMode?4:IsApproachMode?0:(prefab as EdgeToolPrefab).RemoveAll?2:1,dragNodes);
    CancelStyleDrag();return true;
   }
   if(!input.controlOverWorld||input.overlayActive)return true;
   if(!GetRaycastResult(out Entity owner,out Game.Common.RaycastHit hit)){Hover(Entity.Null);return true;}
   var road=hit.m_HitEntity;if(!system.LocalStyleTarget(road))road=owner;
   if(system.IsRoad(road)&&EntityManager.HasComponent<Curve>(road)){
    if(!dragging&&applyAction.WasPressedThisFrame()){CancelStyleDrag();dragging=true;}
    if(dragging&&road!=dragLastRoad){
     var chain=system.DragRoadChain(dragLastRoad,road);
     int additions=0;foreach(var item in chain)if(!dragRoads.Contains(item))additions++;
     if(dragRoads.Count+additions<=256)foreach(var item in chain)SelectRoad(item);
     SelectRoad(road);dragLastRoad=road;
    }
    Hover(road);
   }else if(system.LocalStyleTarget(road)&&EntityManager.HasBuffer<ConnectedEdge>(road)){
    bool startHere=!dragging&&applyAction.WasPressedThisFrame();
    if(startHere){CancelStyleDrag();dragging=true;}
    if(dragging&&addAll)dragNodes.PointAt(road);
    // Clicking a junction selects its approaches. Crossing it during a segment
    // drag selects the junction itself without pulling in every side street.
    if(!addAll||startHere){
     dragLastRoad=Entity.Null;
     if(dragging)foreach(var c in EntityManager.GetBuffer<ConnectedEdge>(road,true))if(system.IsRoad(c.m_Edge))SelectRoad(c.m_Edge);
    }
    Hover(road);
   }else Hover(Entity.Null);
   if(dragging){
    var render=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();var draw=render.GetBuffer(out var job);job.Complete();
    foreach(var selected in dragRoads)if(system.IsRoad(selected)&&EntityManager.HasComponent<Curve>(selected))draw.DrawCurve(new Color(.1f,.85f,1,.6f),EntityManager.GetComponentData<Curve>(selected).m_Bezier,1.2f);
    if(addAll)foreach(var node in dragNodes.Included)
     if(system.DragStyleNode(node))draw.DrawCircle(new Color(.1f,.85f,1,.8f),EntityManager.GetComponentData<Node>(node).m_Position,2.4f);
    render.AddBufferWriter(default);
   }
   return true;
  }
 }
 public partial class StyleSystem {
  struct DragStyleCommand {internal int Next,Brushes;internal Entity Road;internal int Mode;internal bool SuppressRoadSigns;internal List<Entity> RemovalRoads;internal Entity Node;internal List<Entity> Approaches;internal bool Pointed;}
  readonly WorkQueue<DragStyleCommand> dragStyleCommands=new WorkQueue<DragStyleCommand>();
  internal void QueueDraggedStyles(IEnumerable<Entity> selection,int mode,DragNodeSelection nodes){
   if(mode==4){CaptureNetworks(selection);return;}
   if(!S.Enabled||restoring)return;
   var camera=World.GetExistingSystemManaged<Game.Rendering.CameraUpdateSystem>();
   float3 focus=camera?.activeCameraController!=null?camera.activeCameraController.pivot:float3.zero;
   var sorted=new List<KeyValuePair<Entity,float>>();foreach(var road in selection)if(IsRoad(road))sorted.Add(new KeyValuePair<Entity,float>(road,LoadDistance(road,focus)));
   sorted.Sort((a,b)=>{int c=a.Value.CompareTo(b.Value);return c!=0?c:a.Key.Index.CompareTo(b.Key.Index);});
   Entity signRoad=Entity.Null;float longest=-1;
   if(mode==1)foreach(var road in sorted){
    float length=EntityManager.GetComponentData<Curve>(road.Key).m_Length;
    if(length>longest||(length==longest&&road.Key.Index<signRoad.Index)){longest=length;signRoad=road.Key;}
   }
   if(mode==2){
    if(autoDue.Count>0)foreach(var road in sorted)autoDue.Remove(road.Key);
    for(int i=0;i<sorted.Count;i+=4){
     var batch=new List<Entity>();for(int j=i;j<sorted.Count&&j<i+4;j++)batch.Add(sorted[j].Key);
     dragStyleCommands.Enqueue(new DragStyleCommand{Road=batch[0],Mode=mode,RemovalRoads=batch});
    }
   }else foreach(var road in sorted)dragStyleCommands.Enqueue(new DragStyleCommand{Road=road.Key,Mode=mode,Brushes=(int)S.Brush|((int)S.PavingBrush<<8),SuppressRoadSigns=mode==1&&sorted.Count>1&&road.Key!=signRoad});
   if(mode==1)foreach(var node in nodes.Included){
    if(!DragStyleNode(node))continue;
    dragStyleCommands.Enqueue(new DragStyleCommand{Mode=3,Node=node,Approaches=nodes.CopyApproaches(node),Pointed=nodes.Explicit(node)});
   }
   targetedActive=true;Status="선택 구간 처리 대기 / Selected segments queued: "+sorted.Count;
  }
  internal bool DragStyleNode(Entity node)=>SafeNode(node)&&EntityManager.HasComponent<Node>(node)&&!StyleBlocked(node);
  bool DragApproach(Entity road,Entity node,out Edge ends){
   ends=default;if(!StyleRoad(road))return false;
   ends=EntityManager.GetComponentData<Edge>(road);return ends.m_Start==node||ends.m_End==node;
  }
  // Next is a durable cursor. A road stays in the FIFO until its last phase finishes.
  bool StepDragNode(ref DragStyleCommand command){
   var node=command.Node;var approaches=command.Approaches;
   if(!DragStyleNode(node))return true;
   if(command.Next==0){
    approaches.RemoveAll(road=>!DragApproach(road,node,out _));
    if(approaches.Count<(command.Pointed?1:2))return true;
    TestTrace.Event("DRAG_ADD_NODE","node="+node+" approaches="+approaches.Count+" pointed="+command.Pointed);
    if(IsGuideJunction(node))guideCommands.Enqueue(new GuideCommand{Node=node,Kind=1,FromDrag=true});
   }
   while(S.Crosswalks&&command.Next<approaches.Count*2){
    int cursor=command.Next++;
    var road=approaches[cursor/2];bool start=(cursor&1)==0;
    if(!DragApproach(road,node,out var ends)||(start?ends.m_Start:ends.m_End)!=node)continue;
    PrepareToolTarget(road);ChooseCrosswalk(road,default,false,forcedStart:start,dragAdd:true);
    if(start&&ends.m_End!=node)command.Next++;
    return command.Next>=approaches.Count*2;
   }
   return true;
  }
  void RemoveDragBatch(List<Entity> batch){
   var nodes=new HashSet<Entity>();
   foreach(var road in batch){
    if(road==Entity.Null||!IsRoad(road))continue;var ends=EntityManager.GetComponentData<Edge>(road);
    nodes.Add(ends.m_Start);nodes.Add(ends.m_End);RemoveLocalRoad(road,true,road);
   }
   foreach(var node in nodes){
    if(!Live(node))continue;
    EntityManager.RemoveComponent<RemovedPaintChoice>(node);EntityManager.RemoveComponent<ManualDecalChoice>(node);RemoveDrawnChoices(node);manualDirty.Add(node);
    if(SafeNode(node))guideCommands.Enqueue(new GuideCommand{Node=node,Kind=3,FromDrag=true});
   }
  }
  // Panels can only emit without a speed fallback at a junction. A one-way
  // warning can also use the linked arms or geometry without an intersection flag.
  bool MayNeedSign(Entity node,Entity composition,Entity prepared){
   if(!EntityManager.HasComponent<Game.Prefabs.NetCompositionData>(composition))return true;
   var flags=EntityManager.GetComponentData<Game.Prefabs.NetCompositionData>(composition).m_Flags;
   if(AutomaticSignPolicy.Junction(flags)||!Live(node)||!EntityManager.HasBuffer<ConnectedEdge>(node))return true;
   var links=EntityManager.GetBuffer<ConnectedEdge>(node,true);
   if(links.Length>=3)return true;
   foreach(var link in links){
    var edge=link.m_Edge;
    if(edge==prepared)continue;
    if(!Live(edge)||!EntityManager.HasComponent<Edge>(edge))return true;
    // Match RoundaboutNode at this endpoint only. Reading both large geometry
    // structs would also schedule signs for a roundabout one segment away.
    var ends=EntityManager.GetComponentData<Edge>(edge);
    if(ends.m_Start==node&&EntityManager.HasComponent<StartNodeGeometry>(edge)&&EntityManager.GetComponentData<StartNodeGeometry>(edge).m_Geometry.m_MiddleRadius>0)return true;
    if(ends.m_End==node&&EntityManager.HasComponent<EndNodeGeometry>(edge)&&EntityManager.GetComponentData<EndNodeGeometry>(edge).m_Geometry.m_MiddleRadius>0)return true;
   }
   return false;
  }
  bool NeedsSignStep(Entity road,bool suppressed){
   if(!S.AutoTrafficSigns)return false;
   // A previous automatic panel may need removal. Don't scan unbounded buffers here.
   if(!suppressed)return true;
   if(EntityManager.HasBuffer<ManualDecalChoice>(road)){
    var prior=EntityManager.GetBuffer<ManualDecalChoice>(road,true);
    if(prior.Length>8)return true;
    for(int i=0;i<prior.Length;i++)if(prior[i].AutomaticSign)return true;
   }
   // ApplyLocalLines just prepared this road in the same synchronous call.
   // Never reuse this state across commands or after a different tool target.
   if(toolTarget!=road||toolStart.m_MiddleRadius>0||toolEnd.m_MiddleRadius>0)return true;
   var cp=toolComposition;
   if(cp.m_StartNode==Entity.Null||cp.m_EndNode==Entity.Null)return true;
   var ends=EntityManager.GetComponentData<Edge>(road);
   return MayNeedSign(ends.m_Start,cp.m_StartNode,road)||MayNeedSign(ends.m_End,cp.m_EndNode,road);
  }
  bool SignalTarget(Entity node)=>Live(node)&&EntityManager.HasComponent<TrafficLights>(node);
  bool FinishOrScheduleSignal(ref DragStyleCommand command){
   if(!S.TLIKCompatibility||!TrafficLightCompatibility.Available)return true;
   var ends=EntityManager.GetComponentData<Edge>(command.Road);
   if(SignalTarget(ends.m_Start))command.Next=2;
   else if(SignalTarget(ends.m_End))command.Next=3;
   else return true;
   return false;
  }
  bool StepDrag(ref DragStyleCommand command){
   if(command.Mode==3)return StepDragNode(ref command);
   if(command.Mode==2){RemoveDragBatch(command.RemovalRoads);return true;}
   var road=command.Road;
   if(command.Mode==0){ChooseApproach(road,false);return true;}
   if(command.Next==0){
    var oldEdge=S.Brush;var oldPaving=S.PavingBrush;
    try{
     if(command.Brushes!=0){S.Brush=(EdgeStyle)(command.Brushes&255);S.PavingBrush=(PavingStyle)(command.Brushes>>8);}
     if(!ApplyRoadChoices(road,true,road,false,command.SuppressRoadSigns,roadPhaseOnly:true))return true;
    }finally{S.Brush=oldEdge;S.PavingBrush=oldPaving;}
    if(NeedsSignStep(road,command.SuppressRoadSigns)){command.Next=1;return false;}
    return FinishOrScheduleSignal(ref command);
   }
   // Keep expensive sign layout and external signal edits off the road selection tick.
   if(!Live(road)||!EntityManager.HasComponent<ApproachChoice>(road))return true;
   if(command.Next==1){
    // ApplyTrafficSigns validates the current prefab and road visibility itself.
    if(S.AutoTrafficSigns)ApplyTrafficSigns(road,Entity.Null,!command.SuppressRoadSigns);
    return !S.TLIKCompatibility||!StyleRoad(road)||FinishOrScheduleSignal(ref command);
   }
   if(!S.TLIKCompatibility||!StyleRoad(road))return true;
   var ends=EntityManager.GetComponentData<Edge>(road);
   var node=command.Next++==2?ends.m_Start:ends.m_End;
   if(SignalTarget(node)&&!StyleBlocked(node))TrafficLightCompatibility.Apply(World,node);
   return command.Next>=4||ends.m_Start==ends.m_End||!SignalTarget(ends.m_End);
  }
  void TickDraggedStyles(){using(TestTrace.Measure("DragStyles.TickDraggedStyles")){
   if(dragStyleCommands.Count==0||!S.Enabled||restoring||defaultsReplacing||localStyleCommands.Count>0)return;
   var command=dragStyleCommands.Peek();
   bool done=true;
   try{
    EntityManager.CompleteAllTrackedJobs();
    done=StepDrag(ref command);
   }catch(System.Exception error){TestTrace.Event("ERROR","DragStyles.cs "+error);}
   finally{
    if(dragStyleCommands.Count>0){
     if(done)dragStyleCommands.Dequeue();else dragStyleCommands.UpdateHead(command);
    }
   }
  }}
 }
}
