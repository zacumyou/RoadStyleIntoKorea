using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 // Reflect in the road's transverse section, not a single world-space axis.
 internal static class ParallelPair {
  // At a two-road node both halves point from the edge into the seam.
  // Reverse and swap the far half so a single transverse fraction follows both.
  internal static bool Through(EdgeNodeGeometry a,EdgeNodeGeometry b,out EdgeGeometry deck){
   deck=default;
   if(a.m_MiddleRadius>0||b.m_MiddleRadius>0)return false;
   var l=a.m_Left.m_Left;var r=a.m_Right.m_Right;
   var u=Geometry.Reverse(b.m_Right.m_Right);var v=Geometry.Reverse(b.m_Left.m_Left);
   bool Meets(Bezier4x3 x,Bezier4x3 y)=>ParallelSafety.Course(x)&&ParallelSafety.Course(y)&&
    math.distancesq(x.d,y.a)<.0025f&&math.dot(Geometry.Tangent(x,1),Geometry.Tangent(y,0))>.5f;
   if(!Meets(l,u)||!Meets(r,v)||math.distancesq(l.d.xz,r.d.xz)<1)return false;
   deck.m_Start.m_Left=l;deck.m_Start.m_Right=r;
   deck.m_End.m_Left=u;deck.m_End.m_Right=v;
   return true;
  }
  internal static float Offset(float v)=>math.clamp(math.round(v*10f)/10f,-10,10);
  internal static bool Order(List<Bezier4x3> curves,out List<int> order){
   order=new List<int>();int first=-1;
   for(int i=0;i<curves.Count;i++){
    bool prev=false;
    for(int j=0;j<curves.Count;j++)if(i!=j&&math.distance(curves[i].a,curves[j].d)<.1f)prev=true;
    if(!prev){if(first>=0)return false;first=i;}
   }
   while(first>=0){
    order.Add(first);int next=-1;
    for(int i=0;i<curves.Count;i++)if(!order.Contains(i)&&math.distance(curves[first].d,curves[i].a)<.1f){
     if(next>=0)return false;next=i;
    }
    first=next;
   }
   return order.Count>0&&order.Count==curves.Count;
  }
  internal static bool Mirror(EdgeGeometry shape,Bezier4x3 curve,out Bezier4x3 opposite){
   float3 At(float3 p){
    float best=float.MaxValue;float3 result=default;
    void Half(Bezier4x3 l,Bezier4x3 r){
     float Score(float t){
      var a=Geometry.Position(l,t);var w=Geometry.Position(r,t)-a;
      float width=math.lengthsq(w.xz);if(width<.25f)return float.MaxValue;
      float f=math.dot(p.xz-a.xz,w.xz)/width;
      var q=a+w*f;float error=math.distancesq(p.xz,q.xz);
      if(error<best){best=error;result=p+w*(1-2*f);}
      return error;
     }
     float lo=0,hi=1;
     Score(0);Score(1);
     for(int i=0;i<20;i++){
      float a=math.lerp(lo,hi,1f/3),b=math.lerp(lo,hi,2f/3);
      if(Score(a)<Score(b))hi=b;else lo=a;
     }
    }
    Half(shape.m_Start.m_Left,shape.m_Start.m_Right);
    Half(shape.m_End.m_Left,shape.m_End.m_Right);
    return best<100?result:new float3(float.NaN);
   }
   var a=At(curve.a);var d=At(curve.d);
   var p=27*At(Geometry.Position(curve,1f/3))-8*a-d;
   var q=27*At(Geometry.Position(curve,2f/3))-a-8*d;
   opposite=new Bezier4x3(a,(2*p-q)/18,(2*q-p)/18,d);
   if(!ParallelSafety.Course(opposite))return false;
   for(int i=0;i<=6;i++){
    float t=i/6f;var x=Geometry.Position(curve,t);var y=Geometry.Position(opposite,t);
    if(math.distancesq(x.xz,y.xz)<.25f||math.distance(y,At(x))>.18f)return false;
   }
   return true;
  }
  internal static float3 AdjustSign(float3 pos,float3 travel,float right,float height){
   float offset=math.isfinite(right)?math.clamp(right,-5,5):0;
   pos-=Geometry.Left(travel)*offset;
   pos.y+=math.clamp(height,-3,10);
   return pos;
  }
  internal static bool SnapSign(float3 rim,float3 inward,float3 wall,float3 tangent,float halfWidth,out float3 point,bool flush=false){
   point=rim;var axis=math.normalizesafe(inward.xz);
   var v=wall.xz-rim.xz;float side=math.dot(v,axis);
   if(math.abs(wall.y-rim.y)>3||math.abs(math.dot(axis,math.normalizesafe(tangent.xz)))>.45f||
      math.length(v-axis*side)>1.25f||side>math.length(inward.xz)-1.5f||side< -10)return false;
   float shift=side+halfWidth+(flush ? .12f : .55f);
   if((!flush&&shift<=0)||shift>=math.length(inward.xz)-1)return false;
   point.xz+=axis*shift;return true;
  }
 }
}
