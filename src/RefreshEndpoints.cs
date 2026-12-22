using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 // A topology refresh keeps its endpoint dependency until all its categories
 // have drained. Completing an adjacent edge must not expand the same wave.
 readonly Dictionary<Entity,HashSet<Entity>> changedOwnerEnds=new Dictionary<Entity,HashSet<Entity>>();
 readonly Dictionary<Entity,HashSet<Entity>> derivedGuideScopes=new Dictionary<Entity,HashSet<Entity>>();
 IEnumerable<Entity> TopologyNeighbors(Entity owner){
  if(changedOwnerEnds.TryGetValue(owner,out var ends))return ends;
  return DirectRefreshNeighbors(owner);
 }
 readonly List<Entity> expiredGuideScopes=new List<Entity>();
 void PruneRefreshScopes(){
  if(derivedGuideScopes.Count==0)return;
  expiredGuideScopes.Clear();
  foreach(var owner in derivedGuideScopes.Keys)
   if(!OwnerWorkPending(owner))expiredGuideScopes.Add(owner);
  foreach(var owner in expiredGuideScopes)derivedGuideScopes.Remove(owner);
  expiredGuideScopes.Clear();
 }
 void ScopeTopologyGuides(HashSet<Entity> affected){
  foreach(var owner in affected){
   if(!IsRoad(owner)||userWork.Contains(owner))continue;
   var allowed=new HashSet<Entity>();
   if(topologyDirty.Contains(owner))foreach(var node in TopologyNeighbors(owner))allowed.Add(node);
   foreach(var node in DirectRefreshNeighbors(owner))if(topologyDirty.Contains(node))allowed.Add(node);
   if(derivedGuideScopes.TryGetValue(owner,out var prior))allowed.UnionWith(prior);
   derivedGuideScopes[owner]=allowed;
   TestTrace.Event("REFRESH_ENDPOINT_SCOPE",$"owner={owner} nodes={string.Join(",",allowed)}");
  }
 }
 bool DerivedEndpointAllowed(Entity node,Entity source){
  if(source==Entity.Null||!derivedGuideScopes.TryGetValue(source,out var allowed)||allowed.Contains(node))return true;
  TestTrace.Count("refresh.unchangedEndpointSkipped");return false;
 }
 static bool SameEndpoint(OwnerShape a,OwnerShape b,bool start){
  var x=start?a.StartSurface:a.EndSurface;var y=start?b.StartSurface:b.EndSurface;
  if(x.Count!=y.Count)return false;
  for(int i=0;i<x.Count;i++)if(!RefreshPolicy.SameNodeSurface(x[i],y[i]))return false;
  var xe=start?a.StartEdges:a.EndEdges;var ye=start?b.StartEdges:b.EndEdges;
  if(xe.Count!=ye.Count)return false;
  for(int i=0;i<xe.Count;i++)if(!Geometry.SameCurve(xe[i],ye[i]))return false;
  if(!Geometry.SameCurve(EndpointRefreshPolicy.Curve(a.RoadCurve,start),EndpointRefreshPolicy.Curve(b.RoadCurve,start)))return false;
  int index=start?1:2;
  return SameCompositionShapes(new List<CompositionShape>{a.Compositions[index]},new List<CompositionShape>{b.Compositions[index]})&&
   RefreshPolicy.SameLanes(EndpointRefreshPolicy.Lanes(a.Lanes,a.RoadCurve,start),EndpointRefreshPolicy.Lanes(b.Lanes,b.RoadCurve,start),a.Rules,b.Rules);
 }
 void RememberChangedEnds(Entity owner,OwnerShape before,OwnerShape after,bool both=false){
  if(!EntityManager.HasComponent<Edge>(owner))return;
  var edge=EntityManager.GetComponentData<Edge>(owner);var ends=new HashSet<Entity>();
  bool all=both||before.Start!=after.Start||before.End!=after.End||before.Lanes.Count!=after.Lanes.Count||before.Prefab!=after.Prefab||!before.Connections.SetEquals(after.Connections)||
   !SameCompositionShapes(new List<CompositionShape>{before.Compositions[0]},new List<CompositionShape>{after.Compositions[0]});
  if(all||!SameEndpoint(before,after,true))ends.Add(edge.m_Start);
  if(all||!SameEndpoint(before,after,false))ends.Add(edge.m_End);
  // Retain every changed end across the debounce window, not just the last wave.
  if(!before.Connections.SetEquals(after.Connections))ends.UnionWith(before.Connections);
  if(topologyDirty.Contains(owner)){
   if(changedOwnerEnds.TryGetValue(owner,out var previous))ends.UnionWith(previous);
   else {ends.Add(edge.m_Start);ends.Add(edge.m_End);}
  }
  changedOwnerEnds[owner]=ends;
 }
}}
