using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Entities;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 // Distances increase along the stroke. Only the two partially covered
 // cubics are cut; the sampling table is for picking, never for construction.
 internal sealed class ParallelTrim {
  internal struct Part {
   internal Bezier4x3 Curve;
   internal Entity Road;
   internal Part(Bezier4x3 curve,Entity road){Curve=curve;Road=road;}
   internal Part Reverse()=>new Part(Geometry.Reverse(Curve),Road);
  }
  struct Span {
   internal Geometry.Arc Arc;
   internal Entity Road;
   internal float Start,End;
  }
  struct Chord {internal float3 A,B;internal float Start,End;}
  readonly List<Span> spans=new List<Span>();
  readonly List<Chord> chords=new List<Chord>();
  internal readonly List<Bezier4x3> Curves=new List<Bezier4x3>(64);
  internal readonly List<Entity> Roads=new List<Entity>(64);
  internal float Total,OriginalStart,OriginalEnd,Start,End,Step;
  internal float3 First,Last,Middle,Along;
  internal int Samples=>chords.Count;
  internal bool Init(List<Part> head,List<Bezier4x3> stroke,List<Entity> roads,List<Part> tail){
   if(stroke.Count==0||stroke.Count!=roads.Count||stroke.Count>64)return false;
   for(int i=head.Count-1;i>=0;i--)if(!Add(head[i].Reverse()))return false;
   OriginalStart=Total;
   for(int i=0;i<stroke.Count;i++)if(!Add(new Part(stroke[i],roads[i])))return false;
   OriginalEnd=Total;
   foreach(var part in tail)if(!Add(part))return false;
   Step=math.clamp((OriginalEnd-OriginalStart)*.01f,.1f,.5f);
   return Build(OriginalStart,OriginalEnd);
  }
  bool Add(Part p){
   if(!ParallelSafety.Course(p.Curve))return false;
   var arc=new Geometry.Arc(p.Curve,false);
   var span=new Span{Arc=arc,Road=p.Road,Start=Total,End=Total+arc.Length};
   spans.Add(span);
   int count=arc.UniformLine?1:math.clamp((int)math.ceil(arc.Length/3),8,48);
   float3 a=p.Curve.a;float d=Total;
   for(int i=1;i<=count;i++){
    float t=(float)i/count;float3 b=Geometry.Position(p.Curve,t);float next=Total+arc.Distance(t);
    chords.Add(new Chord{A=a,B=b,Start=d,End=next});
    a=b;d=next;
   }
   Total=span.End;return true;
  }
  // Project onto the plane normal to the pointer ray. Unlike a horizontal
  // ground hit this stays on elevated and sloped roads.
  internal float Pick(float3 origin,float3 direction,float previous){
   float3 ray=math.normalizesafe(direction);
   float best=float.PositiveInfinity,result=previous;
   foreach(var c in chords){
    float3 a=c.A-origin,b=c.B-c.A;
    if(math.dot(a,ray)<0&&math.dot(c.B-origin,ray)<0)continue;
    a-=ray*math.dot(a,ray);b-=ray*math.dot(b,ray);
    float denom=math.lengthsq(b);
    if(denom<1e-8f)continue;
    float t=math.saturate(-math.dot(a,b)/denom);
    float distance=math.lerp(c.Start,c.End,t);
    float score=math.lengthsq(a+b*t)+math.min(1f,math.abs(distance-previous)*.002f);
    if(score<best){best=score;result=distance;}
   }
   return result;
  }
  internal bool Move(bool first,float station){
   if(!math.isfinite(station))return false;
   float origin=first?OriginalStart:OriginalEnd;
   float min=math.min(.5f,OriginalEnd-OriginalStart);
   float d=origin+Step*math.round((station-origin)/Step);
   if(station<=0)d=0;
   if(station>=Total)d=Total;
   d=math.clamp(d,first?0:Start+min,first?End-min:Total);
   // A sliver below the native course minimum would invalidate the group.
   foreach(var span in spans){
    if(math.abs(d-span.Start)<.055f){d=span.Start;break;}
    if(math.abs(d-span.End)<.055f){d=span.End;break;}
   }
   if(first?d>End-min+.001f:d<Start+min-.001f)return false;
   if(math.abs(d-(first?Start:End))<.0001f)return false;
   return Build(first?d:Start,first?End:d);
  }
  bool Build(float lo,float hi){
   if(hi<=lo)return false;
   int first=0,last=spans.Count-1;
   while(first<last&&spans[first].End<=lo)first++;
   while(last>first&&spans[last].Start>=hi)last--;
   if(last-first+1>64)return false;
   Bezier4x3 Slice(Span s)=>lo<=s.Start&&hi>=s.End?s.Arc.Curve:
    s.Arc.Slice(math.max(0,lo-s.Start),math.min(s.Arc.Length,hi-s.Start));
   var a=Slice(spans[first]);var b=first==last?a:Slice(spans[last]);
   if(!ParallelSafety.Course(a)||!ParallelSafety.Course(b))return false;
   Start=lo;End=hi;First=a.a;Last=b.d;
   Curves.Clear();Roads.Clear();
   float mid=(lo+hi)*.5f;
   for(int i=first;i<=last;i++){
    var s=spans[i];
    Curves.Add(i==first?a:i==last?b:s.Arc.Curve);Roads.Add(s.Road);
    if(mid>=s.Start&&mid<=s.End){
     float t=s.Arc.T(mid-s.Start);
     Middle=Geometry.Position(s.Arc.Curve,t);Along=Geometry.Tangent(s.Arc.Curve,t);
    }
   }
   return true;
  }
 }
}
