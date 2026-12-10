using Colossal.Mathematics;
using Unity.Mathematics;
using Game.Tools;
namespace RoadStyleIntoKorea {
 internal static class ParallelSafety {
  internal static bool Course(Bezier4x3 c){
   if(!math.all(math.isfinite(c.a))||!math.all(math.isfinite(c.b))||
      !math.all(math.isfinite(c.c))||!math.all(math.isfinite(c.d)))return false;
   if(math.distancesq(c.a.xz,c.d.xz)<.00249f)return false;
   float length=Colossal.Mathematics.MathUtils.Length(c);
   return math.isfinite(length)&&length>=.0499f&&length<=1024;
  }
  internal static bool Fresh(TempFlags flags,bool original,bool claimed){
   const TempFlags conflict=TempFlags.Delete|TempFlags.Replace|TempFlags.Combine|TempFlags.Cancel|
    TempFlags.Modify|TempFlags.Upgrade|TempFlags.Duplicate|TempFlags.Regenerate;
   return !original&&!claimed&&(flags&TempFlags.Create)!=0&&(flags&conflict)==0;
  }
  internal static bool Preserve(TempFlags flags)=>(flags&(TempFlags.Delete|TempFlags.Replace|TempFlags.Combine|TempFlags.Cancel|TempFlags.Upgrade|TempFlags.Duplicate))==0;
  internal static bool Remove(TempFlags flags)=> (flags&TempFlags.Delete)!=0&&
   (flags&(TempFlags.Create|TempFlags.Combine|TempFlags.Replace|TempFlags.Cancel|TempFlags.Upgrade))==0;
  internal static bool Group(bool self,bool reciprocal,bool sameAsset,int count)
   =>self&&reciprocal&&sameAsset&&count>0&&count<=64;
  internal static bool Exclusive(bool created,bool hasOwnEdge,bool otherEdge)=>!otherEdge&&(created||hasOwnEdge);
  internal static bool CanClear(int stage)=>stage==1||stage==3;
 }
}
