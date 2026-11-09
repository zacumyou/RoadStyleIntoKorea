using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 sealed class PavingBatch {
  internal Material Material;internal float Lift;internal bool Hard;
  internal readonly PavingBatchPlan Plan=new PavingBatchPlan();
 }
 bool QueueCachedPaving(Record record,int style,string key,float lift){
  if(!record.BatchPaving||key==null||Mod.PavingResults==null)return false;
  using(TestTrace.Measure("PavingBatch.Acquire")){
   if(!Mod.PavingResults.TryAcquire(key,out var fragment))return false;
   TestTrace.Count(fragment.FromDisk?"paving.cacheDiskHit":"paving.cacheSessionHit");TestTrace.Count("paving.cacheHit");
   AppendPavingFragment(record,PavingMaterial(style),fragment,lift,false);return true;
  }
 }
 void AppendPavingBatch(Record record,Material material,List<float3> positions,List<int> indices,List<float2> uv,float lift,bool hard,string key=null){
  if(indices.Count==0)return;
  PavingFragment fragment=null;if(key!=null)Mod.PavingResults?.TryAcquire(key,out fragment);
  AppendPavingFragment(record,material,fragment??new PavingFragment(positions,indices,uv),lift,hard);
 }
 void AppendPavingFragment(Record record,Material material,PavingFragment fragment,float lift,bool hard){
  PavingBatch batch=null;
  foreach(var item in record.PavingBatches)if(item.Material==material&&item.Lift==lift&&item.Hard==hard){batch=item;break;}
  // Same owner, material and 4096-vertex cap as before. No cross-road rebuild propagation.
  if(batch!=null&&batch.Plan.WouldOverflow(fragment)){if(record.StagePavingUploads){record.PavingUploads.Enqueue(batch);TestTrace.Count("paving.uploadDeferredOverflow");}else FlushPavingBatch(record,batch);record.PavingBatches.Remove(batch);batch=null;}
  if(batch==null){batch=new PavingBatch{Material=material,Lift=lift,Hard=hard};record.PavingBatches.Add(batch);}
  batch.Plan.Add(fragment);TestTrace.Count("paving.fragmentsBatched");
 }
 void FlushPavingBatch(Record record,PavingBatch batch){foreach(var step in FlushPavingBatchSteps(record,batch)){} }
 IEnumerable<int> FlushPavingBatchSteps(Record record,PavingBatch batch){
  string key=batch.Plan.Key(record.PavingRenderHistory,batch.Lift,batch.Hard);PavingRenderData ready=null;
  using(TestTrace.Measure("PavingBatch.Read")){
   if(key!=null&&Mod.PavingRenders!=null&&Mod.PavingRenders.TryRaw(key,out var bytes,out bool disk)){
    try{ready=PavingRenderData.Decode(bytes);TestTrace.Count(disk?"paving.renderDiskHit":"paving.renderSessionHit");}
    catch(Exception error){TestTrace.Event("PAVING_RENDER_CACHE","decode rejected; fallback: "+error.Message);}
   }
  }
  yield return 0;
  TestTrace.Count(ready!=null?"paving.renderHit":key==null?"paving.renderBypass":"paving.renderMiss");
  if(ready!=null){TestTrace.Count("paving.fragmentsDecodeSkipped",batch.Plan.Fragments.Count);foreach(var step in UploadPavingMeshSteps(record,batch.Material,ready.Positions,ready.Indices,ready.UV,batch.Lift,batch.Hard,key,ready))yield return step;}
  else{
   List<float3> p;List<int> f;List<float2> uv;
   using(TestTrace.Measure("PavingBatch.Resolve"))batch.Plan.Resolve(out p,out f,out uv);
   yield return 0;
   foreach(var step in UploadPavingMeshSteps(record,batch.Material,p,f,uv,batch.Lift,batch.Hard,key))yield return step;
  }
 }
}}
