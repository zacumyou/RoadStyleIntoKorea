using Unity.Mathematics;
namespace RoadStyleIntoKorea {internal static class LoadBudgetPolicy {
 internal static int PreparationBudget(bool loading)=>loading?8:2;
 internal static int AdmissionCount(int queued,float frameSeconds)=>math.min(math.max(0,12-queued),frameSeconds>.0334f?1:frameSeconds>.02f?2:4);
 // Admission does not execute geometry. Keep a bounded ready backlog even when
 // the previous frame was slow; the selected shared CPU budget limits execution.
 internal static int RestoreAdmissionCount(int queued,bool loading=false)=>math.min(math.max(0,(loading?32:12)-queued),loading?8:4);
 internal static bool VisibleAdmission(int queued,float sinceEdit,bool loading=false)=>queued<(loading?32:12)&&sinceEdit>=.15f;
 internal static float FrameBudget(float frameSeconds)=>frameSeconds>.0334f?1f:frameSeconds>.02f?2f:3f;
 internal static bool HasTime(double elapsed,float frameSeconds)=>elapsed<FrameBudget(frameSeconds);
 // Restoration is a finite backlog, not a live-edit throttle. Subtract our
 // previous work from frame time before estimating available CPU headroom.
 internal static float RestoreBudget(float frameSeconds,float previousWorkMs,bool loading=false)=>
  loading?20f:math.clamp(33.3f-math.max(0,frameSeconds*1000-previousWorkMs),2f,8f);
 internal static bool ManualDependency(int mask)=>(mask&(1|2|4|16))!=0;
 internal const float PavingFingerprintWaitSeconds=2;
 internal static bool AwaitPavingFingerprint(int work,bool waiting)=>work==8&&waiting;
 internal static bool PavingDependency(int mask,bool queued,bool preparing)=>queued||preparing||(mask&8)!=0;
 internal static float Delay(float distanceSquared,float frameSeconds){
  float delay=distanceSquared<=150*150?.02f:distanceSquared<=500*500?.15f:5f;
  return math.max(delay,frameSeconds>.05f?1f:frameSeconds>.0334f?.40f:frameSeconds>.025f?.10f:0);
 }
 internal static bool CanAdmit(float distanceSquared,float frameSeconds,float elapsed,float sinceEdit)=>
  sinceEdit>=2f&&(distanceSquared<=500*500||frameSeconds<=.0334f)&&elapsed>=Delay(distanceSquared,frameSeconds);
 internal static int First(int mask){int main=mask&7;if(main!=0)return main;int paint=mask&~(32|8|128);if(paint!=0)return paint&-paint;if((mask&32)!=0)return 32;return mask&-mask;}
}}

