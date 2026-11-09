using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 // Immutable numeric analysis, shared by road painting and both endpoint joins.
 internal sealed class OuterRoadAnalysis {
  internal struct Input {internal int Index,Version;internal Bezier4x3 Curve;internal float Width;}
  internal struct Boundary {internal Bezier4x3 Curve;internal float Width;internal bool Left;}
  readonly Bezier4x3 center;readonly Input[] inputs;
  internal readonly List<Boundary> Boundaries=new List<Boundary>();
  internal bool Matches(Bezier4x3 road,List<Input> lanes){
   if(!center.Equals(road)||inputs.Length!=lanes.Count)return false;
   for(int i=0;i<inputs.Length;i++){var a=inputs[i];var b=lanes[i];if(a.Index!=b.Index||a.Version!=b.Version||!a.Curve.Equals(b.Curve)||!a.Width.Equals(b.Width))return false;}return true;
  }
  internal OuterRoadAnalysis(Bezier4x3 road,List<Input> lanes){
   center=road;inputs=lanes.ToArray();var arc=new Geometry.Arc(road);
   foreach(bool isLeft in new[]{true,false})foreach(var outside in inputs){
    var c=outside.Curve;var sample=Geometry.Position(c,.5f);float ct=arc.Nearest(sample);var forward=Geometry.Tangent(road,ct);var left=Geometry.Left(forward);
    float extreme=math.dot(sample-Geometry.Position(road,ct),left)+(isLeft?1:-1)*outside.Width*.5f;bool outer=true;
    foreach(var other in inputs){
     if(other.Index==outside.Index&&other.Version==outside.Version)continue;
     var oa=new Geometry.Arc(other.Curve);float ot=oa.Nearest(sample);var p=Geometry.Position(other.Curve,ot);
     if(math.abs(math.dot(p-sample,forward))>.75f)continue;
     float position=math.dot(p-Geometry.Position(road,ct),left)+(isLeft?1:-1)*other.Width*.5f;
     if((isLeft&&position>extreme+.05f)||(!isLeft&&position<extreme-.05f)){outer=false;break;}
    }
    if(!outer)continue;if(math.dot(Geometry.Tangent(c,.5f),forward)<0)c=Geometry.Reverse(c);
    Boundaries.Add(new Boundary{Curve=c,Width=outside.Width,Left=isLeft});
   }
  }
 }
}
