using System.Collections.Generic;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 // Pure boundary recognition shared by segment paint and node seam callers.
 internal static class RoadBoundaryPolicy {
  internal static bool Separated(float a,float b,IReadOnlyList<float2> medians){
   if(medians==null)return false;float lo=math.min(a,b),hi=math.max(a,b);
   foreach(var median in medians)if(median.y-median.x>=.25f&&median.x>lo+.05f&&median.y<hi-.05f)return true;
   return false;
  }
 }
}
