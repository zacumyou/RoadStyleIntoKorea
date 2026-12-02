using System.Diagnostics;
namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  long laneCreateTicks,objectCreateTicks,laneSetupTicks,objectSetupTicks,readyCalls,readyProbes,readyBlocks;
  int registrationPeak,guideBatches,batchedLanes,createdLanes,createdObjects,learnedDecalLayouts,registrationInspected,registrationRepairs,registrationSpatialEdits;
  long PaintTimestamp(){
#if RSIK_DIAGNOSTICS
   if(progressiveLoad&&TestTrace.Active)return Stopwatch.GetTimestamp();
#endif
   return 0;
  }
  [Conditional("RSIK_DIAGNOSTICS")]
  void CountCreation(long start,long created,bool lane,bool learned=false,int count=1){
   if(start==0||created==0)return;
   long setup=Stopwatch.GetTimestamp()-created;
   if(lane){createdLanes+=count;if(count>1){guideBatches++;batchedLanes+=count;}laneCreateTicks+=created-start;laneSetupTicks+=setup;}
   else{createdObjects++;objectCreateTicks+=created-start;objectSetupTicks+=setup;if(learned)learnedDecalLayouts++;}
  }
  [Conditional("RSIK_DIAGNOSTICS")]
  void CountReadiness(int probes,bool blocked){
   if(!progressiveLoad||!TestTrace.Active)return;
   readyCalls++;readyProbes+=probes;if(blocked)readyBlocks++;
  }
  [Conditional("RSIK_DIAGNOSTICS")]
  void CountRegistration(int queued,int inspected,int repairs,int spatialEdits){
   if(progressiveLoad){registrationPeak=System.Math.Max(registrationPeak,queued);registrationInspected+=inspected;registrationRepairs+=repairs;registrationSpatialEdits+=spatialEdits;}
  }
  void ResetPaintTrace(){
   laneCreateTicks=objectCreateTicks=laneSetupTicks=objectSetupTicks=readyCalls=readyProbes=readyBlocks=0;
   registrationPeak=guideBatches=batchedLanes=createdLanes=createdObjects=learnedDecalLayouts=registrationInspected=registrationRepairs=registrationSpatialEdits=0;
  }
  [Conditional("RSIK_DIAGNOSTICS")]
  void ReportPaintTrace(){
   double ms=1000d/Stopwatch.Frequency;
   TestTrace.Event("LOAD_PAINT_ENTITIES",$"lanes={createdLanes} guideBatches={guideBatches} batchedLanes={batchedLanes} objects={createdObjects} newDecalLayouts={learnedDecalLayouts} laneCreateMs={laneCreateTicks*ms:F3} laneInitMs={laneSetupTicks*ms:F3} objectCreateMs={objectCreateTicks*ms:F3} objectInitMs={objectSetupTicks*ms:F3} readinessChecks={readyCalls} paintProbes={readyProbes} blockedChecks={readyBlocks} registrationQueuePeak={registrationPeak} registrationQueueAtVisualFinish={paintRegistration.Count} treeInspections={registrationInspected} repairs={registrationRepairs} treeEdits={registrationSpatialEdits}");
  }
 }
}
