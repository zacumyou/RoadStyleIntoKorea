using System;
using System.Collections.Generic;

namespace RoadStyleIntoKorea {
 internal static class LocalRoadRestore {
  internal const int OwnerLimit=64;
  internal const int OwnersPerFrame=8;
  internal static int AfterCenter(int mask)=>mask&~1;
  // Include the entire ordered set of native inputs, never a hash or fuzzy curve.
  internal static bool Same(List<object> before,List<object> after){
   if(before==null||after==null||before.Count!=after.Count)return false;
   for(int i=0;i<before.Count;i++)if(!Equals(before[i],after[i]))return false;
   return true;
  }
 }
}
