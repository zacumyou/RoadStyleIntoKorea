using System;
using Colossal.IO.AssetDatabase;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 StreamDigest AtlasDigest(AssetData asset){
  try{if(asset==null||!asset.isPersistent||asset.isDirty){TestTrace.Event("ATLAS_CACHE","digest unavailable: null, transient or dirty asset");return null;}
   using(TestTrace.Measure("NativePavingAtlas.OpenDigestStream"))return new StreamDigest(asset.GetReadStream());
  }catch(Exception e){TestTrace.Event("ATLAS_CACHE","unverifiable input; rebuild: "+e.Message);return null;}
 }
 string AtlasDigestResult(StreamDigest digest,AssetData asset){
  if(digest==null||!digest.Result.IsCompleted)return null;
  if(digest.Result.IsFaulted){TestTrace.Event("ATLAS_CACHE","digest failed: "+digest.Result.Exception.GetBaseException().Message);return null;}
  if(digest.Result.IsCanceled||asset==null||asset.isDirty)return null;
  return digest.Result.Result;
 }
 bool AtlasPattern(int style,out TextureAsset texture){
  texture=null;var surface=PavingSurfaceAsset(assets.Get(PavingPolicy.Asset(style,8)));if(surface==null)return false;
  surface.LoadProperties(false);try{return surface.TryGetTexture("_BaseColorMap",out texture)&&texture!=null;}finally{surface.UnloadProperties();}
 }
}}
