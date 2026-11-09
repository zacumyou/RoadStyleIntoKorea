using System.Collections.Generic;
using Game.Net;
using Unity.Entities;
namespace RoadStyleIntoKorea { public partial class StyleSystem {
 // Fill skipped segments only along an unambiguous chain. Junction branches
 // require another cursor sample; loops with two routes are not guessed.
 internal List<Entity> DragRoadChain(Entity from,Entity to){
  var empty=new List<Entity>();
  if(from==to||!IsRoad(from)||!IsRoad(to))return empty;
  var ends=EntityManager.GetComponentData<Edge>(from);
  List<Entity> found=null;
  foreach(var start in new[]{ends.m_Start,ends.m_End}){
   var path=new List<Entity>();var seen=new HashSet<Entity>{from};
   var node=start;var previous=from;
   for(int step=0;step<256;step++){
    if(!EntityManager.HasBuffer<ConnectedEdge>(node))break;
    var candidates=new HashSet<Entity>();
    foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true))
     if(link.m_Edge!=previous&&IsRoad(link.m_Edge))candidates.Add(link.m_Edge);
    if(candidates.Count!=1)break;
    Entity next=Entity.Null;foreach(var candidate in candidates)next=candidate;
    if(!seen.Add(next))break;path.Add(next);
    if(next==to){if(found!=null)return empty;found=path;break;}
    var edge=EntityManager.GetComponentData<Edge>(next);
    node=edge.m_Start==node?edge.m_End:edge.m_Start;previous=next;
   }
  }
  return found??empty;
 }
}}
