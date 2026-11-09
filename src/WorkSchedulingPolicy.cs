namespace RoadStyleIntoKorea {
 internal static class WorkSchedulingPolicy {
  // With main work queued, reserve every third frame for it before optional
  // guide/auxiliary work. Native readiness guards still apply to every category.
  internal static bool GuidesFirst(int frame,bool mainQueued)=>!mainQueued||frame%3==0;
  internal static bool AuxiliaryFirst(int frame,bool mainQueued)=>!mainQueued||frame%3==1;
  internal static bool CanStart(int active,bool alreadyActive,bool user,bool loading=false)=>alreadyActive||active<(loading?16:user?9:8);
  internal static bool KeepPartial(int current,int requested,bool user)=>
   !user&&(current==4||current==8)&&requested!=0&&current!=requested;
 }
}
