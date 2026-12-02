using System;
using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 // Pure snapshots only. No ECS, Unity objects or live buffers on worker threads.
 // Persistent allocation is intentional: a suspended owner may wait >4 frames.
 internal sealed class PavingUVWork:IDisposable {
  NativeArray<float3> points;NativeArray<float2> output;
  NativeArray<float4> samplesA,samplesB,blocksA,blocksB;
  JobHandle handle;
  internal bool Ready=>handle.IsCompleted;
  internal PavingUVWork(List<float3> source,Bezier4x3 first,Bezier4x3 second,float width,bool corner=false,float phase=0,bool immediate=false){
   try{
    points=new NativeArray<float3>(source.Count,Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
    output=new NativeArray<float2>(source.Count,Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
    samplesA=new NativeArray<float4>(65,Allocator.Persistent);samplesB=new NativeArray<float4>(65,Allocator.Persistent);
    blocksA=new NativeArray<float4>(8,Allocator.Persistent);blocksB=new NativeArray<float4>(8,Allocator.Persistent);
    for(int i=0;i<source.Count;i++)points[i]=source[i];
    var a=new Geometry.Arc(first);var b=corner?a:new Geometry.Arc(second);
    CopyProjection(a,samplesA,blocksA);
    if(!corner)CopyProjection(b,samplesB,blocksB);
    var job=new MapJob{Points=points,Output=output,SamplesA=samplesA,SamplesB=samplesB,BlocksA=blocksA,BlocksB=blocksB,
     A=first,B=second,UniformA=a.UniformLine,UniformB=b.UniformLine,LengthA=a.Length,Width=width,Corner=corner,Phase=phase};
    // A small independent projection must not hold an owner slot for a whole
    // frame. Run the identical Burst job; never block on another scheduled job.
    if(immediate)job.Run(source.Count);else handle=job.Schedule(source.Count,64);
   }catch{Dispose();throw;}
  }
  static void CopyProjection(Geometry.Arc arc,NativeArray<float4> samples,NativeArray<float4> blocks){
   if(arc.UniformLine){
    for(int i=0;i<=64;i++)samples[i]=new float4(0,0,0,arc.SampleDistance(i));
    return;
   }
   for(int i=0;i<=64;i++)samples[i]=arc.ProjectionSample(i);
   for(int i=0;i<8;i++)blocks[i]=arc.ProjectionBlock(i);
  }
  internal void Complete(List<float2> target){handle.Complete();for(int i=0;i<output.Length;i++)target[i]=output[i];}
  public void Dispose(){handle.Complete();if(points.IsCreated)points.Dispose();if(output.IsCreated)output.Dispose();
   if(samplesA.IsCreated)samplesA.Dispose();if(samplesB.IsCreated)samplesB.Dispose();if(blocksA.IsCreated)blocksA.Dispose();if(blocksB.IsCreated)blocksB.Dispose();}
  [BurstCompile(FloatMode=FloatMode.Strict,FloatPrecision=FloatPrecision.Standard)]
  struct MapJob:IJobParallelFor {
   [ReadOnly] public NativeArray<float3> Points;
   [ReadOnly] public NativeArray<float4> SamplesA,SamplesB,BlocksA,BlocksB;
   [WriteOnly] public NativeArray<float2> Output;
   public Bezier4x3 A,B;public bool UniformA,UniformB,Corner;public float LengthA,Width,Phase;
   public void Execute(int i){
    var p=Points[i];float ta=Nearest(p,A,UniformA,SamplesA,BlocksA);
    var pa=Geometry.Position(A,ta);float t=ta;var origin=pa;var curve=A;var samples=SamplesA;float offset=Phase;
    if(!Corner){float tb=Nearest(p,B,UniformB,SamplesB,BlocksB);var pb=Geometry.Position(B,tb);
     bool start=math.distancesq(p.xz,pa.xz)<=math.distancesq(p.xz,pb.xz);
     t=start?ta:tb;origin=start?pa:pb;curve=start?A:B;samples=start?SamplesA:SamplesB;offset=start?0:LengthA;
    }
    var forward=Geometry.Tangent(curve,t);var delta=p-origin;
    float f=math.saturate(t)*64;int index=math.min((int)f,63);float distance=math.lerp(samples[index].w,samples[index+1].w,f-index);
    Output[i]=new float2(Width*.5f-math.dot(delta,Geometry.Left(forward)),offset+distance+math.dot(delta,forward))/8;
   }
   // Same search and precision policy as Geometry.Arc.Nearest; keep both in sync.
   static float Nearest(float3 point,Bezier4x3 c,bool uniform,NativeArray<float4> samples,NativeArray<float4> blocks){
    var span=c.d.xz-c.a.xz;if(uniform)return math.saturate(math.dot(point.xz-c.a.xz,span)/math.max(.00000001f,math.lengthsq(span)));
    float best=float.MaxValue;int segment=0;
    for(int block=0;block<8;block++){
     var bounds=blocks[block];var outside=math.max(math.max(bounds.xy-point.xz,point.xz-bounds.zw),new float2(0));
     if(math.lengthsq(outside)>best)continue;
     for(int i=block*8;i<(block+1)*8;i++){
      var a=samples[i].xz;var delta=samples[i+1].xz-a;
      float f=math.saturate(math.dot(point.xz-a,delta)/math.max(.00000001f,math.lengthsq(delta)));
      float distance=math.distancesq(a+delta*f,point.xz);if(distance<best){best=distance;segment=i;}
     }
    }
    float lo=math.max(0,(segment-1f)/64),hi=math.min(1,(segment+2f)/64);
    var p0=c.a.xz-point.xz;var p1=c.b.xz-point.xz;var p2=c.c.xz-point.xz;var p3=c.d.xz-point.xz;
    for(int i=0;i<12;i++){float a=math.lerp(lo,hi,1f/3),b=math.lerp(lo,hi,2f/3);if(Distance(p0,p1,p2,p3,a)<Distance(p0,p1,p2,p3,b))hi=b;else lo=a;}
    float result=(lo+hi)*.5f,error=Distance(p0,p1,p2,p3,result),first=math.distancesq(c.a.xz,point.xz),last=math.distancesq(c.d.xz,point.xz);
    if(first<=error&&first<=last)return 0;if(last<=error)return 1;return result;
   }
   static float Distance(float2 a,float2 b,float2 c,float2 d,float t){float u=1-t;return math.lengthsq(u*u*u*a+3*u*u*t*b+3*u*t*t*c+t*t*t*d);}
  }
 }
}
