using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Game.Rendering;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace RoadStyleIntoKorea {public partial class EdgeStyleTool {
 readonly ParallelDottedOverlay placedDots=new ParallelDottedOverlay(),placedFarDots=new ParallelDottedOverlay();
 readonly List<Bezier4x3> placedNear=new List<Bezier4x3>(),placedFar=new List<Bezier4x3>();
 readonly HashSet<Entity> visitedParallelMembers=new HashSet<Entity>();

 // Use the same local mesh bounds as picking. Follow the top of a fence, and
 // both outer edges of a wide slab, leaving the actual material visible.
 static Bezier4x3 ParallelMeshRim(Bezier4x3 c,float x,float y){
  float3 Lift(float t){
   var rotation=quaternion.LookRotationSafe(Geometry.Tangent(c,t),new float3(0,1,0));
   return math.rotate(rotation,new float3(x,y,0));
  }
  return new Bezier4x3(c.a+Lift(0),c.b+Lift(1f/3),c.c+Lift(2f/3),c.d+Lift(1));
 }
 void DrawPlacedParallel(Entity target,OverlayRenderSystem.Buffer draw,float scale){
  placedNear.Clear();placedFar.Clear();visitedParallelMembers.Clear();
  void Add(Entity e){
   if(!OwnedParallel(e)||!visitedParallelMembers.Add(e)||!EntityManager.HasComponent<Curve>(e))return;
   var c=EntityManager.GetComponentData<Curve>(e).m_Bezier;
   if(!parallelProfiles.TryGetValue(e,out var profile)){placedNear.Add(c);return;}
   if(profile.y-profile.x<.55f){placedNear.Add(ParallelMeshRim(c,(profile.x+profile.y)*.5f,profile.z));return;}
   placedNear.Add(ParallelMeshRim(c,profile.x,profile.z));placedFar.Add(ParallelMeshRim(c,profile.y,profile.z));
  }
  foreach(var member in EntityManager.GetBuffer<ParallelLaneMember>(target,true))Add(member.Value);
  Add(target);
  var color=new Color(1,.60f,.18f,.70f);
  placedDots.Draw(draw,placedNear,color,scale);placedFarDots.Draw(draw,placedFar,color,scale);
 }
}}
