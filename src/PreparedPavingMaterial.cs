using System;
using System.Collections.Generic;
using Colossal.IO.AssetDatabase;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
namespace RoadStyleIntoKorea {
 // Owns only RSIK's material and explicitly acquired texture references. No ECS IDs.
 internal sealed class PreparedPavingMaterial:IDisposable {
  static readonly string[] properties={"_BaseColorMap","_NormalMap","_MaskMap"};
  readonly SurfaceAsset source;
  readonly TextureAsset[] inputs=new TextureAsset[3];
  readonly List<TextureAsset> acquired=new List<TextureAsset>();
  Material material;
  PreparedPavingMaterial(SurfaceAsset source){this.source=source;}
  internal static PreparedPavingMaterial Create(SurfaceAsset source,int style){
   var shader=Shader.Find("HDRP/Lit");
   if(source==null||shader==null)throw new InvalidOperationException("Paving surface or HDRP/Lit unavailable; keeping native sidewalk.");
   var result=new PreparedPavingMaterial(source);
   source.LoadProperties(false);
   try{
    result.material=new Material(shader){name="RSIK world paving "+style,hideFlags=HideFlags.HideAndDontSave};
    for(int i=0;i<properties.Length;i++)if(source.TryGetTexture(properties[i],out var asset)&&asset!=null){
     var texture=asset.Load();result.acquired.Add(asset);result.inputs[i]=asset;result.material.SetTexture(properties[i],texture);
    }
    if(result.material.GetTexture("_BaseColorMap")==null)throw new InvalidOperationException("Paving BaseColor unavailable");
    result.material.SetColor("_BaseColor",Color.white);result.material.SetFloat("_Metallic",0);
    result.material.SetFloat("_Smoothness",.25f);result.material.SetFloat("_NormalScale",.55f);
    result.material.SetFloat("_SupportDecals",0);
    HDMaterial.ValidateMaterial(result.material);
    TestTrace.Event("SURFACE_RECEIVER",result.material.name+" supportDecals="+result.material.GetFloat("_SupportDecals")+" disabledKeyword="+result.material.IsKeywordEnabled("_DISABLE_DECALS"));return result;
   }catch{result.Dispose();throw;}
   finally{source.UnloadProperties();}
  }
  internal bool Matches(SurfaceAsset current){
   if(material==null||!ReferenceEquals(source,current))return false;
   current.LoadProperties(false);
   try{
    for(int i=0;i<properties.Length;i++){
     current.TryGetTexture(properties[i],out var asset);
     if(!ReferenceEquals(inputs[i],asset)|| (asset!=null&&material.GetTexture(properties[i])==null))return false;
    }
    return true;
   }finally{current.UnloadProperties();}
  }
  internal Material TransferTo(List<TextureAsset> textures){
   if(material==null)throw new InvalidOperationException("Paving material already transferred/disposed");
   textures.AddRange(acquired);acquired.Clear();var result=material;material=null;return result;
  }
  public void Dispose(){
   if(material!=null)UnityEngine.Object.Destroy(material);material=null;
   foreach(var asset in acquired)asset.Unload();acquired.Clear();
  }
 }
}
