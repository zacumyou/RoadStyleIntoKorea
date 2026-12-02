using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 // Keys use immutable template snapshots plus every actual deformation input.
 // No ECS identity, notification-only validity, quantization or disk persistence.
 internal sealed class SidewalkMaskCache {
  readonly Dictionary<(float3[],int[],List<int2>,float3,float2,float,float,Bezier4x3,Bezier4x3,Bezier4x3,Bezier4x3,bool,bool,float4,float4),SidewalkFootprint> entries=new Dictionary<(float3[],int[],List<int2>,float3,float2,float,float,Bezier4x3,Bezier4x3,Bezier4x3,Bezier4x3,bool,bool,float4,float4),SidewalkFootprint>();
  const long Limit=64L*1024*1024;long bytes;
  internal int Count=>entries.Count;
  internal void Clear(){entries.Clear();bytes=0;}
  internal SidewalkFootprint Get(float3[] vertices,int[] indices,List<int2> rims,float3 offset,float2 sign,float length,float width,Bezier4x3 left,Bezier4x3 right,Bezier4x3 endLeft,Bezier4x3 endRight,bool node,NodeSurfaceSync sync,out bool hit){
   var key=(vertices,indices,rims,offset,sign,length,width,left,right,endLeft,endRight,node,sync.Enabled,sync.Source,sync.Target);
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
   long size=result.EstimatedBytes;
   if(size<=Limit){if(entries.Count>=4096||bytes+size>Limit)Clear();entries.Add(key,result);bytes+=size;}
   return result;
  }
 }
}
