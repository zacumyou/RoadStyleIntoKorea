using Unity.Entities;
using UnityEngine;
namespace RoadStyleIntoKorea {
 public partial class EdgeStyleTool {
  bool presetDragging;Entity presetLastRoad;
  void UpdateEyedropper(StyleSystem system){
   var mouse=UnityEngine.InputSystem.Mouse.current;var keyboard=UnityEngine.InputSystem.Keyboard.current;
   if(mouse==null)return;
   if(mouse.rightButton.wasPressedThisFrame){system.PresetCommand("clear","");presetDragging=false;Hover(Entity.Null);return;}
   if(keyboard?.escapeKey.wasPressedThisFrame==true){presetDragging=false;system.PresetCommand("clear","");Hover(Entity.Null);World.GetOrCreateSystemManaged<Game.Tools.ToolSystem>().activeTool=World.GetOrCreateSystemManaged<Game.Tools.DefaultToolSystem>();return;}
   if(presetDragging&&!mouse.leftButton.isPressed){presetDragging=false;if(mouse.leftButton.wasReleasedThisFrame){system.PresetCommand("apply","");system.PresetTargets.Clear();}else system.PresetCommand("clear","");}
   if(system.PresetBusy){Hover(Entity.Null);return;}
   if(GetRaycastResult(out Entity owner,out Game.Common.RaycastHit hit)){
    var road=hit.m_HitEntity;if(!system.IsRoad(road))road=owner;
    Hover(system.IsRoad(road)?road:Entity.Null);
    if(mouse.leftButton.wasPressedThisFrame){
     bool pick=system.PresetPick||(keyboard!=null&&(keyboard.leftShiftKey.isPressed||keyboard.rightShiftKey.isPressed));
     system.PresetCommand("clear","");presetDragging=!pick;presetLastRoad=Entity.Null;
     if(pick&&system.IsRoad(road))system.PickPreset(road);
    }
    if(presetDragging&&mouse.leftButton.isPressed&&system.IsRoad(road)&&road!=presetLastRoad){
     var chain=system.DragRoadChain(presetLastRoad,road);
     int additions=0;foreach(var item in chain)if(!system.PresetTargets.Contains(item))additions++;
     if(system.PresetTargets.Count+additions<=256)foreach(var item in chain)system.SelectPresetTarget(item,false);
     system.SelectPresetTarget(road,false);presetLastRoad=road;
    }
   }else Hover(Entity.Null);
   var render=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();var draw=render.GetBuffer(out var job);job.Complete();
   foreach(var road in system.PresetTargets)if(system.IsRoad(road)&&EntityManager.HasComponent<Game.Net.Curve>(road))draw.DrawCurve(new Color(.1f,.85f,1,.6f),EntityManager.GetComponentData<Game.Net.Curve>(road).m_Bezier,1.2f);
   render.AddBufferWriter(default);
  }
 }
}
