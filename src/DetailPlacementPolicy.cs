using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 internal static class DetailPlacementPolicy {
  internal static float Width(int kind)=>kind==9?.30f:1.80f;
  internal static float4 Tint(bool valid,bool snapped)=>!valid?new float4(1,.3f,.2f,.8f):snapped?new float4(1,.55f,.10f,.90f):new float4(.1f,.85f,1,.8f);
  internal static bool Adjacent(float saved,int other,int kind,float min,float max,ref float offset){
   if(other==kind||(other!=9&&other!=10))return false;
   float spacing=(Width(kind)+Width(other))*.5f,half=Width(kind)*.5f;
   float best=math.abs(offset-saved)<spacing?spacing+.0001f:.5f,result=offset;bool found=false;
   for(int side=-1;side<=1;side+=2){
    float x=saved+side*spacing,d=math.abs(x-offset);
    if(x<min+half-.0001f||x>max-half+.0001f||d>best)continue;
    found=true;best=d;result=x;
   }
   offset=result;return found;
  }
  internal static bool Continue(bool reverse,float previousSide,float inset,float min,float max,float half,out float next){
   float side=math.sign(min+max);
   next=side>0?max-inset:min+inset;
   return side!=0&&side==(reverse?-previousSide:previousSide)&&next>=min+half-.001f&&next<=max-half+.001f;
  }
 }
}
