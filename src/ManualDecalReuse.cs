using System.Collections.Generic;
using Game.Common;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
using ObjectTransform=Game.Objects.Transform;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 bool manualGeometryChanged;
 bool TryReuseManualDecals(Entity road){
  // First reuse path: independent arrow/text/warning objects only. Bars,
  // sidewalk details, authored curves and removal masks retain the full path.
  if(!IsRoad(road)||!manualRecords.TryGetValue(road,out var r)||r.Hidden.Count>0||r.PavingSurfaces.Count>0||
     EntityManager.HasBuffer<RemovedPaintChoice>(road)||
     EntityManager.HasBuffer<DrawnLineChoice>(road)&&EntityManager.GetBuffer<DrawnLineChoice>(road,true).Length>0||
     !EntityManager.HasBuffer<ManualDecalChoice>(road))return false;
  var choices=EntityManager.GetBuffer<ManualDecalChoice>(road,true);
  if(choices.Length==0||choices.Length!=r.Paint.Count)return false;
  var poses=new List<ObjectTransform>(choices.Length);
  // Validate the entire reuse set before changing any entity.
  for(int i=0;i<choices.Length;i++){
   var c=choices[i];var e=r.Paint[i];
   if(c.NodePlacement||c.Kind<2||c.Kind>6||!Live(e)||!EntityManager.HasComponent<GeneratedPaint>(e)||
      !EntityManager.HasComponent<ObjectTransform>(e)||EntityManager.HasComponent<Lane>(e)||
      Prefab(e)!=assets.Get(ManualAsset(road,c)))return false;
   ManualPose(road,c,out var position,out var forward);
   if(!math.all(math.isfinite(position))||!math.all(math.isfinite(forward)))return false;
   poses.Add(new ObjectTransform(position,quaternion.LookRotationSafe(forward,new float3(0,1,0))));
  }
  for(int i=0;i<poses.Count;i++){
   var e=r.Paint[i];var pose=poses[i];RememberDecal(e,pose);var old=EntityManager.GetComponentData<ObjectTransform>(e);
   if(old.m_Position.Equals(pose.m_Position)&&old.m_Rotation.Equals(pose.m_Rotation)){TestTrace.Count("manual.reuseUnchanged");continue;}
   EntityManager.SetComponentData(e,pose);
   if(!EntityManager.HasComponent<Updated>(e))EntityManager.AddComponent<Updated>(e);
   DirtyBatch(e);QueuePaintRegistration(e);manualGeometryChanged=true;TestTrace.Count("manual.reuseMoved");
  }
  ReconcileDecalSpacing(road,false);ObserveOwnerShape(road);TestTrace.Count("manual.reusedOwners");return true;
 }
}}
