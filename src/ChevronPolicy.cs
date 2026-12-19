using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 internal static class ChevronPolicy {
  // Keep the first four persisted IDs. Pair each brush with its LED variant.
  internal const int BrushCount=8;
  internal static int Next(int brush)=>brush<4?brush+4:(brush+1)%4;
  internal static int Resolve(int brush,float3 a,float3 b,bool reverse)=>
   (brush&3)==0?(brush&4)+Auto(a,b,reverse):brush;
  // Equal margins at both ends avoid duplicate signs on adjacent segments.
  internal static int Count(float length)=>math.clamp((int)math.round(length/12f),1,128);
  internal static int Slot(float fraction,int count)=>math.clamp((int)(fraction*count),0,count-1);
  internal static float Station(float length,int count,int index)=>length*((index+.5f)/count);
  // The imported panel front faces local +Z. Face single panels upstream;
  // the V assembly's bisector points toward the roadway from either verge.
  internal static quaternion Orientation(float3 travel,float3 towardRoad,bool doubleSided){
   var facing=doubleSided?towardRoad:-travel;
   facing.y=0;
   travel.y=0;
   return quaternion.LookRotationSafe(math.normalizesafe(facing,math.normalizesafe(-travel,new float3(0,0,1))),new float3(0,1,0));
  }
  internal static int Auto(float3 a,float3 b,bool reverse){
   var u=math.normalizesafe(a.xz);var v=math.normalizesafe(b.xz);
   float turn=(u.y*v.x-u.x*v.y)*(reverse?-1:1);
   return math.abs(turn)<.025f?3:turn>0?2:1;
  }
 }
}
