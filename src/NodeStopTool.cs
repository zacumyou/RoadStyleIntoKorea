using System.Collections.Generic;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 internal bool NodeStopTool(Entity node,float3 hit,Game.Rendering.OverlayRenderSystem.Buffer overlay,bool apply,bool reset,bool all){
  if(!SafeNode(node)||!CachedAssetsReady())return false;
  if(nodeManualPreview!=node||nodeManualRevision!=toolRevision){nodeManualPreview=node;nodeManualRevision=toolRevision;nodeManualDrives=Drives(Lanes(node),true);}
  int picked=-1;float closest=4;
  if(EntityManager.HasBuffer<ManualDecalChoice>(node)){
   var saved=EntityManager.GetBuffer<ManualDecalChoice>(node,true);
   for(int i=0;i<saved.Length;i++){var c=saved[i];if(!c.NodePlacement||c.Kind!=1)continue;ManualPose(node,c,out var p,out var f);
    var bar=new Geometry.Arc(ManualPlacementPolicy.StopLine(p,f,c.Width));float d=math.distancesq(hit,Geometry.Position(bar.Curve,bar.Nearest(hit)));if(d<closest){closest=d;picked=i;}}
   if(picked>=0){var c=saved[picked];ManualPose(node,c,out var p,out var f);overlay.DrawCurve(new Color(1,.65f,.15f,.9f),ManualPlacementPolicy.StopLine(p,f,c.Width),.35f);}
  }
  if(reset){if(picked<0)return false;int index=picked;localStyleCommands.Enqueue(()=>{if(!SafeNode(node)||!EntityManager.HasBuffer<ManualDecalChoice>(node))return;var b=EntityManager.GetBuffer<ManualDecalChoice>(node);if(index>=b.Length||!b[index].NodePlacement||b[index].Kind!=1)return;b.RemoveAt(index);MarkUserWork(node);manualDirty.Add(node);targetedActive=true;});return true;}
  Drive nearest=null;float best=float.MaxValue;float3 point=default,forward=default;
  foreach(var drive in nodeManualDrives){drive.Arc.Nearest(hit,out var p,out var f);float d=math.distancesq(hit,p);if(d<best){best=d;nearest=drive;point=p;forward=f;}}
  if(nearest==null||best>math.pow(nearest.Width*.5f+.5f,2))return picked>=0;
  var choices=new List<ManualDecalChoice>();var origin=EntityManager.GetComponentData<Node>(node).m_Position;
  foreach(var drive in nodeManualDrives){
   if(!all&&drive!=nearest)continue;drive.Arc.Nearest(point,out var p,out var f);
   if(math.dot(forward,f)<.98f||math.abs(math.dot(p-point,forward))>.75f||math.abs(p.y-point.y)>.5f||math.distance(p.xz,point.xz)>24)continue;
   var c=new ManualDecalChoice{Kind=1,Width=math.max(.5f,drive.Width-.1f),NodePlacement=true,LocalPosition=p-origin,Direction=f};
   if(choices.Exists(x=>math.distancesq(x.LocalPosition,c.LocalPosition)<.25f))continue;
   choices.Add(c);overlay.DrawCurve(new Color(.1f,.85f,1,.8f),ManualPlacementPolicy.StopLine(p,f,c.Width),.35f);
  }
  if(apply&&choices.Count>0){PrioritizeUserEdit();localStyleCommands.Enqueue(()=>{
   if(!SafeNode(node))return;if(!EntityManager.HasBuffer<ManualDecalChoice>(node))EntityManager.AddBuffer<ManualDecalChoice>(node);var b=EntityManager.GetBuffer<ManualDecalChoice>(node);
   foreach(var c in choices){int replace=-1;for(int i=0;i<b.Length;i++)if(b[i].NodePlacement&&b[i].Kind==1&&math.distancesq(b[i].LocalPosition,c.LocalPosition)<.25f){replace=i;break;}if(replace>=0)b[replace]=c;else b.Add(c);}
   MarkUserWork(node);manualDirty.Add(node);targetedActive=true;ObserveOwnerShape(node);TestTrace.Event("NODE_STOP","node="+node+" count="+choices.Count);
  });}
  return choices.Count>0||picked>=0;
 }
}}
