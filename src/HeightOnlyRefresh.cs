using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Common;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 // Exact rigid-height case first. Slopes, clipping changes, native alias swaps,
 // authored anchors and partially completed work retain the general reuse path.
 bool TryTranslateHeight(Entity owner,OwnerShape before,OwnerShape after){
  if(!IsRoad(owner)||OwnerWorkPending(owner)||!records.TryGetValue(owner,out var r)||r.Hidden.Count>0||r.SideRoadMarks!=null||HasEdgeBundles(r)||
   approachRecords.ContainsKey(owner)||approachStopRecords.ContainsKey(owner)||manualRecords.ContainsKey(owner)||curbRecords.ContainsKey(owner)||guideRecords.ContainsKey(owner)||
   nativePavingBindings.ContainsKey(owner)||nativeSideRoadCuts.ContainsKey(owner)||EntityManager.HasBuffer<RemovedPaintChoice>(owner)||
   before.Curves.Count==0||before.Curves.Count!=after.Curves.Count||!SameHorizontalOwner(before,after))return false;
  float dy=after.RoadCurve.a.y-before.RoadCurve.a.y;
  if(!math.isfinite(dy)||math.abs(dy)<.001f)return false;
  for(int i=0;i<before.Curves.Count;i++)if(!RenderReusePolicy.VerticalShift(before.Curves[i],after.Curves[i],dy))return false;
  // Lane order is not stable. Match a translated copy against the new lanes.
  var shifted=new List<(Bezier4x3,Entity,float,bool)>();
  foreach(var lane in before.Lanes)shifted.Add((RenderReusePolicy.Raise(lane.Curve,dy),lane.Prefab,lane.Width,lane.Pedestrian));
  if(!RefreshPolicy.SameLanes(shifted,after.Lanes))return false;
  foreach(var e in r.Paint)if(!Live(e)||EntityManager.HasComponent<Created>(e)||EntityManager.HasComponent<NodeLane>(e)||
   !EntityManager.HasComponent<GeneratedPaint>(e)||!EntityManager.HasComponent<Curve>(e)&&!EntityManager.HasComponent<Game.Objects.Transform>(e))return false;
  foreach(var s in r.PavingSurfaces)if(s.Object==null||s.Mesh==null)return false;
  EntityManager.CompleteAllTrackedJobs();
  foreach(var e in r.Paint){
   if(EntityManager.HasComponent<Curve>(e)){var c=EntityManager.GetComponentData<Curve>(e);c.m_Bezier=RenderReusePolicy.Raise(c.m_Bezier,dy);EntityManager.SetComponentData(e,c);}
   else{var t=EntityManager.GetComponentData<Game.Objects.Transform>(e);t.m_Position.y+=dy;EntityManager.SetComponentData(e,t);}
   if(EntityManager.HasComponent<PaintRemovalGroup>(e)){var g=EntityManager.GetComponentData<PaintRemovalGroup>(e);g.Curve=RenderReusePolicy.Raise(g.Curve,dy);EntityManager.SetComponentData(e,g);}
   ReusedPaintChanged(e);
  }
  foreach(var s in r.PavingSurfaces)s.Object.transform.position+=new Vector3(0,dy,0);
  r.WalkSurface?.Raise(dy);QueueWalkHeight(owner);InvalidateToolPreview();
  TestTrace.Count("refresh.heightTranslated");TestTrace.Event("HEIGHT_TRANSLATED",$"owner={owner} dy={dy} paint={r.Paint.Count} meshes={r.PavingSurfaces.Count}");return true;
 }
}}
