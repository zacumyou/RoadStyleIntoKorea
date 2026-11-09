using System;
using System.Collections.Generic;
using Colossal.IO.AssetDatabase;
namespace RoadStyleIntoKorea {
 // Asset APIs stay on the caller thread; workers own only opened streams.
 internal sealed class PavingAssetFingerprint:IDisposable {
  internal readonly AssetData[] Inputs;
  readonly StreamDigest[] digests;
  readonly string[] ids;
  internal bool Complete {get{foreach(var d in digests)if(d!=null&&!d.Result.IsCompleted)return false;return true;}}
  internal PavingAssetFingerprint(SurfaceAsset source){
   Inputs=new AssetData[4];digests=new StreamDigest[4];ids=new string[4];Inputs[0]=source;
   source.LoadProperties(false);
   try{int i=1;foreach(var property in new[]{"_BaseColorMap","_NormalMap","_MaskMap"}){source.TryGetTexture(property,out var texture);Inputs[i++]=texture;}}
   finally{source.UnloadProperties();}
   try{for(int i=0;i<Inputs.Length;i++)if(Inputs[i]!=null){
    if(!Inputs[i].isPersistent||Inputs[i].isDirty)throw new InvalidOperationException("transient or dirty input");
    ids[i]=Inputs[i].id.guid.ToString();digests[i]=new StreamDigest(Inputs[i].GetReadStream());
   }}catch{Dispose();throw;}
  }
  internal string Value(){
   if(!Complete)return null;
   var values=new string[4];
   for(int i=0;i<values.Length;i++){
    if(Inputs[i]==null){values[i]="none";continue;}
    if(Inputs[i].isDirty||digests[i].Result.IsCanceled||digests[i].Result.IsFaulted)throw new InvalidOperationException("changed input or digest failure");
    values[i]=ids[i]+":"+digests[i].Result.Result;
   }
   return typeof(Game.GameSystemBase).Assembly.ManifestModule.ModuleVersionId+"|"+values[0]+"|_BaseColorMap="+values[1]+"|_NormalMap="+values[2]+"|_MaskMap="+values[3];
  }
  public void Dispose(){foreach(var digest in digests)digest?.Dispose();}
 }
}
