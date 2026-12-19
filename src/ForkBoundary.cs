using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Unity.Mathematics;
using Move=RoadStyleIntoKorea.SplitCarriagewayPolicy.Movement;
namespace RoadStyleIntoKorea {
 internal static class ForkBoundary {
  internal static bool Find(List<Move> moves,out int common,out Bezier4x3 left,out Bezier4x3 right){
   common=0;left=right=default;
   if(moves.Count<2)return false;
   int from=moves[0].From,to=moves[0].To;
   foreach(var m in moves){
    if(m.From==m.To||(m.Flags&(CarLaneFlags.Forward|CarLaneFlags.Unsafe|CarLaneFlags.TurnLeft|CarLaneFlags.TurnRight|
       CarLaneFlags.SideConnection|CarLaneFlags.UTurnLeft|CarLaneFlags.UTurnRight))!=CarLaneFlags.Forward)return false;
    if(m.From!=from)from=-1;if(m.To!=to)to=-1;
   }
   if((from<0)==(to<0))return false;
   common=from<0?to:from;
   float best=36;
   for(int i=0;i<moves.Count;i++)for(int j=i+1;j<moves.Count;j++){
    var a=moves[i];var b=moves[j];
    if(a.From==b.From&&a.To==b.To)continue;
    var x=from<0?Geometry.Reverse(a.Curve):a.Curve;
    var y=from<0?Geometry.Reverse(b.Curve):b.Curve;
    float gap=math.distancesq(x.a,y.a);
    if(gap>=best)continue;
    best=gap;left=x;right=y;
   }
   if(best<4||best>=36||math.dot(Geometry.Tangent(left,0),Geometry.Tangent(right,0))<.94f)return false;
   float side=math.sign(math.dot(right.a-left.a,Geometry.Left(Geometry.Tangent(left,0))));
   for(int k=0;k<=8;k++){
    float t=k/8f;var delta=Geometry.Position(right,t)-Geometry.Position(left,t);
    if(math.abs(delta.y)>1.5f||side*math.dot(delta,Geometry.Left(Geometry.Tangent(left,t)))<2)return false;
   }
   return true;
  }
  static bool Tip(float3 start,Bezier4x3 source,List<Bezier4x3> parts,out float3 end){
   end=default;
   if(math.min(math.distancesq(start,source.a),math.distancesq(start,source.d))>.36f)return false;
   float best=float.PositiveInfinity;
   foreach(var c in parts){
    var p=math.distancesq(start,c.a)<math.distancesq(start,c.d)?c.a:c.d;
    float d=math.distancesq(start,p);if(d<best){best=d;end=p;}
   }
   return best>.04f&&best<=64*64;
  }
  // A pair of clipped lines may stop a few centimetres apart. Give both
  // tails the exact same endpoint as the divider, retaining their tangents.
  internal static void Meet(List<Bezier4x3> pieces,float3 tip){
   float best=.41f*.41f;int index=-1;bool start=false;
   for(int i=0;i<pieces.Count;i++){
    var part=pieces[i];float a=math.distancesq(part.a,tip),d=math.distancesq(part.d,tip);
    if(math.min(a,d)>=best)continue;
    best=math.min(a,d);index=i;start=a<d;
   }
   if(index<0)return;
   var c=pieces[index];
   if(start){c.b+=tip-c.a;c.a=tip;}else{c.c+=tip-c.d;c.d=tip;}
   pieces[index]=c;
  }
  internal static bool Connect(Bezier4x3 left,Bezier4x3 right,float3 start,Bezier4x3 a,Bezier4x3 b,List<Bezier4x3> first,List<Bezier4x3> last,out Bezier4x3 bridge){
   bridge=default;
   if(!Tip(start,a,first,out var p)||!Tip(start,b,last,out var q)||math.distancesq(p,q)>.8f*.8f)return false;
   var target=(p+q)*.5f;
   var axis=new Bezier4x3((left.a+right.a)*.5f,(left.b+right.b)*.5f,(left.c+right.c)*.5f,(left.d+right.d)*.5f);
   float t=new Geometry.Arc(axis).Nearest(target);
   if(t<.001f||math.distance(Geometry.Position(axis,t),target)>.65f)return false;
   var cut=Geometry.Cut(axis,0,t);
   bridge=new Bezier4x3(start,start+(cut.b-cut.a),target+(cut.c-cut.d),target);
   for(int i=0;i<=8;i++){
    var u=i/8f;var pos=Geometry.Position(bridge,u);
    var x=Geometry.Position(left,t*u);var y=Geometry.Position(right,t*u);
    if(math.min(math.distance(x.xz,pos.xz),math.distance(y.xz,pos.xz))<1f||math.abs(pos.y-(x.y+y.y)*.5f)>.45f)return false;
   }
   return true;
  }
 }
}
