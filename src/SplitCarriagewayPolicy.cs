using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 // A duplex edge continues as two separate one-way edges. Both sets of
 // curves are oriented away from the duplex edge for geometric comparisons.
 internal sealed class SplitCarriagewayPolicy {
  internal struct Movement {
   internal int From,To;
   internal CarLaneFlags Flags;
   internal Bezier4x3 Curve;
  }
  internal int Trunk,Inbound,Outbound;
  internal Bezier4x3 In,Out;
  readonly List<Bezier4x3> incoming=new List<Bezier4x3>(),outgoing=new List<Bezier4x3>();
  internal static bool RoutingFallback(CarLaneFlags flags)=>
   (flags&(CarLaneFlags.Unsafe|CarLaneFlags.Highway|CarLaneFlags.Approach))==(CarLaneFlags.Unsafe|CarLaneFlags.Highway)&&
   (flags&(CarLaneFlags.UTurnLeft|CarLaneFlags.UTurnRight))!=0;

  internal static SplitCarriagewayPolicy Detect(List<Movement> movements){
   Movement first=default,second=default;
   bool one=false,two=false;
   foreach(var m in movements){
    if(RoutingFallback(m.Flags))continue;
    if(m.From==m.To||(m.Flags&(CarLaneFlags.Forward|CarLaneFlags.Unsafe|CarLaneFlags.SideConnection|
       CarLaneFlags.UTurnLeft|CarLaneFlags.UTurnRight|CarLaneFlags.TurnLeft|CarLaneFlags.TurnRight))!=CarLaneFlags.Forward||
       math.dot(Geometry.Tangent(m.Curve,0),Geometry.Tangent(m.Curve,1))<.85f)return null;
    if(!one){one=true;first=m;}
    else if(m.From!=first.From||m.To!=first.To){
     if(two&&(m.From!=second.From||m.To!=second.To))return null;
     second=m;two=true;
    }
   }
   if(!two)return null;
   if(second.To==first.From){var swap=first;first=second;second=swap;}
   if(first.To!=second.From||first.From==second.To)return null;
   var split=new SplitCarriagewayPolicy{Trunk=first.To,Inbound=first.From,Outbound=second.To};
   foreach(var m in movements){
    if(RoutingFallback(m.Flags))continue;
    if(m.From==first.From)split.incoming.Add(Geometry.Reverse(m.Curve));
    else split.outgoing.Add(m.Curve);
   }
   float nearest=24*24;
   foreach(var a in split.incoming)foreach(var b in split.outgoing){
    float d=math.distancesq(a.a,b.a);
    if(d<nearest){nearest=d;split.In=a;split.Out=b;}
   }
   if(nearest>=24*24||math.distancesq(split.In.d,split.Out.d)>30*30)return null;
   // Reject crossings, divergent forks and a stacked pair on different decks.
   for(int i=0;i<=4;i++){
    float t=i*.25f;
    var delta=Geometry.Position(split.In,t)-Geometry.Position(split.Out,t);
    var along=Geometry.Tangent(split.In,t);
    if(math.abs(delta.y)>1.5f||math.dot(along,Geometry.Tangent(split.Out,t))<.85f||
       math.dot(delta,Geometry.Left(along))*math.sign(math.dot(split.In.a-split.Out.a,Geometry.Left(Geometry.Tangent(split.In,0))))<2f)return null;
   }
   return split;
  }

  internal bool IsDivider(Bezier4x3 line)=>Between(line,incoming)||Between(line,outgoing);
  static bool Between(Bezier4x3 line,List<Bezier4x3> lanes){
   if(math.distancesq(line.a,lanes[0].a)>math.distancesq(line.d,lanes[0].a))line=Geometry.Reverse(line);
   for(int i=0;i<lanes.Count;i++)for(int j=i+1;j<lanes.Count;j++){
    bool match=true;
    for(int k=0;k<=4;k++){
     float t=k*.25f;
     var a=Geometry.Position(lanes[i],t);var b=Geometry.Position(lanes[j],t);
     float gap=math.distancesq(a,b);
     if(gap<4||gap>36||math.distancesq(Geometry.Position(line,t),(a+b)*.5f)>.35f*.35f){match=false;break;}
    }
    if(match)return true;
   }
   return false;
  }

  // Carry the profile of this branch, including the grade at each cap.
  // An opposite branch can use the same XZ reference and have a different grade.
  internal static Bezier4x3 BranchProfile(Bezier4x3 join,Bezier4x3 lane){
   float Scale(float3 a,float3 b)=>math.clamp(math.length(a.xz)/math.max(.01f,math.length(b.xz)),.5f,2f);
   join.b.y=join.a.y+(lane.b.y-lane.a.y)*Scale(join.b-join.a,lane.b-lane.a);
   join.c.y=join.d.y+(lane.c.y-lane.d.y)*Scale(join.c-join.d,lane.c-lane.d);
   return join;
  }

  // The native inner edge establishes which side of the median is paved.
  // Match the actual styled endpoints, including any longitudinal cap offset.
  internal static bool Fit(List<Bezier4x3> edges,float3 a,float3 into,float3 d,float3 away,out Bezier4x3 join){
   join=default;float best=float.PositiveInfinity;
   foreach(var edge in edges){
    var c=math.distancesq(a,edge.a)<math.distancesq(a,edge.d)?edge:Geometry.Reverse(edge);
    float x=math.distancesq(a,c.a),y=math.distancesq(d,c.d);
    if(x>9||y>16||x+y>=best||math.dot(Geometry.Tangent(c,0),into)<.85f||math.dot(Geometry.Tangent(c,1),away)<.85f)continue;
    best=x+y;
    join=new Bezier4x3(a,a+(c.b-c.a),d+(c.c-c.d),d);
   }
   return math.isfinite(best);
  }
 }
}
