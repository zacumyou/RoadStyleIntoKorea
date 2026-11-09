using Unity.Mathematics;
using Colossal.Mathematics;
namespace RoadStyleIntoKorea {
 // Exterior empty/shoulder strips follow the actual connected driving lane,
 // not the composition sync knot for a different shoulder width.
 internal sealed class PavingNodeWarp {
  internal float Inner,Outer,MaxShift; internal float[] Targets;
  static float Cross(float2 a,float2 b)=>a.x*b.y-a.y*b.x;
  internal static PavingNodeWarp Create(Bezier4x3 left,Bezier4x3 right,NodeSurfaceSync sync,float inner,float outer,Bezier4x3 boundary){
   var result=new PavingNodeWarp{Inner=inner,Outer=outer,Targets=new float[33]};
   var boundaryPoints=new float3[129];
   for(int j=0;j<=128;j++)boundaryPoints[j]=Geometry.Position(boundary,j/128f);
   for(int i=0;i<=32;i++){
    float t=i/32f;var l=Geometry.Position(left,t);var r=Geometry.Position(right,t);var axis=r.xz-l.xz;
    float target=float.NaN;float best=float.MaxValue;float old=sync.Map(inner,t,left,right);
    for(int j=0;j<128;j++){
     var a=boundaryPoints[j];var b=boundaryPoints[j+1];var d=b.xz-a.xz;
     float det=Cross(axis,d);if(math.abs(det)<.000001f)continue;
     float x=Cross(a.xz-l.xz,d)/det,u=Cross(a.xz-l.xz,axis)/det;
     // Permit only a few centimetres of endpoint extrapolation from the offset curve.
     float epsilon=.04f/math.max(.01f,math.length(d));
     if(u<(j==0?-epsilon:0)||u>(j==127?1+epsilon:1)||x<0||x>1)continue;
     float score=math.abs(x-old);if(score<best){target=x;best=score;}
    }
    if(!math.isfinite(target))return null;
    float outside=sync.Map(outer,t,left,right);
    if((outside-target)*(outer-inner)<=0||math.abs(outside-target)*math.length(axis)<.1f)return null;
    float shift=math.abs(target-old)*math.length(axis);
    if(i==0&&shift>.5f)return null; // Do not capture a different carriageway.
    result.MaxShift=math.max(result.MaxShift,shift);result.Targets[i]=target;
   }
   return result;
  }
  internal float Map(float x,float t,Bezier4x3 left,Bezier4x3 right,NodeSurfaceSync sync){
   float a=sync.Map(Inner,t,left,right),b=sync.Map(Outer,t,left,right);
   float s=math.saturate(t)*32;int i=math.min(31,(int)s);
   float target=math.lerp(Targets[i],Targets[i+1],s-i);
   return math.lerp(target,b,math.saturate((x-a)/(b-a)));
  }
 }
}
