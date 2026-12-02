using System.Collections.Generic;
using System.Diagnostics;
using Unity.Entities;

namespace RoadStyleIntoKorea {
#if RSIK_DIAGNOSTICS
 internal partial struct CrosswalkIntersections {
  [System.ThreadStatic] internal static long Lookups,LookupHits;
  static partial void ObserveLookup(int slot,bool hit){Lookups++;if(hit)LookupHits++;}
 }
#endif
 public partial class StyleSystem {
#if RSIK_DIAGNOSTICS
  long loadCrossingLookups,loadCrossingHits;
#endif
  [Conditional("RSIK_DIAGNOSTICS")]
  void StartCrossingTrace(){
#if RSIK_DIAGNOSTICS
   loadCrossingLookups=CrosswalkIntersections.Lookups;loadCrossingHits=CrosswalkIntersections.LookupHits;
#endif
  }
  sealed class SurfaceCounts {
   internal int RoadReads,RoadBuilds,WalkReads,WalkBuilds,WalkMerges;
   internal int Centers,Edges,Joins,JoinBuilds;
   internal void Add(SurfaceCounts row){
    RoadReads+=row.RoadReads;RoadBuilds+=row.RoadBuilds;
    WalkReads+=row.WalkReads;WalkBuilds+=row.WalkBuilds;WalkMerges+=row.WalkMerges;
    Centers+=row.Centers;Edges+=row.Edges;Joins+=row.Joins;JoinBuilds+=row.JoinBuilds;
   }
   public override string ToString()=>$"roadReads={RoadReads} roadBuilds={RoadBuilds} walkReads={WalkReads} walkInputScans={WalkBuilds} walkMerges={WalkMerges} centers={Centers} edges={Edges} joinRequests={Joins} joinBuilds={JoinBuilds}";
  }
  readonly Dictionary<Entity,SurfaceCounts> restoreSurfaceCounts=new Dictionary<Entity,SurfaceCounts>();
  SurfaceCounts SurfaceRow(Entity owner){
   if(!restoreSurfaceCounts.TryGetValue(owner,out var row))restoreSurfaceCounts.Add(owner,row=new SurfaceCounts());
   return row;
  }
  [Conditional("RSIK_DIAGNOSTICS")]
  void NoteSurfaceLookup(Entity owner,bool road,bool hit){
   if(!progressiveLoad||!TestTrace.Active)return;
   var row=SurfaceRow(owner);
   if(road){row.RoadReads++;if(!hit)row.RoadBuilds++;}
   else{row.WalkReads++;if(!hit)row.WalkBuilds++;}
  }
  [Conditional("RSIK_DIAGNOSTICS")]
  void NoteWalkAssembly(Entity owner,bool reused){
   if(!reused&&progressiveLoad&&TestTrace.Active)SurfaceRow(owner).WalkMerges++;
  }
  [Conditional("RSIK_DIAGNOSTICS")]
  void NoteJunctionSurface(Entity owner,bool? center,bool reused){
   if(!progressiveLoad||!TestTrace.Active)return;
   var row=SurfaceRow(owner);row.Joins++;if(!reused)row.JoinBuilds++;
   if(center==true)row.Centers++;if(center==false)row.Edges++;
  }
  [Conditional("RSIK_DIAGNOSTICS")]
  void ReportRestoreSurfaces(){
#if RSIK_DIAGNOSTICS
   TestTrace.Event("LOAD_CROSSWALK_CACHE",$"owners={loadProgressTotal} lookups={CrosswalkIntersections.Lookups-loadCrossingLookups} hits={CrosswalkIntersections.LookupHits-loadCrossingHits}");
#endif
   var paired=new SurfaceCounts();int count=0,repeatWalk=0,repeatRoad=0,highest=-1;
   Entity busiest=Entity.Null;
   var roadBins=new int[5];var walkBins=new int[5];var joinBins=new int[5];
   foreach(var item in restoreSurfaceCounts){
    var row=item.Value;if(row.Centers==0||row.Edges==0)continue;
    count++;paired.Add(row);
    roadBins[System.Math.Min(4,row.RoadBuilds)]++;walkBins[System.Math.Min(4,row.WalkMerges)]++;joinBins[System.Math.Min(4,row.JoinBuilds)]++;
    if(row.WalkMerges>1)repeatWalk++;if(row.RoadBuilds>1)repeatRoad++;
    int work=row.RoadBuilds+row.WalkMerges+row.JoinBuilds;
    if(work>highest){highest=work;busiest=item.Key;}
   }
   TestTrace.Event("LOAD_JUNCTION_SURFACES",$"pairedNodes={count} {paired} repeatedRoadNodes={repeatRoad} repeatedWalkNodes={repeatWalk}");
   if(count>0)TestTrace.Event("LOAD_JUNCTION_SURFACES",$"buildBins=0,1,2,3,4plus roads={string.Join(",",roadBins)} walks={string.Join(",",walkBins)} joins={string.Join(",",joinBins)}");
   if(highest>=0)TestTrace.Event("LOAD_JUNCTION_SURFACES",$"mostBuildsOwner={busiest} {restoreSurfaceCounts[busiest]}");
   restoreSurfaceCounts.Clear();
  }
 }
}
