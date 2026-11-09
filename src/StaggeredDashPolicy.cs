using System.Collections.Generic;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {internal static class StaggeredDashPolicy {
 internal static int[] BoundarySlots(float[] sortedOffsets){var slots=new int[sortedOffsets.Length];int slot=0;float anchor=sortedOffsets.Length>0?sortedOffsets[0]:0;for(int i=1;i<sortedOffsets.Length;i++){if(math.abs(sortedOffsets[i]-anchor)>.25f){slot++;anchor=sortedOffsets[i];}slots[i]=slot;}return slots;}
 internal const float Period=6,Dash=3;
 internal static IEnumerable<float2> Ranges(float from,float to,float phase){
  if(!math.isfinite(from)||!math.isfinite(to)||!math.isfinite(phase)||to<=from)yield break;
  for(float at=math.floor((from-phase)/Period)*Period+phase;at<to;at+=Period){
   float lo=math.max(at,from),hi=math.min(at+Dash,to);if(hi-lo>.025f)yield return new float2(lo,hi);
  }
 }
}}
