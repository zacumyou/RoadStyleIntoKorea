using System;
using System.Collections.Generic;
using System.Diagnostics;
using Colossal.IO.AssetDatabase;
using Colossal.Serialization.Entities;
using Game;
using Game.Common;
using Game.Prefabs;
using Game.SceneFlow;
using Unity.Collections;
using Unity.Entities;
namespace RoadStyleIntoKorea {
 // Main-menu preparation only. City restore never waits for this optional work.
 public partial class PavingWarmupSystem:GameSystemBase {
  readonly Dictionary<int,PreparedPavingMaterial> prepared=new Dictionary<int,PreparedPavingMaterial>();
  readonly HashSet<int> failed=new HashSet<int>();
  EntityQuery lanes;
  Entity[] snapshot;int cursor,passes;float retryAt;bool reported;
  protected override void OnCreate(){base.OnCreate();lanes=GetEntityQuery(ComponentType.ReadOnly<PrefabData>(),ComponentType.ReadOnly<NetLaneGeometryData>());}
  protected override void OnGamePreload(Purpose purpose,GameMode mode){
   // Discard all Entity IDs. Completed managed resources may survive to a city,
   // but must match its freshly resolved SurfaceAsset before ownership transfer.
   snapshot=null;cursor=0;
   TestTrace.Event("ASSET_WARMUP",$"handoff prepared={prepared.Count} failed={failed.Count}");
   base.OnGamePreload(purpose,mode);
  }
  protected override void OnGameLoadingComplete(Purpose purpose,GameMode mode){
   base.OnGameLoadingComplete(purpose,mode);
   if(mode==GameMode.MainMenu){ClearPrepared();passes=0;retryAt=0;reported=false;}
  }
  internal void ClearPrepared(){foreach(var item in prepared.Values)item.Dispose();prepared.Clear();failed.Clear();snapshot=null;cursor=0;}
  protected override void OnDestroy(){ClearPrepared();base.OnDestroy();}
  internal PreparedPavingMaterial Take(int style,SurfaceAsset current){
   if(!prepared.TryGetValue(style,out var resource)){TestTrace.Count("warmup.miss");return null;}
   prepared.Remove(style);
   try{if(resource.Matches(current)){TestTrace.Count("warmup.hit");TestTrace.Event("ASSET_WARMUP",$"reuse style={style}");return resource;}}
   catch(Exception error){TestTrace.Event("ASSET_WARMUP",$"validation fallback style={style} error={error.Message}");}
   resource.Dispose();TestTrace.Count("warmup.invalidated");return null;
  }
  protected override void OnUpdate(){
   var game=GameManager.instance;
   if(Mod.Options==null||game==null||game.gameMode!=GameMode.MainMenu||game.isGameLoading||!game.modManager.isInitialized)return;
   if(prepared.Count+failed.Count>=PavingPolicy.StyleCount||(passes>=12&&snapshot==null)){
    snapshot=null;
    if(!reported){reported=true;TestTrace.Event("ASSET_WARMUP",$"complete prepared={prepared.Count} failed={failed.Count} passes={passes}");}
    return;
   }
   float now=UnityEngine.Time.realtimeSinceStartup;if(now<retryAt)return;
   var ps=World.GetExistingSystemManaged<PrefabSystem>();if(ps==null)return;
   try{using(TestTrace.Measure("Warmup.MenuStep")){
    if(snapshot==null){
     using(var list=lanes.ToEntityArray(Allocator.Temp))snapshot=list.ToArray();cursor=0;passes++;
     TestTrace.Event("ASSET_WARMUP",$"scan pass={passes} lanes={snapshot.Length}");
     return;
    }
    var watch=Stopwatch.StartNew();int visited=0;
    while(cursor<snapshot.Length&&visited++<256&&watch.Elapsed.TotalMilliseconds<2){
     var entity=snapshot[cursor++];
     if(!EntityManager.Exists(entity)||EntityManager.HasComponent<Created>(entity)||EntityManager.HasComponent<Deleted>(entity))continue;
     if(!ps.TryGetPrefab<PrefabBase>(entity,out var prefab)||!(prefab is NetLaneGeometryPrefab lane)||lane.m_Meshes==null)continue;
     int style=0;for(int i=1;i<=PavingPolicy.StyleCount;i++)if(lane.name==PavingPolicy.Asset(i,8)){style=i;break;}
     if(style==0||prepared.ContainsKey(style)||failed.Contains(style))continue;
     SurfaceAsset surface=null;
     foreach(var info in lane.m_Meshes){if(info.m_Mesh==null)continue;foreach(var candidate in info.m_Mesh.surfaceAssets)if(candidate!=null){surface=candidate;break;}if(surface!=null)break;}
     if(surface==null)continue;
     try{using(TestTrace.Measure("Warmup.PavingMaterial"))prepared.Add(style,PreparedPavingMaterial.Create(surface,style));TestTrace.Event("ASSET_WARMUP",$"prepared style={style}");}
     catch(Exception error){failed.Add(style);TestTrace.Event("ASSET_WARMUP",$"fallback style={style} error={error.Message}");}
     // Texture loading is indivisible: at most one material per frame, not a 2ms guarantee.
     return;
    }
    if(cursor>=snapshot.Length){snapshot=null;retryAt=now+5;}
   }}catch(Exception error){snapshot=null;passes=12;TestTrace.Event("ASSET_WARMUP",$"stopped; lazy fallback error={error.Message}");}
  }
 }
}
