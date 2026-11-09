using System.Collections.Generic;
using Unity.Entities;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 readonly Dictionary<Entity,OuterRoadAnalysis> outerRoadAnalysis=new Dictionary<Entity,OuterRoadAnalysis>();
 OuterRoadAnalysis RoadEdgeAnalysis(Entity owner,List<Entity> lanes){using(TestTrace.Measure("Analysis.OuterRoadSnapshot")){
  var input=new List<OuterRoadAnalysis.Input>(lanes.Count);foreach(var lane in lanes)input.Add(new OuterRoadAnalysis.Input{Index=lane.Index,Version=lane.Version,Curve=CurveOf(lane),Width=Width(lane)});
  var center=CurveOf(owner);
  if(outerRoadAnalysis.TryGetValue(owner,out var value)&&value.Matches(center,input)){TestTrace.Count("analysis.outerRoadHit");return value;}
  using(TestTrace.Measure("Analysis.OuterRoadBuild"))value=new OuterRoadAnalysis(center,input);
  if(outerRoadAnalysis.Count>=2048&&!outerRoadAnalysis.ContainsKey(owner)){outerRoadAnalysis.Clear();TestTrace.Count("analysis.outerRoadEviction");}
  outerRoadAnalysis[owner]=value;TestTrace.Count("analysis.outerRoadMiss");return value;
 }}
}}
