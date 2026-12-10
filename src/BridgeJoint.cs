using Colossal.Mathematics;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  bool BridgeSpan(Entity road,float t,out Bezier4x3 span){
   var shape=EntityManager.HasComponent<EdgeGeometry>(road)?EntityManager.GetComponentData<EdgeGeometry>(road):default;
   var cp=EntityManager.HasComponent<Composition>(road)?EntityManager.GetComponentData<Composition>(road).m_Edge:Entity.Null;
   var data=cp!=Entity.Null&&EntityManager.HasComponent<NetCompositionData>(cp)?EntityManager.GetComponentData<NetCompositionData>(cp):default;
   return BridgeJointGeometry.Span(CurveOf(road),t,data.m_Width,data.m_SurfaceHeight.min,
    shape.m_Start.m_Left,shape.m_End.m_Left,shape.m_Start.m_Right,shape.m_End.m_Right,out span);
  }
  Geometry.Arc bridgeHoverArc;
  bool BridgeJointTool(Entity road,float3 hit,Game.Rendering.OverlayRenderSystem.Buffer overlay,bool apply,bool reset){
   var center=CurveOf(road);
   if(bridgeHoverArc==null||!Geometry.SameCurve(bridgeHoverArc.Curve,center))bridgeHoverArc=new Geometry.Arc(center);
   var arc=bridgeHoverArc;
   float t=arc.Nearest(hit),station=arc.Distance(t),best=1.25f,selected=-1;
   if(EntityManager.HasBuffer<ManualDecalChoice>(road)){
    var saved=EntityManager.GetBuffer<ManualDecalChoice>(road,true);
    for(int i=0;i<saved.Length;i++){
     var c=saved[i];if(c.Kind!=ManualDecalChoice.BridgeJoint)continue;
     float d=math.abs(arc.Distance(c.T)-station);
     if(d<best){best=d;selected=c.T;}
    }
   }
   if(reset&&selected<0)return false;
   if(reset)t=selected;
   bool valid=BridgeSpan(road,t,out var span);
   var choice=new ManualDecalChoice{Kind=ManualDecalChoice.BridgeJoint,T=t,Width=math.min(128f,math.distance(span.a.xz,span.d.xz))};
   if(!reset){
    var asset=assets.Get(ManualAsset(road,choice));
    if(asset==Entity.Null||!EntityManager.HasComponent<NetLaneGeometryData>(asset)){
     Status=StatusText.Get("RSIK.UI.RequiredNetLaneAssetIsMissing");return false;
    }
    if(!valid)return false;
    overlay.DrawCurve(new Color(.1f,.85f,1,.8f),span,BridgeJointGeometry.Depth);
   }
   if(selected>=0&&BridgeSpan(road,selected,out var old))
    overlay.DrawCurve(new Color(1,.65f,.15f,.9f),old,BridgeJointGeometry.Depth);
   if(!apply&&!reset)return true;
   localStyleCommands.Enqueue(()=>{
    if(!IsRoad(road))return;
    if(!EntityManager.HasBuffer<ManualDecalChoice>(road)){
     if(reset)return;
     EntityManager.AddBuffer<ManualDecalChoice>(road);
    }
    var b=EntityManager.GetBuffer<ManualDecalChoice>(road);
    float target=arc.Distance(choice.T);
    for(int i=b.Length-1;i>=0;i--)
     if(b[i].Kind==ManualDecalChoice.BridgeJoint&&BridgeJointGeometry.Same(arc.Distance(b[i].T),target))b.RemoveAt(i);
    if(!reset)b.Add(choice);
    MarkUserWork(road);manualDirty.Add(road);targetedActive=true;
   });
   return true;
  }
 }
}
