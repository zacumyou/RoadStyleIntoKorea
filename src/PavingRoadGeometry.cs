using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Colossal.Mathematics;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 // A road fragment holds immutable prefab arrays and copied numeric inputs.
 // The worker never receives a Record, EntityManager, Unity object or game callback.
 internal sealed class PavingRoadGeometry {
  internal float3[] Source;
  internal int[] Faces;
  internal float3 Offset;
  internal float2 Sign;
  internal float Length,Width,Min,Max;
  internal Bezier4x3 StartLeft,StartRight,EndLeft,EndRight;

  internal sealed class Result {
   internal List<float3> Vertices;
   internal List<int> Indices;
   internal List<float2> UV;
   internal long BuildTicks,SubdivideTicks;
   internal Exception Error;
  }

  internal void Build(Result result){
   long start=Stopwatch.GetTimestamp();
   PavingMeshGeometry.Build(Source,Faces,Offset,Sign,Length,Width,Min,Max,
    StartLeft,StartRight,EndLeft,EndRight,out result.Vertices,out result.Indices,out result.UV);
   result.BuildTicks=Stopwatch.GetTimestamp()-start;
  }

  internal static void Subdivide(Result result){
   if(result.Indices.Count==0)return;
   long start=Stopwatch.GetTimestamp();
   PavingUVPolicy.Subdivide(ref result.Vertices,ref result.Indices,ref result.UV);
   result.SubdivideTicks=Stopwatch.GetTimestamp()-start;
  }

  static int workers;
  internal static int WorkerLimit=>Math.Min(2,Math.Max(0,Environment.ProcessorCount-2));
  internal static bool CanOffload(int vertices,int indices)=>vertices>=32&&vertices<=4096&&indices>=96&&indices<=6144;

  internal Task<Result> TrySchedule(){
   if(!CanOffload(Source.Length,Faces.Length)||WorkerLimit==0)return null;
   if(Interlocked.Increment(ref workers)>WorkerLimit){
    Interlocked.Decrement(ref workers);
    return null;
   }
   try{
    return Task.Run(()=>{
     var output=new Result();
     try{Build(output);Subdivide(output);}
     catch(Exception error){output.Error=error;}
     finally{Interlocked.Decrement(ref workers);}
     return output;
    });
   }catch{
    Interlocked.Decrement(ref workers);
    return null;
   }
  }
 }
}
