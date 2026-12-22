using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 // Keys use immutable template snapshots plus every actual deformation input.
 // No ECS identity, notification-only validity, quantization or disk persistence.
 internal sealed class SidewalkMaskCache {
  // Group all deformation inputs so the tuple hash also sees template and offset.
  readonly struct Key : System.IEquatable<Key> {
   internal readonly (float3[],int[],List<int2>,float3,float2,float,float) Source;
   internal readonly (Bezier4x3,Bezier4x3,Bezier4x3,Bezier4x3) Shape;
   internal readonly (bool,bool,float4,float4) Surface;
   internal Key((float3[],int[],List<int2>,float3,float2,float,float) source,
    (Bezier4x3,Bezier4x3,Bezier4x3,Bezier4x3) shape,(bool,bool,float4,float4) surface){
    Source=source;Shape=shape;Surface=surface;
   }
   // Bezier4x3 falls back to boxed ValueType operations in generic tuples.
   static int Hash(Bezier4x3 c)=>unchecked(((c.a.GetHashCode()*397^c.b.GetHashCode())*397^c.c.GetHashCode())*397^c.d.GetHashCode());
   public bool Equals(Key other)=>Source.Equals(other.Source)&&Surface.Equals(other.Surface)&&
    Geometry.ExactCurve(Shape.Item1,other.Shape.Item1)&&Geometry.ExactCurve(Shape.Item2,other.Shape.Item2)&&
    Geometry.ExactCurve(Shape.Item3,other.Shape.Item3)&&Geometry.ExactCurve(Shape.Item4,other.Shape.Item4);
   public override bool Equals(object obj)=>obj is Key other&&Equals(other);
   public override int GetHashCode(){
    unchecked{
     int h=Source.GetHashCode()*397^Surface.GetHashCode();
     h=h*397^Hash(Shape.Item1);h=h*397^Hash(Shape.Item2);
     h=h*397^Hash(Shape.Item3);return h*397^Hash(Shape.Item4);
    }
   }
  }
  readonly Dictionary<Key,SidewalkFootprint> entries=new Dictionary<Key,SidewalkFootprint>();
  readonly WorkQueue<(Key Key,long Bytes)> order=new WorkQueue<(Key,long)>();
  const long Limit=64L*1024*1024;long bytes;
  internal int Count=>entries.Count;
  internal void Clear(){entries.Clear();order.Clear();bytes=0;}
  internal SidewalkFootprint Get(float3[] vertices,int[] indices,List<int2> rims,float3 offset,float2 sign,float length,float width,Bezier4x3 left,Bezier4x3 right,Bezier4x3 endLeft,Bezier4x3 endRight,bool node,NodeSurfaceSync sync,out bool hit){
   var key=new Key((vertices,indices,rims,offset,sign,length,width),(left,right,endLeft,endRight),(node,sync.Enabled,sync.Source,sync.Target));
   if(entries.TryGetValue(key,out var result)){hit=true;return result;}
   hit=false;result=new SidewalkFootprint();
   PavingMeshGeometry.Build(vertices,indices,offset,sign,length,width,-width*.5f,width*.5f,left,right,endLeft,endRight,out _,out _,out _,node,sync,maskTriangle:result.AddTriangle);
   result.FinishMesh();
   foreach(var rim in rims){
    var a=vertices[rim.x];var b=vertices[rim.y];
    if(node&&(a.z*sign.y+offset.z>.01f||b.z*sign.y+offset.z>.01f||a.z*sign.y+offset.z<-.5f*length-.01f||b.z*sign.y+offset.z<-.5f*length-.01f))continue;
    float xa=a.x*sign.x+offset.x,xb=b.x*sign.x+offset.x;
    if(xa<-width*.5f-.01f||xa>width*.5f+.01f||xb<-width*.5f-.01f||xb>width*.5f+.01f)continue;
    var aWorld=PavingMeshGeometry.Deform(a,offset,sign,length,width,left,right,endLeft,endRight,node,sync);
    var bWorld=PavingMeshGeometry.Deform(b,offset,sign,length,width,left,right,endLeft,endRight,node,sync);
    if(math.distance(aWorld,bWorld)>.01f)result.Boundaries.Add(Geometry.Line(aWorld,bWorld));
   }
   // Include the insertion queue copy in the budget. Store the charged size,
   // since a footprint can build a lazy cell index after insertion.
   long size=result.EstimatedBytes+320;
   if(size<=Limit){
    while(entries.Count>=4096||bytes+size>Limit){
     var oldest=order.Dequeue();
     entries.Remove(oldest.Key);bytes-=oldest.Bytes;
    }
    entries.Add(key,result);order.Enqueue((key,size));bytes+=size;
   }
   return result;
  }
 }
}
