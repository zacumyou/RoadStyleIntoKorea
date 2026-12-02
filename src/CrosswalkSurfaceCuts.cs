using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 readonly CrosswalkCutCache crossingCutKey=new CrosswalkCutCache();
 List<Bounds1> CrosswalkSurfaceCuts(Entity lane,Bezier4x3 curve,List<Bounds1> cuts,float width){
  var road=CrossingRoad(lane,out _);if(road==Entity.Null)return cuts;
  var store=Mod.CrosswalkCuts;
  if(!UseWalkProof||store==null||cuts.Count>512)return CrosswalkSurfacePolicy.Cuts(curve,cuts,width,EdgeSidewalks(road));
  string key=crossingCutKey.Key(curve,width,cuts,ClipWalkFingerprint(road));
  if(store.TryRaw(key,out var bytes,out _)){
   TestTrace.Count("analysis.crossSurfaceHit");return CrosswalkCutCache.Decode(bytes);
  }
  var result=CrosswalkSurfacePolicy.Cuts(curve,cuts,width,EdgeSidewalks(road));
  CrosswalkCutCache.Store(store,key,result);TestTrace.Count("analysis.crossSurfaceMiss");return result;
 }
}}
