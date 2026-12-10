using System.Linq;
using Colossal.IO.AssetDatabase;
using Game;
using Game.Modding;
using Game.Prefabs;
using Game.SceneFlow;
using Game.Serialization;
using Unity.Entities;
namespace RoadStyleIntoKorea
{
    public sealed class Mod : IMod
    {
        internal static Settings Options;
        internal static PavingResultCache PavingResults,PavingRenders,CurveResults,WalkProofs,CrosswalkCuts,CrossClearResults,NativeAtlasProofs;
        internal static bool LocalesRegistered { get; private set; }
        private System.Collections.Generic.Dictionary<string,BundledLocale> bundledLocales;
        // ModManager uses GetUninitializedObject: instance field initializers never run.
        private System.Collections.Generic.Dictionary<string,BundledLocale> BundledLocales =>
            bundledLocales ?? (bundledLocales = new System.Collections.Generic.Dictionary<string,BundledLocale>());
        public void OnLoad(UpdateSystem updates)
        {
            TestTrace.Configure(true,"mod-load",true);
            TestTrace.Event("BUNDLE_BACKEND","version=0.1.411 backend=native-lane bundle=disabled reason=height-and-area-overlay category=edges,joins");
            PavingResults=new PavingResultCache(System.IO.Path.Combine(UnityEngine.Application.persistentDataPath,"ModsData","RoadStyleIntoKorea","PavingResults","geometry-v1.bin"),message=>TestTrace.Event("PAVING_CACHE",message));
            PavingRenders=new PavingResultCache(System.IO.Path.Combine(UnityEngine.Application.persistentDataPath,"ModsData","RoadStyleIntoKorea","PavingResults","render-v1.bin"),message=>TestTrace.Event("PAVING_RENDER_CACHE",message),PavingRenderData.ValidateBytes);
            var curveDirectory=System.IO.Path.Combine(UnityEngine.Application.persistentDataPath,"ModsData","RoadStyleIntoKorea","PavingResults");
            CurveResults=new PavingResultCache(System.IO.Path.Combine(curveDirectory,"curves-v2.bin"),message=>TestTrace.Event("CURVE_CACHE",message),
                CurveResultData.Validate,protectRestoreReads:true,smallCurveResults:true,legacyPath:System.IO.Path.Combine(curveDirectory,"curves-v1.bin"));
            WalkProofs=new PavingResultCache(System.IO.Path.Combine(curveDirectory,"walk-input-v1.bin"),
                message=>TestTrace.Event("WALK_INPUT_CACHE",message),WalkProofKey.Validate);
            CrosswalkCuts=new PavingResultCache(System.IO.Path.Combine(curveDirectory,"crosswalk-surface-v1.bin"),
                message=>TestTrace.Event("CROSSWALK_SURFACE_CACHE",message),CrosswalkCutCache.Validate);
            CrossClearResults=new PavingResultCache(System.IO.Path.Combine(UnityEngine.Application.persistentDataPath,"ModsData","RoadStyleIntoKorea","PavingResults","cross-clear-v1.bin"),message=>TestTrace.Event("CROSS_CLEAR_CACHE",message),CurveResultData.Validate);
            NativeAtlasProofs=new PavingResultCache(System.IO.Path.Combine(UnityEngine.Application.persistentDataPath,"ModsData","RoadStyleIntoKorea","PavingResults","native-atlas-proof-v2.bin"),message=>TestTrace.Event("ATLAS_CACHE",message),AtlasProof.Validate);
            TestTrace.Event("PAVING_BACKEND","native-variant=disabled reason=BatchMeshSystem-null-reference fallback=standalone-mesh original-composition=preserved");
#if RSIK_DIAGNOSTICS
            UnityEngine.Application.logMessageReceivedThreaded -= TestTrace.UnityLog;
            UnityEngine.Application.logMessageReceivedThreaded += TestTrace.UnityLog;
#endif
            TestTrace.Event("SIDE_ROAD_BACKEND","native-cut=disabled standalone-apron=enabled reason=repeated-native-crash-with-aliases-retained");
            GamePhaseTrace.Register(updates);
            updates.UpdateBefore<ObjectSearchLifetimeGuard,Game.Simulation.GroundHeightSystem>(SystemUpdatePhase.Modification2);
            updates.UpdateBefore<ObjectSearchCleanupGuard,Game.Common.CleanUpSystem>(SystemUpdatePhase.Cleanup);
            updates.UpdateAfter<SideRoadRetirementSystem>(SystemUpdatePhase.CompleteRendering);
            UIHitchTrace.Register(updates);
            Options = new Settings(this);
            AssetDatabase.global.LoadSettings("RoadStyleIntoKorea", Options, new Settings(this));
            if(Options.PlacementVersion<5){Options.StopGap=System.Math.Max(3,Options.StopGap);Options.PlacementVersion=5;}
            if(Options.PlacementVersion<6){Options.DefaultCrosswalk=Options.CrosswalkBrush=CrosswalkSize.Three;if(Options.GuideDash==2&&Options.GuideGap==2){Options.GuideDash=1;Options.GuideGap=.5f;}Options.PlacementVersion=6;}
            if(Options.PlacementVersion<7){Options.GuideDash=System.Math.Max(.1f,Options.GuideDash>=.5f?Options.GuideDash*.4f:Options.GuideDash);Options.CrosswalkClearance=System.Math.Max(14,Options.CrosswalkClearance);Options.AutoCrosswalkSize=true;Options.PlacementVersion=7;}
            Options.Enabled = true;
                        if(Options.PlacementVersion<8){if(System.Math.Abs(Options.EdgeInset-.15f)<.001f)Options.EdgeInset=0;Options.PlacementVersion=8;}
            if(Options.PlacementVersion<9){Options.EdgeLaneGap=0;Options.PlacementVersion=9;}
            if(Options.PlacementVersion<10){Options.UTurnZones=false;Options.PlacementVersion=10;}
            var manager = GameManager.instance.localizationManager;
            foreach (var language in manager.GetSupportedLocales().Union(BundledLocale.Languages, System.StringComparer.OrdinalIgnoreCase)) {
                var source = new BundledLocale(Options, language);
                BundledLocales.Add(language, source);
                GameManager.instance.localizationManager.AddSource(language, source);
            }
            LocalesRegistered = true;
            Options.RegisterInOptionsUI();
            updates.UpdateBefore<LegacyStyleCacheCleanupSystem,PrimaryPrefabReferencesSystem>(SystemUpdatePhase.PrefabReferences);
            // Create/retire visuals before BOTH object and lane spatial indexes,
            // then let native rendering and end-of-frame cleanup consume tags.
            updates.UpdateBefore<StyleSystem,Game.Objects.NetObjectInitializeSystem>(SystemUpdatePhase.Modification5);
            updates.UpdateBefore<PaintProtectionSystem,Game.Net.SecondaryLaneSystem>(SystemUpdatePhase.Modification4B);
            updates.UpdateAt<PavingWarmupSystem>(SystemUpdatePhase.MainLoop);
            updates.UpdateAt<StyleLoadingWatchdog>(SystemUpdatePhase.MainLoop);
            updates.UpdateAt<EdtAssetMenuSystem>(SystemUpdatePhase.Modification5);
#if RSIK_DIAGNOSTICS
            updates.UpdateBefore<NativeLaneTraceSystem,Game.Tools.ApplyNetSystem>(SystemUpdatePhase.ApplyTool);
#endif
            updates.UpdateBefore<ParallelElevationSystem,Game.Tools.GenerateNodesSystem>(SystemUpdatePhase.Modification1);
            updates.UpdateAt<NativeCrossingSystem>(SystemUpdatePhase.Modification1);
            updates.UpdateBefore<UTurnRoutingSystem,Game.Net.LaneReferencesSystem>(SystemUpdatePhase.Modification4B);
            updates.UpdateBefore<TrafficGeometrySystem,Game.Net.LaneOverlapSystem>(SystemUpdatePhase.Modification4B);
            updates.UpdateBefore<VisibilitySystem, Game.Rendering.RequiredBatchesSystem>(SystemUpdatePhase.ModificationEnd);
            updates.UpdateBefore<BeforeSaveSystem, BeginPrefabSerializationSystem>(SystemUpdatePhase.Serialize);
            updates.UpdateAfter<AfterSaveSystem, EndPrefabSerializationSystem>(SystemUpdatePhase.Serialize);
            updates.UpdateBefore<FillOwnerDeletionSystem,Game.Objects.SubElementDeleteSystem>(SystemUpdatePhase.PostTool);
            updates.UpdateBefore<FillOwnerDeletionSystem,Game.Net.LaneSystem>(SystemUpdatePhase.Modification4);
            updates.UpdateBefore<FillAreaReferenceGuard,Game.Objects.SubElementDeleteSystem>(SystemUpdatePhase.PostTool);
            updates.UpdateBefore<FillSurfaceSystem,Game.Areas.GeometrySystem>(SystemUpdatePhase.Modification2B);
            updates.UpdateAfter<FillSurfaceGeometrySystem,Game.Areas.GeometrySystem>(SystemUpdatePhase.Modification2B);
            updates.UpdateAt<RoadTestFixture>(SystemUpdatePhase.ToolUpdate);
            updates.UpdateAt<EdgeStyleTool>(SystemUpdatePhase.ToolUpdate);
            updates.UpdateAt<RoadMenuUI>(SystemUpdatePhase.UIUpdate);
            updates.UpdateAt<EdgeTooltipSystem>(SystemUpdatePhase.UITooltip);
            updates.UpdateBefore<EdgeMenuSystem, PrefabInitializeSystem>(SystemUpdatePhase.PrefabUpdate);
        }
        internal static StyleSystem Runtime => World.DefaultGameObjectInjectionWorld?.GetExistingSystemManaged<StyleSystem>();
        public void OnDispose(){
            GamePhaseTrace.Dispose();
#if RSIK_DIAGNOSTICS
            UnityEngine.Application.logMessageReceivedThreaded -= TestTrace.UnityLog;
#endif
            var world = World.DefaultGameObjectInjectionWorld;
            if (world != null && world.IsCreated)
            {
                world.GetExistingSystemManaged<RoadMenuUI>()?.FlushPreferenceSave();
                var tools = world.GetExistingSystemManaged<Game.Tools.ToolSystem>();
                if (tools?.activeTool is EdgeStyleTool) tools.activeTool = world.GetOrCreateSystemManaged<Game.Tools.DefaultToolSystem>();
                Runtime?.EndCityLoading();Runtime?.Clear();Runtime?.RestoreNativeVisibility();
                world.GetExistingSystemManaged<PavingWarmupSystem>()?.ClearPrepared();
            }
            LocalesRegistered = false;
            Options?.UnregisterInOptionsUI(); Options = null;
            if (bundledLocales != null) {
                foreach (var locale in bundledLocales) GameManager.instance.localizationManager.RemoveSource(locale.Key, locale.Value);
                bundledLocales.Clear();
            }
            try{System.Threading.Tasks.Task.WaitAll(new[]{PavingResults?.Flush()??System.Threading.Tasks.Task.CompletedTask,PavingRenders?.Flush()??System.Threading.Tasks.Task.CompletedTask,CurveResults?.Flush()??System.Threading.Tasks.Task.CompletedTask,WalkProofs?.Flush()??System.Threading.Tasks.Task.CompletedTask,CrosswalkCuts?.Flush()??System.Threading.Tasks.Task.CompletedTask,CrossClearResults?.Flush()??System.Threading.Tasks.Task.CompletedTask,NativeAtlasProofs?.Flush()??System.Threading.Tasks.Task.CompletedTask},2000);}catch(System.Exception error){TestTrace.Event("PAVING_CACHE","shutdown flush: "+error.Message);}
            TestTrace.Stop();
            PavingResults=null;PavingRenders=null;CurveResults=null;WalkProofs=null;CrosswalkCuts=null;CrossClearResults=null;NativeAtlasProofs=null;
        }
    }
    public partial class VisibilitySystem : GameSystemBase
    { protected override void OnUpdate() => World.GetExistingSystemManaged<StyleSystem>()?.EnforceAllVisibility(); }
    public partial class BeforeSaveSystem : GameSystemBase
    { protected override void OnUpdate() => World.GetExistingSystemManaged<StyleSystem>()?.BeforeSave(); }
    public partial class AfterSaveSystem : GameSystemBase
    { protected override void OnUpdate() => World.GetExistingSystemManaged<StyleSystem>()?.AfterSave(); }
}
