using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {public partial class StyleSystem {
 List<GuideCandidate> ResolveGuideRoutes(Entity node,float3 position,List<GuideChoice> selected,List<GuideCandidate> available){
  var resolved=new List<GuideCandidate>(selected.Count);
  if(available.Count==0)return resolved;
  var byRoute=new Dictionary<(Entity,int,Entity,int),GuideCandidate>();
  foreach(var candidate in available){
   if(!candidate.Route.HasRoute)continue;
   var key=candidate.Route.Route;
   if(byRoute.ContainsKey(key))byRoute[key]=null;else byRoute.Add(key,candidate);
  }
  var choices=EntityManager.GetBuffer<GuideChoice>(node);
  var emitted=new HashSet<GuideCandidate>();
  var seen=new HashSet<(Entity,int,Entity,int)>();
  foreach(var selection in selected)if(selection.HasRoute&&!seen.Add(selection.Route))byRoute[selection.Route]=null;
  for(int i=0;i<selected.Count;i++){
   var choice=selected[i];if(choice.CleanupOnly||choice.StoredRoute&&!choice.HasRoute)continue;
   GuideCandidate match=null;
   if(choice.HasRoute&&!byRoute.TryGetValue(choice.Route,out match))continue;
   if(match==null){
    foreach(var candidate in available){
     if(choice.HasRoute&&!candidate.Route.Route.Equals(choice.Route))continue;
     if(!GuidePolicy.Pair(candidate.Source.a-position,candidate.Source.d-position,choice.Start,choice.End))continue;
     if(match!=null){match=null;break;}match=candidate;
    }
   }
   if(match==null)continue;
   if(emitted.Add(match))resolved.Add(match);
   var updated=match.Route;updated.Start=match.Source.a-position;updated.End=match.Source.d-position;
   if(!choice.Route.Equals(updated.Route)||!choice.Start.Equals(updated.Start)||!choice.End.Equals(updated.End))choices[i]=updated;
  }
  return resolved;
 }
}}
