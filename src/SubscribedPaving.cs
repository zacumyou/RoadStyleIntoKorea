using System;
using System.Collections.Generic;
using Colossal.IO.AssetDatabase;
using Game.Prefabs;
using Newtonsoft.Json;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
    sealed class SurfaceEntry {
        internal RenderedArea Area;
        internal string Id, Name, Icon;
        internal uint4 Key;
        internal int Handle;
        internal float Scale;
    }
    const int FirstSurfaceHandle = 10000;
    readonly Dictionary<uint4,SurfaceEntry> surfaceByKey = new Dictionary<uint4,SurfaceEntry>();
    readonly Dictionary<string,SurfaceEntry> surfaceById = new Dictionary<string,SurfaceEntry>(StringComparer.Ordinal);
    int nextSurfaceHandle = FirstSurfaceHandle;
    bool surfaceCatalogReady;
    readonly Dictionary<uint4,HashSet<Entity>> waitingForSurface=new Dictionary<uint4,HashSet<Entity>>();
    EntityQuery renderedAreas; bool hasAreaQuery; int areaCount; float nextAreaCheck;
    EntityQuery AreaQuery(){if(!hasAreaQuery){renderedAreas=GetEntityQuery(ComponentType.ReadOnly<RenderedAreaData>(),ComponentType.ReadOnly<PrefabData>());hasAreaQuery=true;}return renderedAreas;}
    void CheckLateSurfaces(){
        if(waitingForSurface.Count==0||UnityEngine.Time.realtimeSinceStartup<nextAreaCheck)return;
        nextAreaCheck=UnityEngine.Time.realtimeSinceStartup+3;
        if(AreaQuery().CalculateEntityCount()!=areaCount)RefreshPavingSurfaces();
    }
    internal string SurfaceCatalog { get; private set; } = "[]";
    internal string BrushSurface => S.PavingSurfaceId ?? "";
    internal string BrushPavingId => BrushSurface.Length == 0 ? ((int)S.PavingBrush).ToString() : BrushSurface;
    static bool Override(RenderedArea a) => a.m_Material==null || a.m_Version==RenderedArea.Version.OverrideMaterial;
    static bool HasMap(Material material,string name) => material!=null && material.HasProperty(name) && material.GetTexture(name)!=null;
    static float Value(Material material,string name,float fallback) => material!=null && material.HasProperty(name)?material.GetFloat(name):fallback;
    internal void RefreshPavingSurfaces() {
        var ps=World.GetExistingSystemManaged<PrefabSystem>();
        var rows=new List<object>();
        var q=AreaQuery();areaCount=q.CalculateEntityCount();
        foreach(var entry in surfaceById.Values)entry.Area=null;
        using(var entities=q.ToEntityArray(Allocator.Temp)) {
            foreach(var entity in entities) {
                if(!ps.TryGetPrefab<SurfacePrefab>(entity,out var prefab)||prefab==null||prefab.isBuiltin)continue;
                var a=prefab.GetComponent<RenderedArea>();
                if(a==null || !(Override(a)&&a.m_BaseColorMap!=null) && !HasMap(a.m_Material,"_BaseColorMap"))continue;
                string id=prefab.GetPrefabID().ToUrlSegment();
                if(!surfaceById.TryGetValue(id,out var e)) {
                    e=new SurfaceEntry{Id=id,Key=PavingChoice.SurfaceKey(id),Handle=nextSurfaceHandle++};
                    surfaceById.Add(id,e);surfaceByKey.Add(e.Key,e);
                }
                e.Area=a;e.Name=prefab.name;e.Icon=prefab.GetComponent<UIObject>()?.m_Icon;
                e.Scale=Override(a)?a.m_UVScale:Value(a.m_Material,"colossal_UVScale",a.m_UVScale);
                if(!math.isfinite(e.Scale)||e.Scale<=0)e.Scale=.2f;
                rows.Add(new{id,name=e.Name,icon=string.IsNullOrEmpty(e.Icon)?prefab.thumbnailUrl:e.Icon});
            }
        }
        surfaceCatalogReady=true;SurfaceCatalog=JsonConvert.SerializeObject(rows);
        foreach(var key in new List<uint4>(waitingForSurface.Keys))if(surfaceByKey.TryGetValue(key,out var item)&&item.Area!=null){
            var owners=waitingForSurface[key];waitingForSurface.Remove(key);
            foreach(var owner in owners)if(Live(owner))EnqueuePaving(owner);
        }
    }
    internal bool SelectPavingId(string id) {
        if(int.TryParse(id,out int style)&&style>=1&&style<=PavingPolicy.StyleCount) {
            S.PavingBrush=(PavingStyle)style;S.PavingSurfaceId="";return true;
        }
        if(id!=null&&surfaceById.TryGetValue(id,out var entry)&&entry.Area!=null){S.PavingSurfaceId=id;return true;}
        return false;
    }
    static readonly string[] finishMaps={"_BaseColorMap","_NormalMap","_MaskMap"};
    Material CreateSurfaceMaterial(SurfaceEntry e) {
        var a=e.Area;
        var shader=Shader.Find("HDRP/Lit");
        if(shader==null||a==null)return null;
        var result=new Material(shader){name="RSIK sidewalk "+e.Name,hideFlags=HideFlags.HideAndDontSave};
        var acquired=new List<TextureAsset>();
        try {
            bool overrides=Override(a);
            bool replaceMaps=overrides&&(a.m_BaseColorMap!=null||a.m_NormalMap!=null||a.m_MaskMap!=null);
            var refs=new[]{a.m_BaseColorMap,a.m_NormalMap,a.m_MaskMap};
            for(int i=0;i<finishMaps.Length;i++) {
                string k=finishMaps[i];
                if(replaceMaps && refs[i]!=null) {
                    TextureAsset t=refs[i];if(t!=null){var loaded=t.Load();acquired.Add(t);result.SetTexture(k,loaded);}
                }else if(!replaceMaps&&HasMap(a.m_Material,k))result.SetTexture(k,a.m_Material.GetTexture(k));
            }
            if(result.GetTexture("_BaseColorMap")==null)throw new InvalidOperationException("Surface base color unavailable: "+e.Name);
            result.SetColor("_BaseColor",overrides?a.m_BaseColor:a.m_Material.HasProperty("_BaseColor")?a.m_Material.GetColor("_BaseColor"):Color.white);
            result.SetFloat("_Metallic",overrides?a.m_Metallic:Value(a.m_Material,"_Metallic",0));
            result.SetFloat("_Smoothness",overrides?a.m_Smoothness:Value(a.m_Material,"_Smoothness",.25f));
            result.SetFloat("_NormalScale",overrides?a.m_NormalOpacity:Value(a.m_Material,"_NormalOpacity",1));
            result.SetFloat("_SupportDecals",0);HDMaterial.ValidateMaterial(result);
            pavingMaterials.Add(e.Handle,result);pavingTextures.AddRange(acquired);return result;
        }catch{UnityEngine.Object.Destroy(result);foreach(var t in acquired)t.Unload();throw;}
    }
    bool ResolveFinish(PavingChoice choice,out int style,out float scale,out string identity,Entity owner=default) {
        style=choice.Style;scale=.125f;identity="brick"+style;
        if(style<1||style>PavingPolicy.StyleCount)return false;
        if(!math.any(choice.Surface!=0)){
            if(pavingMaterials.ContainsKey(style)||BrickSurface(style)!=null)return true;
            if(owner!=Entity.Null)WaitForBrick(style,owner);
            return false;
        }
        if(!surfaceCatalogReady)RefreshPavingSurfaces();
        if(!surfaceByKey.TryGetValue(choice.Surface,out var e)||e.Area==null){
            if(owner!=Entity.Null){if(!waitingForSurface.TryGetValue(choice.Surface,out var owners))waitingForSurface.Add(choice.Surface,owners=new HashSet<Entity>());owners.Add(owner);}
            return false;
        }
        style=e.Handle;scale=e.Scale;identity=e.Id;
        try{return pavingMaterials.ContainsKey(style)||CreateSurfaceMaterial(e)!=null;}
        catch(Exception error){TestTrace.Event("SURFACE_UNAVAILABLE",e.Name+" "+error.Message);return false;}
    }
 }
}