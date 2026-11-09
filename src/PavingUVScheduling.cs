using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 bool pavingUvJobsDisabled;int pavingUvRoadChecks,pavingUvCornerChecks;
 IEnumerable<int> MapPavingUVSteps(List<float3> vertices,List<float2> uv,Bezier4x3 first,Bezier4x3 second,float width,bool corner=false,float phase=0){
  if(pavingUvJobsDisabled||vertices.Count<(progressiveLoad?16:96)){
   using(TestTrace.Measure("Paving.UVManaged")){if(corner)PavingUVPolicy.MapCorner(vertices,uv,first,width,phase);else PavingUVPolicy.Map(vertices,uv,first,second,width);}
   yield break;
  }
  // Restrict the latency optimization to bounded initial-restore work. Large
  // pieces and normal live edits retain the existing asynchronous path.
  bool immediate=progressiveLoad&&vertices.Count<=256;
  PavingUVWork work;
  using(TestTrace.Measure(immediate?"Paving.UVImmediate":"Paving.UVSchedule"))work=new PavingUVWork(vertices,first,second,width,corner,phase,immediate);
  using(work){
   TestTrace.Count("paving.uvJobs");TestTrace.Count("paving.uvJobVertices",vertices.Count);
   if(immediate){TestTrace.Count("paving.uvImmediate");TestTrace.Count("paving.uvImmediateVertices",vertices.Count);}
   while(!work.Ready){TestTrace.Count("paving.uvAwaitFrame");yield return -1;}
   using(TestTrace.Measure("Paving.UVComplete"))work.Complete(uv);
  }
  // Bounded live comparison against the original algorithm, only when diagnostics
  // are enabled. A discrepancy retains reference output and disables the fast path.
  if(TestTrace.Active&&(corner?pavingUvCornerChecks:pavingUvRoadChecks)<8){
   if(corner)pavingUvCornerChecks++;else pavingUvRoadChecks++;
   using(TestTrace.Measure("Paving.UVParity")){
    var reference=new List<float2>(uv);
    if(corner)PavingUVPolicy.MapCorner(vertices,reference,first,width,phase);else PavingUVPolicy.Map(vertices,reference,first,second,width);
    float error=0;for(int i=0;i<uv.Count;i++)error=math.max(error,math.all(math.isfinite(uv[i]))?math.cmax(math.abs(reference[i]-uv[i])):float.PositiveInfinity);
    TestTrace.Event("UV_PARITY",$"corner={corner} immediate={immediate} vertices={uv.Count} maxUvError={error}");
    if(error>.002f){pavingUvJobsDisabled=true;for(int i=0;i<uv.Count;i++)uv[i]=reference[i];TestTrace.Event("ERROR","Paving UV job differs from reference; managed fallback enabled");}
   }
  }
 }
}}
