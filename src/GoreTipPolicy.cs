using System;
using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 internal static class GoreTipPolicy {
  internal static bool ClearOfReplacement(Bezier4x3 native,float3 point,List<Geometry.Arc> joins,Geometry.Arc source){
   float3? tangent=null;
   foreach(var join in joins){
    if(!join.MayBeNear(point,.16f,.45f))continue;
    float t=join.Nearest(point);var delta=point-Geometry.Position(join.Curve,t);
    if(math.abs(delta.y)>=.45f||math.lengthsq(delta.xz)>=.16f*.16f)continue;
    if(!tangent.HasValue)tangent=Geometry.Tangent(native,source.Nearest(point));
    if(math.abs(math.dot(tangent.Value,Geometry.Tangent(join.Curve,t)))>.94f)return false;
   }
   return true;
  }

  internal static bool Match(Bezier4x3 first,Bezier4x3 second,out bool firstStart,out bool secondStart){
   firstStart=secondStart=false;float nearest=.12f*.12f;bool found=false;
   for(int i=0;i<2;i++)for(int j=0;j<2;j++){
    var a=i==0?first.a:first.d;var b=j==0?second.a:second.d;
    float gap=math.distancesq(a.xz,b.xz);
    if(gap>nearest||math.abs(a.y-b.y)>.15f)continue;
    var intoA=math.normalizesafe(Geometry.Tangent(first,i).xz)*(i==0?1:-1);
    var intoB=math.normalizesafe(Geometry.Tangent(second,j).xz)*(j==0?1:-1);
    float opening=math.dot(intoA,intoB);
    if(opening<.60f||opening>.988f)continue;
    nearest=gap;firstStart=i==0;secondStart=j==0;found=true;
   }
   return found;
  }

  internal static int Tail(List<Bezier4x3> parts,float3 tip,bool atStart){
   int closest=-1;float best=1.30f*1.30f;
   for(int i=0;i<parts.Count;i++){
    var point=atStart?parts[i].a:parts[i].d;
    float distance=math.distancesq(point,tip);
    if(distance<best){best=distance;closest=i;}
   }
   return closest;
  }

  internal static bool JoinRun(Bezier4x3 part,bool tipAtStart,List<Geometry.Arc> joins,
    Func<float3,bool> clear,out Bezier4x3 connector){
   connector=default;
   var start=tipAtStart?part.d:part.a;
   var heading=Geometry.Tangent(part,tipAtStart?1:0)*(tipAtStart?-1:1);
   float best=.35f;bool found=false;
   foreach(var join in joins)for(int i=0;i<2;i++){
    var end=i==0?join.Curve.a:join.Curve.d;var delta=start-end;
    float length=math.length(delta);
    if(length<.03f||length>=best||math.abs(delta.y)>.12f)continue;
    var forward=Geometry.Tangent(join.Curve,i)*(i==0?-1:1);
    if(math.dot(forward,heading)<.96f||math.dot(delta/length,heading)<.55f)continue;
    bool valid=true;
    for(int k=0;k<=8;k++)if(!clear(math.lerp(end,start,k/8f))){valid=false;break;}
    if(!valid)continue;
    connector=Geometry.Line(end,start);best=length;found=true;
   }
   return found;
  }

  internal static bool Close(Bezier4x3 first,bool firstStart,Bezier4x3 second,bool secondStart,
    Func<float3,bool> clear,Func<Bezier4x3,bool> acceptTail,out Bezier4x3 trimFirst,out Bezier4x3 trimSecond,out Bezier4x3 cap){
   trimFirst=first;trimSecond=second;cap=default;
   var a=new Geometry.Arc(firstStart?Geometry.Reverse(first):first);
   var b=new Geometry.Arc(secondStart?Geometry.Reverse(second):second);
   // Search nearest first, spending more samples only when a native point
   // sits too close to a lane. Never replace a long run to close the tip.
   const int steps=6;const float step=.125f;
   for(int sum=0;sum<=steps*2;sum++)for(int i=math.max(0,sum-steps);i<=math.min(steps,sum);i++){
    float da=i*step,db=(sum-i)*step;
    float endA=a.Length-da,endB=b.Length-db;
    if(endA<.07f||endB<.07f)continue;
    var x=a.At(endA);var y=b.At(endB);
    float gap=math.distance(x,y);
    if(gap<.04f||gap>.80f||math.abs(x.y-y.y)>.17f)continue;
    var link=Geometry.Line(x,y);
    int samples=math.max(4,(int)math.ceil(gap/.06f));bool safe=true;
    for(int k=0;k<=samples;k++)if(!clear(math.lerp(x,y,k/(float)samples))){safe=false;break;}
    if(!safe||!acceptTail(link)||
       da>.001f&&!acceptTail(a.Slice(endA,a.Length))||
       db>.001f&&!acceptTail(b.Slice(endB,b.Length)))continue;
    cap=link;trimFirst=a.Slice(0,endA);trimSecond=b.Slice(0,endB);
    if(firstStart)trimFirst=Geometry.Reverse(trimFirst);
    if(secondStart)trimSecond=Geometry.Reverse(trimSecond);
    return true;
   }
   return false;
  }
 }
}
