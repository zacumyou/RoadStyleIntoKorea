using System;
using System.Collections.Generic;
using System.Linq;
using Colossal.IO.AssetDatabase;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Game.Rendering;
using Game.Tools;
using Unity.Entities;
using UnityEngine;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 sealed class NativePavingVariant {internal RenderPrefab Prefab;internal bool Failed;internal float Deadline;}
 sealed class NativePavingBinding {
  internal Composition Original,Styled;
  internal readonly List<Entity> Owned=new List<Entity>();
 }
 readonly Dictionary<(RenderPrefab,int),NativePavingVariant> nativePavingVariants=new Dictionary<(RenderPrefab,int),NativePavingVariant>();
 readonly Dictionary<(SurfaceAsset,int),SurfaceAsset> nativePavingSurfaces=new Dictionary<(SurfaceAsset,int),SurfaceAsset>();
 readonly Dictionary<Entity,NativePavingBinding> nativePavingBindings=new Dictionary<Entity,NativePavingBinding>();
 readonly HashSet<Entity> nativePavingWaiting=new HashSet<Entity>();
 readonly List<TextureAsset> nativePavingPins=new List<TextureAsset>();
 float nativePavingRetry;
 readonly HashSet<RenderPrefab> nativePavingValidated=new HashSet<RenderPrefab>(),nativePavingRejected=new HashSet<RenderPrefab>();
 readonly HashSet<(SurfaceAsset,int)> nativeAtlasFailed=new HashSet<(SurfaceAsset,int)>();
 IEnumerator<SurfaceAsset> nativeAtlasJob;
 bool nativeAtlasCpuYield;
 (SurfaceAsset,int) nativeAtlasKey;
 int nativePavingRetryStamp=-1;
 Texture2D ReadAtlas(Texture texture,int limit=8192){
  if(texture==null)throw new InvalidOperationException("Pavement texture unavailable");
  float scale=Math.Min(1f,(float)limit/Math.Max(texture.width,texture.height));
  int width=Math.Max(1,(int)(texture.width*scale)),height=Math.Max(1,(int)(texture.height*scale));
  var rt=RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
  var previous=RenderTexture.active;Texture2D result=null;
  try{Graphics.Blit(texture,rt);RenderTexture.active=rt;result=new Texture2D(width,height,TextureFormat.RGBA32,true,false);result.ReadPixels(new Rect(0,0,width,height),0,0,false);return result;}
  catch{if(result!=null)UnityEngine.Object.Destroy(result);throw;}
  finally{RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);}
 }
 SurfaceAsset NativeAtlasSurface(SurfaceAsset source,int style){
  var key=(source,style);if(nativePavingSurfaces.TryGetValue(key,out var existing))return existing;
  if(nativeAtlasFailed.Contains(key))throw new InvalidOperationException("Native atlas preparation previously failed");
  if(nativePavingSurfaces.Count>=8)throw new InvalidOperationException("Native atlas cache limit reached");
  if(nativeAtlasJob==null){nativeAtlasKey=key;nativeAtlasJob=BuildNativeAtlas(source,style).GetEnumerator();}
  return null;
 }
 IEnumerable<SurfaceAsset> BuildNativeAtlas(SurfaceAsset source,int style){
  Texture2D atlas=null,tile=null;TextureAsset sourceTexture=null,runtimeTexture=null;SurfaceAsset runtimeSurface=null;bool loaded=false,committed=false;
  StreamDigest sourceDigest=null,patternDigest=null,resultDigest=null;string proofKey=null;TextureAsset patternTexture=null;bool reuse=false,sourceAcquired=false;
  string cacheName="paving-v1-"+source.id.guid+"-"+style;
  try{
{
    source.LoadProperties(false);loaded=true;
    if(source.GetTemplateMaterial()?.shader?.name!="BH/NetCompositionMeshLitShader"||!source.TryGetTexture("_BaseColorMap",out sourceTexture))throw new InvalidOperationException("Unsupported native pavement material");
    source.UnloadProperties();loaded=false;
   }
   if(AtlasPattern(style,out patternTexture)){
    sourceDigest=AtlasDigest(sourceTexture);patternDigest=AtlasDigest(patternTexture);
    while(sourceDigest!=null&&!sourceDigest.Result.IsCompleted||patternDigest!=null&&!patternDigest.Result.IsCompleted)yield return null;
    string sourceHash=AtlasDigestResult(sourceDigest,sourceTexture),patternHash=AtlasDigestResult(patternDigest,patternTexture);
    if(sourceHash!=null&&patternHash!=null){
     proofKey=AtlasProof.Key(sourceHash,patternHash,style,typeof(Game.GameSystemBase).Assembly.ManifestModule.ModuleVersionId.ToString());
     if(Mod.NativeAtlasProofs!=null&&Mod.NativeAtlasProofs.TryRaw(proofKey,out var proof,out _)&&
        AssetDatabase.user.TryGetAsset(SearchFilter<TextureAsset>.ByCondition(x=>x.name==cacheName),out var candidate)){
      resultDigest=AtlasDigest(candidate);
      while(resultDigest!=null&&!resultDigest.Result.IsCompleted)yield return null;
      reuse=AtlasProof.Matches(proof,AtlasDigestResult(resultDigest,candidate));
      if(reuse)runtimeTexture=candidate;
     }
    }
   }
   TestTrace.Count(reuse?"atlas.diskReuse":"atlas.rebuild");TestTrace.Event("ATLAS_CACHE",$"style={style} result={(reuse?"reuse":"rebuild")} verified={proofKey!=null}");
   if(!reuse){
   using(TestTrace.Measure("NativePavingAtlas.ReadSource")){var input=sourceTexture.Load();sourceAcquired=true;atlas=ReadAtlas(input);}
   yield return null;
   Color32[] pixels,pattern;int[] columns,rows;int first=(int)Math.Ceiling(NativePavingAtlasPolicy.Min*atlas.width);
{
    using(TestTrace.Measure("NativePavingAtlas.ReadPattern"))tile=ReadAtlas(PavingMaterial(style).GetTexture("_BaseColorMap"),2048);
    pixels=atlas.GetPixels32();pattern=tile.GetPixels32();
    columns=NativePavingAtlasPolicy.Columns(atlas.width,tile.width);
    rows=NativePavingAtlasPolicy.Rows(atlas.height,tile.height);
   }
   yield return null;
   int row=0;
   while(row<atlas.height){
{
     var timer=System.Diagnostics.Stopwatch.StartNew();
     do{
      int offset=row*atlas.width,patternRow=rows[row]*tile.width;
      for(int x=first;x<atlas.width;x++){var color=pattern[patternRow+columns[x]];color.a=pixels[offset+x].a;pixels[offset+x]=color;}
      row++;
     }while(row<atlas.height&&timer.Elapsed.TotalMilliseconds<1);
    }
    // Only pixel rows are safe to batch. GPU readback/upload and asset
    // registration retain their own frame boundaries and cleanup ownership.
    nativeAtlasCpuYield=row<atlas.height;
    yield return null;
   }
{
    using(TestTrace.Measure("NativePavingAtlas.UploadPixels")){atlas.name="RSIK native pavement atlas "+style;atlas.wrapMode=TextureWrapMode.Repeat;atlas.SetPixels32(pixels);atlas.Apply(true,false);}
   }
   // Release large managed staging buffers before asset registration.
   pixels=null;pattern=null;columns=null;rows=null;
   yield return null;
   // Stable cache names bound disk growth to source/style combinations, rather
   // than creating another large atlas on every city load. Rewrite from the
   // current source when content verification misses.
{
    if(!AssetDatabase.user.TryGetAsset(SearchFilter<TextureAsset>.ByCondition(x=>x.name==cacheName),out runtimeTexture))
     runtimeTexture=AssetDatabase.user.AddAsset<TextureAsset,Texture>(AssetDataPath.Create("RSIKRuntime",cacheName),atlas);
    else runtimeTexture.SetData(atlas);
    atlas=null;
    using(TestTrace.Measure("NativePavingAtlas.SaveTexture"))runtimeTexture.Save(force:true);
   }
   yield return null;
   } // Cache hits skip GPU readback, pixel synthesis, upload and texture save.
{
    using(TestTrace.Measure("NativePavingAtlas.SurfaceRegistration")){
    if(!AssetDatabase.user.TryGetAsset(SearchFilter<SurfaceAsset>.ByCondition(x=>x.name==cacheName),out runtimeSurface))
     runtimeSurface=AssetDatabase.user.AddAsset<SurfaceAsset>(AssetDataPath.Create("RSIKRuntime",cacheName));
    else runtimeSurface.UnloadProperties(true); // CopyFrom populates only its first data reference.
    source.LoadProperties(false);loaded=true;
    runtimeSurface.CopyFrom(source);runtimeSurface.UpdateTexture("_BaseColorMap",runtimeTexture);
    source.UnloadProperties();loaded=false;
    // Save only our surface. Saving all referenced textures would touch game
    // assets and repeat expensive writes. The generated texture is saved above.
    if(!runtimeSurface.Save(0,true,false,false))throw new InvalidOperationException("Native pavement surface cache save failed");
    runtimeSurface.LoadHeader();
    nativePavingPins.Add(runtimeTexture);committed=true;
    }
   }
   if(!reuse&&proofKey!=null){
    resultDigest?.Dispose();resultDigest=AtlasDigest(runtimeTexture);
    while(resultDigest!=null&&!resultDigest.Result.IsCompleted)yield return null;
    string resultHash=AtlasDigestResult(resultDigest,runtimeTexture);
    if(resultHash!=null&&sourceTexture!=null&&!sourceTexture.isDirty&&patternTexture!=null&&!patternTexture.isDirty){
     Mod.NativeAtlasProofs?.PutRaw(proofKey,System.Text.Encoding.ASCII.GetBytes(resultHash));Mod.NativeAtlasProofs?.Flush();TestTrace.Count("atlas.proofStored");
    }
   }
   yield return runtimeSurface;
  }finally{
   sourceDigest?.Dispose();patternDigest?.Dispose();resultDigest?.Dispose();
   nativeAtlasCpuYield=false;
   // A half-created database entry must not poison the next global VT reset.
   if(!committed){
    try{runtimeSurface?.Delete();}catch(Exception error){TestTrace.Event("ERROR","Native pavement surface cleanup: "+error);}
    try{if(!reuse)runtimeTexture?.Delete();}catch(Exception error){TestTrace.Event("ERROR","Native pavement texture cleanup: "+error);}
   }
   if(sourceAcquired)sourceTexture?.Unload();if(loaded)source.UnloadProperties();if(atlas!=null)UnityEngine.Object.Destroy(atlas);if(tile!=null)UnityEngine.Object.Destroy(tile);
  }
 }
 void AdvanceNativeAtlas(){
  if(nativeAtlasJob==null)return;
  try{
   bool atlasAdvanced;using(TestTrace.Measure("NativePavingAtlas.MoveNext"))atlasAdvanced=nativeAtlasJob.MoveNext();
   if(atlasAdvanced){
    if(nativeAtlasJob.Current==null)return;
    nativePavingSurfaces[nativeAtlasKey]=nativeAtlasJob.Current;
   }
  }catch(Exception traceError){TestTrace.Event("ERROR", "NativePavingAtlas.cs "+traceError);nativeAtlasFailed.Add(nativeAtlasKey);}
  nativeAtlasJob.Dispose();nativeAtlasJob=null;
 }
 bool ValidateNativePavingPiece(Entity original){
  var prefab=World.GetExistingSystemManaged<PrefabSystem>().GetPrefab<RenderPrefab>(original);
  if(nativePavingValidated.Contains(prefab))return true;
  if(nativePavingRejected.Contains(prefab))return false;
  try{
   var source=ReadCutSource(original);var top=NativeSurfacePolicy.Pavement(source.P,source.I,out _);
   if(source.Materials.Length!=1||!NativePavingAtlasPolicy.Validate(source.UV,source.I,top))throw new InvalidOperationException("Atlas overlaps protected faces or unsupported mesh");
   nativePavingValidated.Add(prefab);return true;
  }catch(Exception error){
   nativePavingRejected.Add(prefab);
   TestTrace.Event("PAVING_FALLBACK",$"piece={original} prefab={prefab.name} reason={error.Message}");return false;
  }
 }
 Entity NativePavingPiece(Entity original,int style,Entity road){
  var prefabs=World.GetExistingSystemManaged<PrefabSystem>();var prefab=prefabs.GetPrefab<RenderPrefab>(original);var key=(prefab,style);
  if(!nativePavingVariants.TryGetValue(key,out var variant)){
   if(nativePavingRejected.Contains(prefab))return Entity.Null;
   variant=new NativePavingVariant();
   try{
    if(!ValidateNativePavingPiece(original))return Entity.Null;
    var surface=NativeAtlasSurface(prefab.GetSurfaceAsset(0),style);
    if(surface==null){nativePavingWaiting.Add(road);return Entity.Null;}
    variant.Deadline=UnityEngine.Time.realtimeSinceStartup+30;
    // Keep the net-piece type so native initialization supplies the raw mesh
    // buffers. No road section or traffic lane references this render variant.
    // Unity Instantiate invokes OnEnable with shared ComponentBase references,
    // which also reassigns the original components' prefab owner. Native Clone
    // creates independent components through AddComponentFrom instead.
    var copy=(RenderPrefab)prefab.Clone("RSIK Native Pavement "+Guid.NewGuid().ToString("N"));copy.asset=null;
    copy.Remove<ObsoleteIdentifiers>();copy.Remove<UIObject>();
    copy.surfaceAssets=new[]{surface};
    if(!prefabs.AddPrefab(copy)){UnityEngine.Object.Destroy(copy);throw new InvalidOperationException("Native pavement prefab registration failed");}
    variant.Prefab=copy;
   }catch(Exception traceError){TestTrace.Event("ERROR", "NativePavingAtlas.cs "+traceError);variant.Failed=true;}
  }
  nativePavingVariants[key]=variant;
  if(variant.Failed)return Entity.Null;
  // CPU vertices/indices are populated by BatchMeshSystem on demand after
  // a composition references this prefab. Waiting for them before binding is
  // a circular wait. MeshSystem metadata and material registration are enough.
  if(!prefabs.TryGetEntity(variant.Prefab,out var entity)||!EntityManager.HasComponent<MeshData>(entity)||!EntityManager.HasBuffer<MeshMaterial>(entity)||EntityManager.HasComponent<Created>(entity)){
   if(UnityEngine.Time.realtimeSinceStartup>variant.Deadline){variant.Failed=true;TestTrace.Event("PAVING_VARIANT_TIMEOUT",$"source={original} prefab={prefab.name} variant={entity} meshData={EntityManager.HasComponent<MeshData>(entity)} materials={EntityManager.HasBuffer<MeshMaterial>(entity)} vertices={EntityManager.HasBuffer<MeshVertex>(entity)} indices={EntityManager.HasBuffer<MeshIndex>(entity)} created={EntityManager.HasComponent<Created>(entity)}");return Entity.Null;}
   nativePavingWaiting.Add(road);return Entity.Null;
  }
  return entity;
 }
 Entity NativePavingComposition(Entity cp,int left,int right,bool reverse,Entity road,NativePavingBinding binding,bool prepare=false,bool requireSides=false,bool validateOnly=false){
  if(!EntityManager.HasComponent<NetCompositionMeshRef>(cp)){if(requireSides)throw new InvalidOperationException("Native edge mesh unavailable");return cp;}
  var reference=EntityManager.GetComponentData<NetCompositionMeshRef>(cp);var source=reference.m_Mesh;
  if(!EntityManager.HasBuffer<NetCompositionPiece>(source)){if(requireSides)throw new InvalidOperationException("Native edge pieces unavailable");return cp;}
  var parts=new List<NetCompositionPiece>();bool changed=false;int covered=0;
  foreach(var part in EntityManager.GetBuffer<NetCompositionPiece>(source,true))parts.Add(part);
  for(int i=0;i<parts.Count;i++){
   var part=parts[i];if(!NativePavingAtlasPolicy.Candidate(PieceName(part.m_Piece))||(part.m_SectionFlags&(NetSectionFlags.Median|NetSectionFlags.Hidden|NetSectionFlags.HiddenSurface|NetSectionFlags.Underground|NetSectionFlags.Overhead))!=0||(part.m_PieceFlags&(NetPieceFlags.Side|NetPieceFlags.Bottom))!=0)continue;
   bool positive=part.m_Offset.x>0;if(reference.m_Rotate^reverse)positive=!positive;
   int style=positive?right:left;if(style==0)continue;
   if(Math.Abs(part.m_Offset.x)<part.m_Size.x*.5f&&left!=right)throw new InvalidOperationException("Shared center piece needs two different materials");
   if(validateOnly){
    if(!ValidateNativePavingPiece(part.m_Piece))return Entity.Null;
    var sourcePrefab=World.GetExistingSystemManaged<PrefabSystem>().GetPrefab<RenderPrefab>(part.m_Piece);
    if(nativePavingVariants.TryGetValue((sourcePrefab,style),out var cached)&&cached.Failed)return Entity.Null;
    covered|=positive?2:1;continue;
   }
   var replacement=NativePavingPiece(part.m_Piece,style,road);
   if(replacement==Entity.Null){TestTrace.Count(nativePavingWaiting.Contains(road)?"paving.variantPending":"paving.variantUnavailable");return Entity.Null;}
   part.m_Piece=replacement;parts[i]=part;changed=true;covered|=positive?2:1;
  }
  if(requireSides&&((left!=0&&(covered&1)==0)||(right!=0&&(covered&2)==0)))throw new InvalidOperationException("Selected sidewalk not covered by native pieces");
  if(!changed||prepare)return cp;
  var mesh=EntityManager.CreateEntity();binding.Owned.Add(mesh);
  var data=EntityManager.GetComponentData<NetCompositionMeshData>(source);data.m_Hash=int.MinValue+mesh.Index;
  EntityManager.AddComponentData(mesh,data);var pieces=EntityManager.AddBuffer<NetCompositionPiece>(mesh);foreach(var p in parts)pieces.Add(p);
  var materials=EntityManager.AddBuffer<MeshMaterial>(mesh);var unique=new HashSet<int>();
  foreach(var p in parts)foreach(var m in EntityManager.GetBuffer<MeshMaterial>(p.m_Piece,true))if(unique.Add(m.m_MaterialIndex))materials.Add(new MeshMaterial{m_MaterialIndex=m.m_MaterialIndex});
  EntityManager.AddBuffer<BatchGroup>(mesh);EntityManager.AddComponent<Created>(mesh);EntityManager.AddComponent<Updated>(mesh);
  var clone=EntityManager.Instantiate(cp);binding.Owned.Add(clone);
  EntityManager.RemoveComponent<PrefabData>(clone);EntityManager.RemoveComponent<LoadedIndex>(clone);EntityManager.RemoveComponent<Created>(clone);EntityManager.RemoveComponent<Updated>(clone);
  reference.m_Mesh=mesh;EntityManager.SetComponentData(clone,reference);return clone;
 }
 bool ApplyNativePaving(Entity road){using(RuntimeCostTrace.Measure("NativePavingApply"))using(TestTrace.Measure("NativePavingAtlas.ApplyNativePaving")){{
  nativePavingWaiting.Remove(road);
  if(!IsRoad(road)||!S.Paving||!EntityManager.HasBuffer<PavingChoice>(road)||EntityManager.HasBuffer<SideRoadChoice>(road)&&EntityManager.GetBuffer<SideRoadChoice>(road,true).Length>0)return false;
  var choices=new List<PavingChoice>();foreach(var c in EntityManager.GetBuffer<PavingChoice>(road,true))choices.Add(c);
  int left=0,right=0,leftRegions=0,rightRegions=0;foreach(var r in PavingRegions(road)){
   if(r.Kind==1){if(r.Min+r.Max<0)leftRegions++;else rightRegions++;}
   int style=PavingSelection(road,r,choices);if(style==0)continue;if(r.Kind!=1||style<1||style>PavingPolicy.StyleCount)return false;
   if(r.Min+r.Max<0){if(left!=0&&left!=style)return false;left=style;}else{if(right!=0&&right!=style)return false;right=style;}
  }
  if(left==0&&right==0)return false;
  if(left!=0&&leftRegions>1||right!=0&&rightRegions>1)return false;
  var binding=new NativePavingBinding{Original=EntityManager.GetComponentData<Composition>(road)};
  try{
   var cp=binding.Original;
   // Reject unsupported pieces across all three compositions before starting
   // atlas jobs or waiting for variants that cannot complete this road.
   if(NativePavingComposition(cp.m_Edge,left,right,false,road,binding,true,true,true)==Entity.Null||
      NativePavingComposition(cp.m_StartNode,left,right,true,road,binding,true,false,true)==Entity.Null||
      NativePavingComposition(cp.m_EndNode,left,right,false,road,binding,true,false,true)==Entity.Null){TestTrace.Count("paving.preflightFallback");return false;}
   if(NativePavingComposition(cp.m_Edge,left,right,false,road,binding,true,true)==Entity.Null||
      NativePavingComposition(cp.m_StartNode,left,right,true,road,binding,true)==Entity.Null||
      NativePavingComposition(cp.m_EndNode,left,right,false,road,binding,true)==Entity.Null){TestTrace.Count(nativePavingWaiting.Contains(road)?"paving.nativePreparationDeferred":"paving.preparationFallback");return false;}
   cp.m_Edge=NativePavingComposition(cp.m_Edge,left,right,false,road,binding,false,true);
   cp.m_StartNode=NativePavingComposition(cp.m_StartNode,left,right,true,road,binding);
   cp.m_EndNode=NativePavingComposition(cp.m_EndNode,left,right,false,road,binding);
   if(binding.Owned.Count==0)return false;
   binding.Styled=cp;nativePavingBindings.Add(road,binding);EntityManager.SetComponentData(road,cp);DirtyBatch(road);
   var ends=EntityManager.GetComponentData<Edge>(road);DirtyBatch(ends.m_Start);DirtyBatch(ends.m_End);
   if(DerivedEndpointAllowed(ends.m_Start,road))EnqueuePaving(ends.m_Start);if(DerivedEndpointAllowed(ends.m_End,road))EnqueuePaving(ends.m_End);
return true;
   }catch(Exception traceError){
   // A post-bind failure must restore references BEFORE retiring owned meshes.
   if(nativePavingBindings.TryGetValue(road,out var installed)&&ReferenceEquals(installed,binding)){
    if(EntityManager.HasComponent<Composition>(road)){
     var original=OriginalPavingComposition(road,EntityManager.GetComponentData<Composition>(road));
     EntityManager.SetComponentData(road,original);
    }
    nativePavingBindings.Remove(road);
    DirtyBatch(road);
   }
   TestTrace.Event("ERROR", "NativePavingAtlas rollback road="+road+" "+traceError);RetireNativePaving(binding);return false;
  }
 }}}
 Composition OriginalPavingComposition(Entity road,Composition cp){
  if(nativePavingBindings.TryGetValue(road,out var b)){
   if(cp.m_Edge==b.Styled.m_Edge)cp.m_Edge=b.Original.m_Edge;
   if(cp.m_StartNode==b.Styled.m_StartNode)cp.m_StartNode=b.Original.m_StartNode;
   if(cp.m_EndNode==b.Styled.m_EndNode)cp.m_EndNode=b.Original.m_EndNode;
  }return cp;
 }
 void RetireNativePaving(NativePavingBinding b){foreach(var e in b.Owned)if(EntityManager.Exists(e)){if(!EntityManager.HasComponent<Temp>(e))EntityManager.AddComponent<Temp>(e);if(!EntityManager.HasComponent<Deleted>(e))EntityManager.AddComponent<Deleted>(e);}}
 void ReleaseNativePaving(Entity road){
  if(!nativePavingBindings.TryGetValue(road,out var b))return;
  if(EntityManager.HasComponent<Composition>(road)){EntityManager.SetComponentData(road,OriginalPavingComposition(road,EntityManager.GetComponentData<Composition>(road)));DirtyBatch(road);}
  nativePavingBindings.Remove(road);RetireNativePaving(b);
  if(EntityManager.HasComponent<Edge>(road)){var ends=EntityManager.GetComponentData<Edge>(road);DirtyBatch(ends.m_Start);DirtyBatch(ends.m_End);if(DerivedEndpointAllowed(ends.m_Start,road))EnqueuePaving(ends.m_Start);if(DerivedEndpointAllowed(ends.m_End,road))EnqueuePaving(ends.m_End);}
 }
 void RetryNativePaving(System.Diagnostics.Stopwatch frame=null,double budget=0){using(TestTrace.Measure("NativePavingAtlas.RetryNativePaving")){
  var batch=nativeAtlasJob==null?null:System.Diagnostics.Stopwatch.StartNew();
  AdvanceNativeAtlas();
  // Use otherwise idle restoration time, not a larger global CPU allowance.
  // Bound both elapsed time and iterations; never batch expensive GPU/IO stages.
  for(int i=1;i<8&&progressiveLoad&&nativeAtlasJob!=null&&nativeAtlasCpuYield&&
      frame!=null&&frame.Elapsed.TotalMilliseconds<budget&&batch.Elapsed.TotalMilliseconds<4;i++){
   AdvanceNativeAtlas();TestTrace.Count("load.atlasRowsBatched");
  }
  if(nativeAtlasJob!=null||nativePavingWaiting.Count==0||UnityEngine.Time.realtimeSinceStartup<nativePavingRetry)return;
  nativePavingRetry=UnityEngine.Time.realtimeSinceStartup+1;
  var prefabs=World.GetExistingSystemManaged<PrefabSystem>();
  int stamp=nativePavingSurfaces.Count+nativeAtlasFailed.Count+nativePavingVariants.Count;
  foreach(var variant in nativePavingVariants.Values){
   if(variant.Failed||UnityEngine.Time.realtimeSinceStartup>variant.Deadline)stamp++;
   if(variant.Prefab!=null&&prefabs.TryGetEntity(variant.Prefab,out var entity)&&EntityManager.HasComponent<MeshData>(entity)&&EntityManager.HasBuffer<MeshMaterial>(entity)&&!EntityManager.HasComponent<Created>(entity))stamp++;
  }
  // An unchanged readiness state cannot improve by rebuilding all waiting roads.
  if(stamp==nativePavingRetryStamp)return;
  nativePavingRetryStamp=stamp;
  var waiting=nativePavingWaiting.ToArray();nativePavingWaiting.Clear();foreach(var road in waiting)if(IsRoad(road))EnqueuePaving(road);
 }}
 void SuspendNativePaving(){using(TestTrace.Measure("NativePavingAtlas.SuspendNativePaving")){
  foreach(var pair in nativePavingBindings){
   if(EntityManager.HasComponent<Composition>(pair.Key))EntityManager.SetComponentData(pair.Key,OriginalPavingComposition(pair.Key,EntityManager.GetComponentData<Composition>(pair.Key)));
   foreach(var e in pair.Value.Owned)if(EntityManager.Exists(e)&&!EntityManager.HasComponent<Temp>(e)){EntityManager.AddComponent<Temp>(e);saveTemps.Add(e);}
  }
  // Registered prefabs MUST retain PrefabData: PrefabSystem.Serialize queries
  // its enabled bit for every registered prefab. BeginPrefabSerialization
  // disables unreferenced prefabs after the temporary compositions are removed.
 }}
 void ResumeNativePaving(){using(TestTrace.Measure("NativePavingAtlas.ResumeNativePaving")){
  foreach(var pair in nativePavingBindings)if(EntityManager.HasComponent<Composition>(pair.Key)){
   var cp=EntityManager.GetComponentData<Composition>(pair.Key);var b=pair.Value;
   if(cp.m_Edge==b.Original.m_Edge)cp.m_Edge=b.Styled.m_Edge;if(cp.m_StartNode==b.Original.m_StartNode)cp.m_StartNode=b.Styled.m_StartNode;if(cp.m_EndNode==b.Original.m_EndNode)cp.m_EndNode=b.Styled.m_EndNode;
   EntityManager.SetComponentData(pair.Key,cp);DirtyBatch(pair.Key);
  }
 }}
 void ClearNativePaving(){
  nativeAtlasJob?.Dispose();nativeAtlasJob=null;nativePavingRetryStamp=-1;
  foreach(var road in nativePavingBindings.Keys.ToArray())ReleaseNativePaving(road);
  nativePavingWaiting.Clear();
  // Keep registered render variants cached for this world. They are reused on
  // reload; removing registered prefab indices would invalidate render aliases.
 }
}}
