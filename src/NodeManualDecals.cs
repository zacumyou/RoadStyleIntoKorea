using System.Collections.Generic;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 Entity nodeManualPreview;int nodeManualRevision=-1;List<Drive> nodeManualDrives;
 internal bool NodeManualTool(Entity node,float3 hit,int kind,Game.Rendering.OverlayRenderSystem.Buffer overlay,bool apply,bool reset,bool reverse){
  if(!SafeNode(node)||!CachedAssetsReady())return false;
  if(nodeManualPreview!=node||nodeManualRevision!=toolRevision){nodeManualPreview=node;nodeManualRevision=toolRevision;nodeManualDrives=Drives(Lanes(node),true);}
  int picked=-1;float best=16;
  if(EntityManager.HasBuffer<ManualDecalChoice>(node)){var saved=EntityManager.GetBuffer<ManualDecalChoice>(node,true);for(int i=0;i<saved.Length;i++){var c=saved[i];if(!c.NodePlacement||c.Kind!=kind)continue;ManualPose(node,c,out var p,out _);float d=math.distancesq(hit,p);if(d<best){best=d;picked=i;}}if(picked>=0)DrawManualPreview(node,saved[picked],overlay,new Color(1,.65f,.15f,.9f));}
  if(reset){if(picked<0)return false;int index=picked;localStyleCommands.Enqueue(()=>{if(!Live(node)||!EntityManager.HasBuffer<ManualDecalChoice>(node))return;var b=EntityManager.GetBuffer<ManualDecalChoice>(node);if(index<b.Length)b.RemoveAt(index);MarkUserWork(node);manualDirty.Add(node);});return true;}
  Drive nearest=null;float distance=float.MaxValue;float3 forward=default,snapPoint=hit;
  foreach(var drive in nodeManualDrives){drive.Arc.Nearest(hit,out var p,out var f);float d=math.distancesq(hit,p);if(d<distance){distance=d;nearest=drive;forward=f;snapPoint=p;}}
  if(nearest==null)return picked>=0;
  if(distance<=.75f*.75f)hit=snapPoint;
  if(reverse)forward=-forward;
  if(kind==6&&distance<=math.pow(nearest.Width*.5f+1,2)&&SnapTextRow(node,nearest,ref snapPoint,ref forward))hit=snapPoint;
  var choice=new ManualDecalChoice{Kind=kind,Symbol=kind==5?SpeedBrush:kind==6?TextBrush:ManualArrowBrush,Width=nearest.Width,NodePlacement=true,LocalPosition=hit-EntityManager.GetComponentData<Node>(node).m_Position,Direction=forward};
  // Resolve automatic speed from the actual connected road, then persist the explicit speed.
  if(kind==5&&choice.Symbol%13==0){int kmh=0;float nearestRoad=float.MaxValue;if(EntityManager.HasBuffer<ConnectedEdge>(node))foreach(var e in EntityManager.GetBuffer<ConnectedEdge>(node,true))if(IsRoad(e.m_Edge)){var arc=new Geometry.Arc(CurveOf(e.m_Edge));float t=arc.Nearest(hit);float d=math.distancesq(Geometry.Position(arc.Curve,t),hit);if(d<nearestRoad){nearestRoad=d;kmh=RoadKmh(e.m_Edge);}}if(kmh<10||kmh>120)return picked>=0;choice.Symbol=choice.Symbol/13*13+kmh/10;}
  if((kind==5||kind==6)&&!RoadSignReady(ManualAsset(node,choice)))return picked>=0;
  DrawManualPreview(node,choice,overlay,new Color(.1f,.85f,1,.8f));
  if(apply){PrioritizeUserEdit();localStyleCommands.Enqueue(()=>{if(!SafeNode(node))return;if(!EntityManager.HasBuffer<ManualDecalChoice>(node))EntityManager.AddBuffer<ManualDecalChoice>(node);var b=EntityManager.GetBuffer<ManualDecalChoice>(node);int replace=-1;for(int i=0;i<b.Length;i++)if(b[i].NodePlacement&&b[i].Kind==kind&&math.distancesq(b[i].LocalPosition,choice.LocalPosition)<.25f){replace=i;break;}if(replace>=0)b[replace]=choice;else b.Add(choice);MarkUserWork(node);manualDirty.Add(node);targetedActive=true;ObserveOwnerShape(node);TestTrace.Event("NODE_MANUAL","node="+node+" kind="+kind+" position="+choice.LocalPosition);});}
  return true;
 }
 void BuildNodeManual(Entity node){
  if(!EntityManager.HasBuffer<ManualDecalChoice>(node))return;
  if(!manualRecords.TryGetValue(node,out var record))manualRecords[node]=record=new Record();
  foreach(var choice in ChoiceBuffer<ManualDecalChoice>(node)){if(!choice.NodePlacement||choice.Kind<1||choice.Kind>6)continue;var prefab=assets.Get(ManualAsset(node,choice));if(prefab==Entity.Null)continue;ManualPose(node,choice,out var p,out var f);if(choice.Kind==1){PaintLane(node,record,prefab,ManualPlacementPolicy.StopLine(p,f,choice.Width));continue;}PaintObject(node,record,prefab,new Game.Objects.Transform(p,quaternion.LookRotationSafe(f,new float3(0,1,0))));}
 }
 internal string RoadSignIcons(){
  var result=new string[RoadSignPolicy.TextValueCount];var ps=World.GetExistingSystemManaged<PrefabSystem>();if(ps==null)return "{}";
  for(int i=0;i<RoadSignPolicy.TextValueCount;i++){var e=assets.Get(RoadSignPolicy.Asset(6,i,3,0));if(e==Entity.Null||!ps.TryGetPrefab<PrefabBase>(e,out var prefab)||prefab==null)continue;var ui=prefab.GetComponent<UIObject>();if(ui!=null&&!string.IsNullOrEmpty(ui.m_Icon))result[i]=ui.m_Icon;}
  return StylePresetJson.Write(result);
 }
}}


