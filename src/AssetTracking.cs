using System;
using System.Collections.Generic;
using Colossal.IO.AssetDatabase;
using Game.Prefabs;
using Unity.Entities;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 FrameSteps assetScan;
 readonly WorkQueue<Entity> brickRepairs=new WorkQueue<Entity>();
 readonly HashSet<Entity> queuedBrickRepairs=new HashSet<Entity>();
 readonly HashSet<SurfaceAsset> usableBrickSurfaces=new HashSet<SurfaceAsset>();
 object brickCatalog;int brickRevision;
 float nextAssetPoll,nextMissScan;
 int retrySeconds=8,scanRevision;
 FrameTimer assetTimer;
 bool WithinAssetBudget()=>assetTimer.Milliseconds<.6;
 readonly Dictionary<int,HashSet<Entity>> pendingBricks=new Dictionary<int,HashSet<Entity>>();
 void ResetAssetTracking(){
  brickRepairs.Clear();queuedBrickRepairs.Clear();
  assetScan?.Dispose();assetScan=null;pendingBricks.Clear();usableBrickSurfaces.Clear();brickCatalog=null;
  nextAssetPoll=nextMissScan=nextPavingRefresh=0;retrySeconds=8;
 }
 void WaitForBrick(int style,Entity owner){
  if(!pendingBricks.TryGetValue(style,out var owners))pendingBricks.Add(style,owners=new HashSet<Entity>());
  owners.Add(owner);
 }
 void TickAssetTracking(){
  if(restoreRequested){ResetAssetTracking();return;}
  if((loadRestorePending&&!checkingLoadAssets&&!waitingForAssets)||!S.Enabled)return;
  // A whole district may become ready on one frame. Admit a bounded batch.
  for(int i=0;i<8&&brickRepairs.Count>0;i++){
   var owner=brickRepairs.Dequeue();queuedBrickRepairs.Remove(owner);
   if(Live(owner)){EnqueuePaving(owner);pavingActive=true;}
  }
  float now=UnityEngine.Time.realtimeSinceStartup;
  if(assetScan==null){
   if(now<nextAssetPoll)return;
   nextAssetPoll=now+1;
   bool changed=!assets.CatalogCurrent(EntityManager);
   bool need=checkingLoadAssets||waitingForAssets||pendingBricks.Count>0||assets.RetryRequested;
   if(need){
    assets.ProbeMissing();
    need=checkingLoadAssets||waitingForAssets||pendingBricks.Count>0||assets.RetryRequested;
   }
   if(changed||(now>=nextMissScan&&need)){
    scanRevision=assets.Revision;
    assetScan=new FrameSteps(assets.Changes(EntityManager,!changed).GetEnumerator());
   }else if(!need){retrySeconds=8;nextMissScan=0;}
  }
  if(assetScan!=null){
   try{
    // Poll in slices. Native snapshots are indivisible, so also cap work per frame.
    assetTimer=FrameTimer.StartNew();
    if(assetScan.Advance(WithinAssetBudget,it=>it.MoveNext(),8))return;
    if(scanRevision!=assets.Revision)retrySeconds=8;
    int delay=checkingLoadAssets||waitingForAssets||pendingBricks.Count>0?Math.Min(15,retrySeconds):retrySeconds;
    nextMissScan=now+delay;
    retrySeconds=Math.Min(60,retrySeconds*2);
   }catch(Exception error){TestTrace.Event("ASSET_SCAN",error.Message);nextAssetPoll=now+3;}
   assetScan=null;
  }
  if(pendingBricks.Count==0)return;
  for(int style=1;style<=PavingPolicy.StyleCount;style++){
   if(!pendingBricks.TryGetValue(style,out var owners))continue;
   if(!pavingMaterials.ContainsKey(style)&&BrickSurface(style)==null)continue;
   pendingBricks.Remove(style);
   foreach(var owner in owners)if(queuedBrickRepairs.Add(owner))brickRepairs.Enqueue(owner);
  }
 }
 SurfaceAsset BrickCandidate(Entity e){
  if(!Live(e)||!EntityManager.HasComponent<NetLaneGeometryData>(e))return null;
  try{
   if(!ReferenceEquals(brickCatalog,assets.Named)||brickRevision!=assets.Revision){usableBrickSurfaces.Clear();brickCatalog=assets.Named;brickRevision=assets.Revision;}
   var surface=PavingSurfaceAsset(e);
   if(surface==null||usableBrickSurfaces.Contains(surface))return surface;
   surface.LoadProperties(false);
   try{
    if(!surface.TryGetTexture("_BaseColorMap",out var texture)||texture==null)return null;
    usableBrickSurfaces.Add(surface);return surface;
   }finally{surface.UnloadProperties();}
  }catch(Exception){return null;}
 }
 SurfaceAsset BrickAtWidth(string name){
  var e=assets.Get(name);var material=BrickCandidate(e);
  if(material!=null)return material;
  var alternatives=assets.Alternatives(name);
  if(alternatives!=null)foreach(var other in alternatives)
   if(other!=e&&(material=BrickCandidate(other))!=null)return material;
  return null;
 }
 // All seven widths within a pack style reference the same material.
 SurfaceAsset BrickSurface(int style){
  foreach(var name in PavingPolicy.BrushAssets(style)){
   var surface=BrickAtWidth(name);if(surface!=null)return surface;
  }
  return null;
 }
}}
