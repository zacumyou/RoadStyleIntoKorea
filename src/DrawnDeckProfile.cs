using System;
using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 internal static class DrawnDeckProfile {
  internal static bool TryLaneHeight(Geometry.Arc lane,float half,float3 p,bool ownEdge,bool limitEnds,out float height){
   height=0;
   float vertical=ownEdge?float.MaxValue:.6f;
   if(!lane.MayBeNear(p,half+.02f,vertical+.02f))return false;
   float t=lane.Nearest(p);var q=Geometry.Position(lane.Curve,t);
   if(math.abs(q.y-p.y)>vertical||math.distancesq(q.xz,p.xz)>half*half)return false;
   if(limitEnds&&!WithinLaneEnds(lane.Curve,t,p,q))return false;
   height=q.y;return true;
  }
  internal static float? NativeMarkHeight(List<(Geometry.Arc Arc,float Half)> marks,float3 point){
   float best=float.PositiveInfinity;
   float? height=null;
   foreach(var mark in marks){
    if(!TryLaneHeight(mark.Arc,mark.Half,point,false,true,out float y))continue;
    float delta=math.abs(y-point.y);
    if(delta<best){best=delta;height=y;}
   }
   return height;
  }

  static bool WithinLaneEnds(Bezier4x3 curve,float t,float3 point,float3 nearest){
   if(t>.0001f&&t<.9999f)return true;
   var forward=math.normalizesafe(Geometry.Tangent(curve,t).xz);
   float along=math.dot(point.xz-nearest.xz,forward);
   return t<=.0001f?along>=-.025f:along<=.025f;
  }
  // Follow a connected deck from the clicked level. A missing surface breaks the
  // run and resets the height seed, so the stroke cannot bridge an empty span.
  internal static IEnumerable<int> Collect(Bezier4x3 curve,Func<float3,float?> height,List<Bezier4x3> visible){
   var arc=new Geometry.Arc(curve);
   int count=math.max(1,(int)math.ceil(arc.Length/.25f));
   var samples=new float2[count+1];
   float offset=0;
   bool incomplete=false;
   for(int i=0;i<=count;i++){
    float t=arc.T(arc.Length*i/count);
    var p=Geometry.Position(curve,t);
    var y=height(p+new float3(0,offset,0));
    samples[i]=new float2(t,y??float.NaN);
    if(y.HasValue)offset=y.Value-p.y;else {offset=0;incomplete=true;}
    if((i&31)==31)yield return 0;
   }
   // A seam can interrupt tracking on a crest. Recover the other side
   // from its verified deck samples without ever filling unproven space.
   if(incomplete){
    bool anchored=false;offset=0;
    for(int i=count;i>=0;i--){
     var sample=samples[i];var p=Geometry.Position(curve,sample.x);
     if(!math.isfinite(sample.y)&&(anchored||i==count)){
      var y=height(p+new float3(0,offset,0));
      if(y.HasValue){sample.y=y.Value;samples[i]=sample;}
     }
     anchored=math.isfinite(sample.y);offset=anchored?sample.y-p.y:0;
     if((i&31)==31)yield return 0;
    }
   }
   if(incomplete){
    // One missed quarter-metre probe can be a triangle seam. Require support
    // and matching grades on both sides; never extrapolate an open end.
    for(int i=2;i+2<samples.Length;i++)if(!math.isfinite(samples[i].y)){
     var a=samples[i-2];var b=samples[i-1];var c=samples[i+1];var d=samples[i+2];
     if(!math.all(math.isfinite(new float4(a.y,b.y,c.y,d.y))))continue;
     float bridge=c.y-b.y;
     if(math.abs(bridge)>.25f||math.abs(bridge-2*(b.y-a.y))>.06f||math.abs(bridge-2*(d.y-c.y))>.06f)continue;
     samples[i].y=(b.y+c.y)*.5f;
    }
   }
   int start=0;
   for(int i=0;i<=samples.Length;i++){
    if(i<samples.Length&&math.isfinite(samples[i].y))continue;
    if(i-start>=2)FitRun(curve,samples,start,i-1,visible);
    start=i+1;
   }
   yield return 0;
  }

  static float HeightAt(float2[] samples,int lo,int hi,float t){
   while(hi-lo>1){
    int mid=lo+(hi-lo)/2;
    if(samples[mid].x<t)lo=mid;else hi=mid;
   }
   var a=samples[lo];var b=samples[hi];
   return math.lerp(a.y,b.y,math.unlerp(a.x,b.x,t));
  }

  static void FitRun(Bezier4x3 curve,float2[] samples,int first,int last,List<Bezier4x3> visible){
   var a=samples[first];var d=samples[last];
   if(d.x<=a.x)return;
   var section=Geometry.Cut(curve,a.x,d.x);
   float p=HeightAt(samples,first,last,math.lerp(a.x,d.x,1f/3));
   float q=HeightAt(samples,first,last,math.lerp(a.x,d.x,2f/3));
   var fit=DrawnLinePolicy.FitHeights(section,a.y,p,q,d.y);
   for(int i=first+1;i<last;i++){
    var sample=samples[i];float u=math.unlerp(a.x,d.x,sample.x);
    if(math.abs(Geometry.Position(fit,u).y-sample.y)<=.04f)continue;
    int mid=first+(last-first)/2;
    FitRun(curve,samples,first,mid,visible);
    FitRun(curve,samples,mid,last,visible);
    return;
   }
   visible.Add(fit);
  }
 }
}
