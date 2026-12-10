using System;
using Colossal;
using Colossal.Serialization.Entities;
using Game;
using Game.SceneFlow;
using UnityEngine;
namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  const string StyleLoadTask="RoadStyleIntoKorea.Restore";
  readonly CityLoadGate cityLoad=new CityLoadGate();
  readonly CityRestoreHints restoreHints=new CityRestoreHints();
  bool hintFailed;
  bool cityLoadTask;float cityLoadReportAt;bool cityLoading;
  bool LoadingThroughput=>cityLoadTask&&cityLoad.UseLoadingLimits(cityLoading,GameManager.instance!=null&&GameManager.instance.isGameLoading);
  void BeginCityLoading(Purpose purpose,GameMode mode){
   ReleaseCityLoading("world-change");cityLoad.Reset();cityLoading=mode==GameMode.Game;
   if(mode!=GameMode.Game||purpose!=Purpose.LoadGame)return;
   try{
    var tasks=TaskManager.instance;
    // Add exactly one task, preserving tasks scheduled by the game/other mods.
    if(!tasks.taskGroups.TryGetValue(ProgressTracker.Group.Group3,out int count)||count<1){TestTrace.Event("LOAD_PIPELINE","fallback=no-loading-group");return;}
    tasks.ScheduleGroup(ProgressTracker.Group.Group3,count+1);
    cityLoadTask=true;cityLoad.Begin(UnityEngine.Time.realtimeSinceStartup);cityLoadReportAt=0;hintFailed=false;restoreHints.Begin(cityLoad.BeganAt);
    ReportCityLoading(0);TestTrace.Event("LOAD_PIPELINE","begin mode=loading-phase policy=loading20-on-start registration=Modification5");
   }catch(Exception error){ReleaseCityLoading("setup-error");TestTrace.Event("LOAD_PIPELINE","fallback="+error.Message);}
  }
  protected override void OnGameLoaded(Context context){
   base.OnGameLoaded(context);ResetFillGroupIndex();cityLoad.Loaded(UnityEngine.Time.realtimeSinceStartup);
   if(cityLoad.Held)TestTrace.Event("LOAD_PIPELINE","deserialized awaiting=native-road-registration");
  }
  void TryBeginCityRestore(){
   if(!cityLoad.AwaitingNative)return;
   // A verified local corridor can place its saved center paint in Modification5.
   // Complex styles and the complete selection pass still use the native gate.
   if(!cityLoad.CanStart(dirty.IsEmptyIgnoreFilter)){
    if(!saving&&S!=null&&S.Enabled&&!restoreRequested){
     if(assets.Named.Count==0||loadAssetPreparation!=null)WarmLoadAssetCatalog();
     else TryRestoreLocalRoads();
    }
    return;
   }
   cityLoad.Start();ready=true;active=false;
   TestTrace.Event("LOAD_LIMITS",$"loading={LoadingThroughput} budgetMs=20 backlog=32 admission=8 active=16");
   RestoreBeforeWorldReady();TestTrace.Event("LOAD_PIPELINE",$"restore-start afterDeserializeSeconds={UnityEngine.Time.realtimeSinceStartup-cityLoad.DeserializedAt:F3}");
  }
  bool CityStyleSettled()=>cityLoad.Started&&!loadRestorePending&&!progressiveLoad&&deferredLoad.Count==0&&loadProgressOwners.Count==0&&
   !HasStyleLoadWork()&&ownerWork.Count==0&&flowPlans.Count==0&&nativeCrossingRequests.Count==0&&nativeCrossingWaiting.Count==0&&nativePavingWaiting.Count==0&&walkDirty.Count==0;
  void ReportCityLoading(float value){
   if(!cityLoadTask)return;
   TaskManager.instance.progress.Report(new ProgressTracker(StyleLoadTask,ProgressTracker.Group.Group3){progress=value});
  }
  internal void WatchCityLoading(){
   if(!cityLoad.Held)return;
   try{
    float now=UnityEngine.Time.realtimeSinceStartup;
    string end=cityLoad.Check(now,CityStyleSettled());
    if(end!=null){ReleaseCityLoading(end);return;}
    if(now>=cityLoadReportAt){cityLoadReportAt=now+.25f;
     float value=cityLoad.Started?(loadRestorePending?.02f:loadProgressTotal>0?.05f+.9f*loadProgressDone/loadProgressTotal:.05f):0;
     ReportCityLoading(Mathf.Min(value,.95f));
     if(!hintFailed)UpdateRestoreHint(now,false);
    }
   }catch(Exception error){ReleaseCityLoading("watch-error");TestTrace.Event("LOAD_PIPELINE","watch fallback="+error.Message);}
  }
  void UpdateRestoreHint(float now,bool release){
   try{
    var overlay=GameManager.instance?.userInterface?.overlayBindings;
    var current=overlay?.hintMessages;
    var replacement=release||overlay==null||overlay.currentlyActiveScreen!=OverlayScreen.Loading
     ?restoreHints.Restore(current)
     :restoreHints.Tick(now,current,loadProgressDone,cityLoad.Started&&!loadRestorePending?loadProgressTotal:0);
    if(overlay!=null&&!ReferenceEquals(replacement,current))overlay.hintMessages=replacement;
   }catch(Exception error){hintFailed=true;TestTrace.Event("LOAD_HINT","disabled="+error.Message);}
  }
  internal void EndCityLoading()=>ReleaseCityLoading("dispose");
  void ReleaseCityLoading(string reason){
   if(!cityLoadTask){cityLoad.Release();return;}
   UpdateRestoreHint(0,true);cityLoadTask=false;cityLoad.Release();
   TestTrace.Event("LOAD_LIMITS",$"loading=False reason={reason} budgetMs=2..8 backlog=12 admission=4 active=8 userActive=9");
   try{TaskManager.instance.progress.Report(new ProgressTracker(StyleLoadTask,ProgressTracker.Group.Group3){progress=1});}
   catch(Exception error){TestTrace.Event("LOAD_PIPELINE","release error="+error.Message);}
   TestTrace.Event("LOAD_PIPELINE",$"release reason={reason} fromPreloadSeconds={UnityEngine.Time.realtimeSinceStartup-cityLoad.BeganAt:F3} fromDeserializeSeconds={(cityLoad.Deserialized?UnityEngine.Time.realtimeSinceStartup-cityLoad.DeserializedAt:-1):F3} pending={pending.Count} deferred={deferredLoad.Count} walk={walkDirty.Count} readyOwners={loadProgressDone}/{loadProgressTotal}");
  }
 }
 // Independent watchdog: releases the overlay even if StyleSystem is disabled by an exception.
 public partial class StyleLoadingWatchdog:GameSystemBase {
  protected override void OnUpdate()=>World.GetExistingSystemManaged<StyleSystem>()?.WatchCityLoading();
 }
}
