using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RoadStyleIntoKorea {
 public partial class EdgeStyleTool {
  const int SolidDividerStrokeLimit=64;
  const int SolidDividerLookAhead=4;
  readonly List<StyleSystem.SolidDividerPath> solidDividerStroke=new List<StyleSystem.SolidDividerPath>();
  readonly HashSet<Entity> solidDividerStrokeRoads=new HashSet<Entity>();
  readonly List<(Entity Road,Entity Node)> solidDividerHops=new List<(Entity,Entity)>();
  readonly List<StyleSystem.SolidDividerPath> solidDividerExtension=new List<StyleSystem.SolidDividerPath>();
  Entity solidDividerAttemptRoad;

  void CancelSolidDividerStroke(){
   solidDividerStroke.Clear();solidDividerStrokeRoads.Clear();solidDividerAttemptRoad=Entity.Null;
   solidDividerHops.Clear();solidDividerExtension.Clear();
  }

  void ExtendSolidDividerStroke(StyleSystem system,Entity target,float3 hit){
   if(solidDividerStroke.Count>=SolidDividerStrokeLimit||solidDividerStrokeRoads.Contains(target))return;
   if(solidDividerAttemptRoad!=target){
    solidDividerAttemptRoad=target;solidDividerExtension.Clear();
    var from=solidDividerStroke[solidDividerStroke.Count-1];
    var previous=solidDividerStroke.Count>=2?solidDividerStroke[solidDividerStroke.Count-2].Road:Entity.Null;
    foreach(bool start in new[]{true,false}){
     solidDividerHops.Clear();
     var road=from.Road;var exclude=previous;var next=system.SolidDividerNeighbour(road,start,exclude,out var node);
     while(next!=Entity.Null&&!solidDividerStrokeRoads.Contains(next)&&
           solidDividerHops.Count<SolidDividerLookAhead&&solidDividerStroke.Count+solidDividerHops.Count<SolidDividerStrokeLimit){
      solidDividerHops.Add((next,node));
      if(next==target)break;
      exclude=road;road=next;
      next=system.SolidDividerNeighbour(road,true,exclude,out node);
      if(next==Entity.Null)next=system.SolidDividerNeighbour(road,false,exclude,out node);
     }
     if(solidDividerHops.Count==0||solidDividerHops[solidDividerHops.Count-1].Road!=target)continue;
     var last=from;
     foreach(var hop in solidDividerHops){
      last=system.ContinueSolidDivider(last,hop.Road,hop.Node);
      if(last==null){solidDividerExtension.Clear();break;}
      solidDividerExtension.Add(last);
     }
     if(solidDividerExtension.Count>0)break;
    }
   }
   if(solidDividerExtension.Count==0||
      system.SolidDividerDistance(solidDividerExtension[solidDividerExtension.Count-1],hit)>2.6f*2.6f)return;
   foreach(var path in solidDividerExtension){solidDividerStroke.Add(path);solidDividerStrokeRoads.Add(path.Road);}
   solidDividerExtension.Clear();
  }

  void UpdateSolidDividerTool(StyleSystem system,Keyboard keyboard){
   Hover(Entity.Null);
   var mouse=Mouse.current;
   if(mouse==null||!system.CanEditSolidDividers()||keyboard?.escapeKey.wasPressedThisFrame==true){CancelSolidDividerStroke();return;}
   bool apply=applyAction.WasPressedThisFrame()||mouse.leftButton.wasPressedThisFrame;
   bool reset=secondaryApplyAction.WasPressedThisFrame()||mouse.rightButton.wasPressedThisFrame;
   if(reset&&solidDividerStroke.Count>0){CancelSolidDividerStroke();return;}
   StyleSystem.SolidDividerPath hovered=null;
   if(GetRaycastResult(out Entity owner,out Game.Common.RaycastHit hit)){
    var road=system.IsRoad(hit.m_HitEntity)?hit.m_HitEntity:owner;
    if(system.IsRoad(road)){
     if(solidDividerStroke.Count>0)ExtendSolidDividerStroke(system,road,hit.m_HitPosition);
     else{
      hovered=system.PickSolidDivider(road,hit.m_HitPosition);
      if(hovered!=null){
       if(reset){system.PrioritizeUserEdit();system.QueueSolidDividerStroke(new[]{hovered},true);}
       else if(apply){solidDividerStroke.Add(hovered);solidDividerStrokeRoads.Add(road);}
      }
     }
    }
   }
   if(solidDividerStroke.Count>0&&!mouse.leftButton.isPressed){
    system.PrioritizeUserEdit();system.QueueSolidDividerStroke(solidDividerStroke,false);CancelSolidDividerStroke();return;
   }
   if(hovered==null&&solidDividerStroke.Count==0)return;
   var render=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();
   var draw=render.GetBuffer(out var job);job.Complete();
   var blue=new Color(.1f,.85f,1,.85f);
   if(solidDividerStroke.Count==0)system.DrawSolidDivider(hovered,draw,blue);
   else foreach(var path in solidDividerStroke)system.DrawSolidDivider(path,draw,blue);
   render.AddBufferWriter(default);
  }
 }
}
