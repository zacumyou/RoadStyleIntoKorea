using System;
using System.Collections.Generic;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 // Network connectivity must continue to use IsRoad/SafeNode, never this visual filter.
 readonly Dictionary<Entity,bool> invisiblePrefabNames=new Dictionary<Entity,bool>();
 internal bool InvisibleStyleEdge(Entity edge){
  if(!Live(edge)||!EntityManager.HasComponent<Edge>(edge))return false;
  var prefab=Prefab(edge);if(prefab==Entity.Null)return false;
  if(!invisiblePrefabNames.TryGetValue(prefab,out bool named)){
   var name=assets.Name(prefab)??"";
   // A prefab not resolved yet must not poison the cache.
   named=name.StartsWith("Invisible ",StringComparison.OrdinalIgnoreCase)||name.StartsWith("AP Invisible ",StringComparison.OrdinalIgnoreCase);
   if(name.Length>0)invisiblePrefabNames[prefab]=named;
  }
  if(named)return true;
  if(EntityManager.HasComponent<NetGeometryData>(prefab)&&(EntityManager.GetComponentData<NetGeometryData>(prefab).m_Flags&GeometryFlags.Marker)!=0)return true;
  if(EntityManager.HasComponent<Composition>(edge)){
   var composition=EntityManager.GetComponentData<Composition>(edge).m_Edge;
   if(EntityManager.HasComponent<NetCompositionData>(composition)&&(EntityManager.GetComponentData<NetCompositionData>(composition).m_State&CompositionState.Marker)!=0)return true;
  }return false;
 }
 internal bool StyleRoad(Entity edge)=>IsRoad(edge)&&!InvisibleStyleEdge(edge);
 internal bool StyleBlocked(Entity owner){
  if(InvisibleStyleEdge(owner))return true;
  if(!Live(owner)||!EntityManager.HasComponent<Node>(owner)||!EntityManager.HasBuffer<ConnectedEdge>(owner))return false;
  foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(owner,true))if(InvisibleStyleEdge(link.m_Edge))return true;
  return false;
 }
}}
