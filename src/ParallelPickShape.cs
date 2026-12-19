using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Entities;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 internal struct ParallelPickShape {
  internal Entity Owner;
  internal Bezier4x3 Curve;
  internal Bounds3 Profile, Bounds;
  internal int Pieces;

  internal ParallelPickShape(Entity owner, Bezier4x3 curve, float length, Bounds3 profile) {
   Owner=owner; Curve=curve; Profile=profile;
   Pieces=math.clamp((int)math.ceil(length/2),1,128);
   float expand=math.max(math.cmax(math.abs(profile.min)),math.cmax(math.abs(profile.max)))+.1f;
   Bounds=new Bounds3(math.min(math.min(curve.a,curve.b),math.min(curve.c,curve.d))-expand,
    math.max(math.max(curve.a,curve.b),math.max(curve.c,curve.d))+expand);
  }

  internal bool SameBoxes(ParallelPickShape other)=>
   Pieces==other.Pieces && Profile.min.Equals(other.Profile.min) && Profile.max.Equals(other.Profile.max) &&
   Curve.a.Equals(other.Curve.a) && Curve.b.Equals(other.Curve.b) && Curve.c.Equals(other.Curve.c) && Curve.d.Equals(other.Curve.d);
 }

 internal sealed class ParallelPickCandidates {
  const float Travel=4f;
  readonly List<int> candidates=new List<int>();
  Line3.Segment previous;
  bool valid;

  internal void Invalidate(){valid=false;}
  internal List<int> Near(List<ParallelPickShape> groups,Line3.Segment ray){
   // Every point of the new visible ray stays within the endpoint displacement
   // of its counterpart on the previous ray, including when the occluder moves.
   if(valid && math.distancesq(previous.a,ray.a)<=Travel*Travel && math.distancesq(previous.b,ray.b)<=Travel*Travel)return candidates;
   previous=ray;valid=true;candidates.Clear();
   const float margin=Travel+.30f;
   for(int i=0;i<groups.Count;i++){
    var bounds=groups[i].Bounds;
    if(MathUtils.Intersect(new Bounds3(bounds.min-margin,bounds.max+margin),ray,out _))candidates.Add(i);
   }
   return candidates;
  }
 }

 internal struct ParallelPickBox {
  internal float3 Origin;
  internal quaternion Inverse;
  internal Bounds3 Local;
 }

 internal sealed class ParallelPickBoxCache {
  sealed class Entry {
   internal ParallelPickShape Shape;
   internal readonly List<ParallelPickBox> Boxes=new List<ParallelPickBox>();
  }
  Dictionary<Entity,Entry> current=new Dictionary<Entity,Entry>(),previous=new Dictionary<Entity,Entry>();
  readonly Entry[] spare=new Entry[64];
  int spareCount;

  internal void BeginRefresh(){
   // Keep the visible lanes across snapshots. A fixed-size ring would rebuild
   // every lane every frame when more overlapping meshes fit under one ray.
   foreach(var entry in previous.Values){
    if(spareCount==spare.Length)break;
    spare[spareCount++]=entry;
   }
   previous.Clear();
   var reuse=previous;previous=current;current=reuse;
  }

  internal List<ParallelPickBox> Get(ParallelPickShape shape) {
   if(!current.TryGetValue(shape.Owner,out var entry)){
    if(previous.TryGetValue(shape.Owner,out entry))previous.Remove(shape.Owner);
    else {
     if(spareCount==0)entry=new Entry();
     else {entry=spare[--spareCount];spare[spareCount]=null;}
     // A recycled entry can have an unrelated shape.
     entry.Shape.Owner=Entity.Null;
    }
    current.Add(shape.Owner,entry);
   }
   if(entry.Shape.Owner==shape.Owner && entry.Shape.SameBoxes(shape))return entry.Boxes;
   entry.Shape=shape;
   var boxes=entry.Boxes;boxes.Clear();
   var point=Geometry.Position(shape.Curve,0);
   for(int i=1;i<=shape.Pieces;i++){
    var a=point;var b=point=Geometry.Position(shape.Curve,(float)i/shape.Pieces);
    float length=math.distance(a,b);
    if(length<.001f)continue;
    boxes.Add(new ParallelPickBox{Origin=a,Inverse=math.inverse(quaternion.LookRotationSafe(b-a,new float3(0,1,0))),
     Local=new Bounds3(new float3(shape.Profile.min.xy,0),new float3(shape.Profile.max.xy,length))});
   }
   return boxes;
  }
 }
}
