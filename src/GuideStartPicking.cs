using System.Collections.Generic;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 Entity guidePickTarget;int guidePickRevision=-1;
 readonly Dictionary<Entity,List<GuideCandidate>> guidePickCandidates=new Dictionary<Entity,List<GuideCandidate>>();
 Entity ResolveGuideStartNode(Entity target,Entity fallback,float3 hit){
  if(target!=guidePickTarget||guidePickRevision!=toolRevision){
   guidePickTarget=target;guidePickRevision=toolRevision;guidePickCandidates.Clear();
   var roots=new HashSet<Entity>();
   if(IsRoad(target)){var e=EntityManager.GetComponentData<Edge>(target);roots.Add(e.m_Start);roots.Add(e.m_End);}
   else if(SafeNode(target))roots.Add(target);
   var nodes=new HashSet<Entity>(roots);
   // A short approach can raycast to its transition node or the next segment.
   // Inspect only directly connected endpoints, never traverse a road chain.
   foreach(var node in roots)if(EntityManager.HasBuffer<ConnectedEdge>(node))foreach(var item in EntityManager.GetBuffer<ConnectedEdge>(node,true)){
    if(!IsRoad(item.m_Edge))continue;var e=EntityManager.GetComponentData<Edge>(item.m_Edge);nodes.Add(e.m_Start);nodes.Add(e.m_End);
   }
   foreach(var node in nodes)if(SafeNode(node)&&IsGuideJunction(node))guidePickCandidates[node]=GuideCandidates(node);
  }
  Entity result=fallback;float best=64;
  foreach(var pair in guidePickCandidates)foreach(var candidate in pair.Value){
   var p=candidate.Paint.a;float d=math.distancesq(p.xz,hit.xz);
   if(math.abs(p.y-hit.y)<3&&d<best){best=d;result=pair.Key;}
  }
  return result;
 }
}}
