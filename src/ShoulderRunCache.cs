using System.Collections.Generic;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 bool shoulderWorkInvalid;
 readonly Dictionary<long,ShoulderRun> shoulderRuns=new Dictionary<long,ShoulderRun>();
 IEnumerable<Entity> ShoulderNeighbors(Entity owner){
  yield return owner;
  if(LineRoad(owner)){
   var edge=EntityManager.GetComponentData<Edge>(owner);
   yield return edge.m_Start;yield return edge.m_End;
  }else if(LineNode(owner)){
   var roads=EntityManager.GetBuffer<ConnectedEdge>(owner,true);
   for(int i=0;i<roads.Length;i++)yield return roads[i].m_Edge;
  }
 }
 // A topology flush changes the decoded world curves without changing the
 // saved group IDs. Invalidate once after the Move It batch, not per pointer frame.
 void RefreshMovedShoulders(HashSet<Entity> changed){
  if(shoulderRuns.Count==0)return;
  foreach(var owner in changed){
   if(shoulderRuns.Count==0)break;
   if(!ownerFillGroups.TryGetValue(owner,out var groups))continue;
   DropShoulderRun(groups.First);
   if(groups.Extra!=null)foreach(var group in groups.Extra)DropShoulderRun(group);
  }
 }
 void DropShoulderRun(long group){
  if(!shoulderRuns.TryGetValue(group,out var run))return;
  if(drawnWork!=null&&run.Owners.Contains(drawnWorkOwner))shoulderWorkInvalid=true;
  foreach(var id in run.Start.Keys)shoulderRuns.Remove(id);
  foreach(var owner in run.Owners)if(Live(owner))manualDirty.Add(owner);
 }
 void InvalidateShoulderRuns(Entity owner){
  if(shoulderRuns.Count==0)return;
  foreach(var near in ShoulderNeighbors(owner)){
   if(!ownerFillGroups.TryGetValue(near,out var groups))continue;
   DropShoulderRun(groups.First);
   if(groups.Extra!=null)foreach(var id in groups.Extra)DropShoulderRun(id);
  }
 }
 IEnumerable<List<float2>> ContinuousShoulderBands(FillRegion seed,float spacing,bool mirror,float angle,float width){
  var head=seed.Edges[0];long group=head.Fill;
  bool SameStyle(FillEdge e)=>e.Mode==2&&e.Mirror==mirror&&e.Angle==angle&&e.Spacing==spacing;
  bool cacheable=group!=0&&SameStyle(head);
  ShoulderRun run=null;
  if(!cacheable||!shoulderRuns.TryGetValue(group,out run)){
   // Resolve only owners touching this run. Reuse reconstructed boundaries during both walks.
   var lookup=new Dictionary<Entity,List<FillRegion>>();
   IEnumerable<FillRegion> Candidates(FillRegion r){
    foreach(var owner in ShoulderNeighbors(r.Edges[0].Owner)){
     if(!lookup.TryGetValue(owner,out var list)){
      lookup[owner]=list=new List<FillRegion>();
      if(owner==head.Owner)list.Add(seed);
      if(IsLiveFillOwner(owner)){
       var groups=new Dictionary<long,List<FillEdge>>();
       foreach(var e in FillEdges(new[]{owner})){
        if(!e.Shoulder||e.Fill==0||e.Fill==group||!SameStyle(e))continue;
        if(!groups.TryGetValue(e.Fill,out var edges))groups[e.Fill]=edges=new List<FillEdge>();
        edges.Add(e);
       }
       foreach(var edges in groups.Values)
        if(RestoreShoulder(edges,list)&&!SupportedNodeFill(list[list.Count-1]))list.RemoveAt(list.Count-1);
      }
     }
     foreach(var item in list)yield return item;
    }
   }
   run=ShoulderRun.Build(seed,Candidates,spacing,mirror,angle);
   if(cacheable)foreach(var id in run.Start.Keys)shoulderRuns[id]=run;
  }
  return ShoulderBands(seed,spacing,mirror,angle,width,run.Start[group]*run.Scale,run.Scale);
 }
}}
