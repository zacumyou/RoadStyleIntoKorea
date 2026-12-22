using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Net;
using Game.Tools;
using Unity.Entities;

namespace RoadStyleIntoKorea {public partial class StyleSystem {
 readonly HashSet<Entity> moveScope=new HashSet<Entity>(),moveLanes=new HashSet<Entity>(),moveCreated=new HashSet<Entity>();
 readonly HashSet<Entity> moveDriveways=new HashSet<Entity>(),moveWalks=new HashSet<Entity>();
 bool moveHeld,moveReadFailed;
 ToolSystem moveTools;
 Type moveToolType;
 PropertyInfo moveState,moveSelection,moveEntities;
 object moveTranslateState,moveRotateState;
 bool HoldingMove(Entity owner)=>moveHeld&&moveScope.Contains(owner);
 void ClearMoveBatch(){
  moveHeld=false;moveScope.Clear();moveLanes.Clear();moveCreated.Clear();moveWalks.Clear();moveDriveways.Clear();
 }
 bool PollMoveItDrag(bool finish){
  bool held=false;
  if(!finish&&moveTools==null)moveTools=World.GetExistingSystemManaged<ToolSystem>();
  var tool=finish?null:moveTools?.activeTool;
  var type=tool?.GetType();
  if(type!=null&&type.FullName=="MoveIt.Tool.MIT"){
   try{
    if(type!=moveToolType){
     moveToolType=type;moveState=null;var stateProperty=type.GetProperty("MITState");moveSelection=type.GetProperty("Selection");
     moveEntities=moveSelection?.PropertyType.GetProperty("Entities");
     if(stateProperty!=null&&stateProperty.PropertyType.IsEnum&&Enum.IsDefined(stateProperty.PropertyType,"ApplyButtonHeld")&&Enum.IsDefined(stateProperty.PropertyType,"SecondaryButtonHeld")){
      moveState=stateProperty;
      moveTranslateState=Enum.Parse(moveState.PropertyType,"ApplyButtonHeld");
      moveRotateState=Enum.Parse(moveState.PropertyType,"SecondaryButtonHeld");
     }
    }
    if(moveState!=null&&moveEntities!=null){
     var state=moveState.GetValue(tool);held=Equals(state,moveTranslateState)||Equals(state,moveRotateState);
     if(held&&!moveHeld){
      // Selection can be unavailable during activation. Retry on the next held tick.
      var selected=moveSelection.GetValue(tool);
      held=false;
      if(selected!=null&&moveEntities.GetValue(selected) is IEnumerable<Entity> selection)
       foreach(var e in selection){AddMoveSelection(e);held=true;}
     }
     moveReadFailed=false;
    }
   }catch(Exception ex){
    held=false;if(!moveHeld)moveScope.Clear();
    if(!moveReadFailed)TestTrace.Event("MOVE_IT_STATE",ex.GetType().Name);
    moveReadFailed=true;
   }
  }
  bool ended=moveHeld&&!held;moveHeld=held;return ended;
 }
 void AddMoveSelection(Entity entity){
  if(!Live(entity))return;
  if(IsRoad(entity)){
   moveScope.Add(entity);var e=EntityManager.GetComponentData<Edge>(entity);
   AddMoveJunction(e.m_Start);AddMoveJunction(e.m_End);
  }else if(EntityManager.HasComponent<Node>(entity))AddMoveJunction(entity);
 }
 void AddMoveJunction(Entity node){
  moveScope.Add(node);
  if(!EntityManager.HasBuffer<ConnectedEdge>(node))return;
  foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true)){
   var road=link.m_Edge;if(!IsRoad(road))continue;
   var ends=EntityManager.GetComponentData<Edge>(road);
   moveScope.Add(road);moveScope.Add(ends.m_Start);moveScope.Add(ends.m_End);
  }
 }
}}
