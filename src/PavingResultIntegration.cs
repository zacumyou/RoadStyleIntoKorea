using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using Colossal.IO.AssetDatabase;
using Colossal.Mathematics;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 readonly Dictionary<int,string> pavingResultAssets=new Dictionary<int,string>();
 readonly Dictionary<int,PavingAssetFingerprint> pavingFingerprints=new Dictionary<int,PavingAssetFingerprint>();
 void ClearPavingFingerprints(){foreach(var job in pavingFingerprints.Values)job.Dispose();pavingFingerprints.Clear();pavingResultAssets.Clear();}
 void PreparePavingFingerprint(int style){
  if(pavingResultAssets.ContainsKey(style)||pavingFingerprints.ContainsKey(style))return;
  try{using(TestTrace.Measure("PavingCache.OpenFingerprintStreams")){
   var source=PavingSurfaceAsset(assets.Get(PavingPolicy.Asset(style,8)));if(source==null)return;
   pavingFingerprints.Add(style,new PavingAssetFingerprint(source));TestTrace.Count("paving.fingerprintStarted");
  }}catch(Exception error){pavingResultAssets[style]=null;TestTrace.Event("PAVING_CACHE","fingerprint start fallback: "+error.Message);}
 }
 bool PavingFingerprintsPending(){foreach(var job in pavingFingerprints.Values)if(!job.Complete)return true;return false;}
 string PavingResultAssets(int style){
  if(pavingResultAssets.TryGetValue(style,out var value))return value;
  PreparePavingFingerprint(style);
  if(!pavingFingerprints.TryGetValue(style,out var job))return null;
  if(!job.Complete){TestTrace.Count("paving.fingerprintPendingBypass");return null;}
  try{using(TestTrace.Measure("PavingCache.FingerprintReady")){
   value=job.Value();pavingResultAssets[style]=value;TestTrace.Count("paving.fingerprintReady");return value;
  }}catch(Exception error){pavingResultAssets[style]=null;TestTrace.Event("PAVING_CACHE","fingerprint fallback: "+error.Message);return null;}
  finally{job.Dispose();pavingFingerprints.Remove(style);}
 }
 string PavingTemplateHash(PavingTemplate template){
  if(template.ResultHash!=null)return template.ResultHash;
  using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream)){
   writer.Write(template.Vertices.Length);foreach(var p in template.Vertices){writer.Write(p.x);writer.Write(p.y);writer.Write(p.z);}
   writer.Write(template.Indices.Length);foreach(int i in template.Indices)writer.Write(i);writer.Flush();
   return template.ResultHash=PavingResultCache.Hash(stream);
  }
 }
 static string PatternKey(string id,float scale,bool world,bool reversed)=>"surface461|"+id+"|"+scale.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+"|"+world+"|"+reversed;
 string PavingMeshKey(PavingTemplate template,int style,bool corner,float3 offset,float2 sign,float length,float width,float min,float max,
  Bezier4x3 a,Bezier4x3 b,Bezier4x3 c,Bezier4x3 d,Bezier4x3 uvA,Bezier4x3 uvB,float uvWidth,float phase,
  NodeSurfaceSync sync,PavingNodeWarp warp,CurbRampPolicy ramps,List<SideRoadCutGeometry.Cell> cuts,float lift,string pattern=null){
  if(Mod.PavingResults==null)return null;
  using(TestTrace.Measure("PavingCache.Key")){
   var assetsKey=style>=FirstSurfaceHandle?pattern:PavingResultAssets(style);if(assetsKey==null)return null;
   return PavingResultKey.Mesh(assetsKey+"|"+pattern+"|"+PavingTemplateHash(template),style>=FirstSurfaceHandle?FirstSurfaceHandle:style,corner,offset,sign,length,width,min,max,a,b,c,d,uvA,uvB,uvWidth,phase,sync,warp,ramps,cuts,lift);
  }
 }
 bool ReadPavingResult(string key,out List<float3> vertices,out List<int> indices,out List<float2> uv){
  vertices=null;indices=null;uv=null;
  using(TestTrace.Measure("PavingCache.Read")){
   bool fromDisk=false;bool hit=key!=null&&Mod.PavingResults!=null&&Mod.PavingResults.TryGet(key,out vertices,out indices,out uv,out fromDisk);
   if(hit)TestTrace.Count(fromDisk?"paving.cacheDiskHit":"paving.cacheSessionHit");
   TestTrace.Count(key==null?"paving.cacheBypass":hit?"paving.cacheHit":"paving.cacheMiss");return hit;
  }
 }
 void StorePavingResult(string key,List<float3> vertices,List<int> indices,List<float2> uv){
  if(key==null)return;using(TestTrace.Measure("PavingCache.Store"))Mod.PavingResults?.Put(key,vertices,indices,uv);
 }
}}
