using System.Collections.Generic;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 internal static class NodeSideRoadPolicy {
  internal static bool Exterior(List<float3> strips,bool right,float outside,out float lo,out float hi,out float top){
   lo=float.MaxValue;hi=float.MinValue;top=float.MinValue;
   // Grow only a contiguous strip from the road exterior, never bridge a car lane.
   strips.Sort((a,b)=>a.x.CompareTo(b.x));

   for(int i=0;i<strips.Count;i++){
    var strip=strips[right?strips.Count-1-i:i];
    if(hi==float.MinValue){if(right?strip.y<outside-.65f:strip.x>outside+.65f)return false;lo=strip.x;hi=strip.y;}
    else {if(right?strip.y<lo-.05f:strip.x>hi+.05f)break;lo=math.min(lo,strip.x);hi=math.max(hi,strip.y);}
    top=math.max(top,strip.z);
   }
   return hi-lo>=.5f;
  }
 }
}
