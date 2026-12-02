using Game;
namespace RoadStyleIntoKorea {
 internal static class UIHitchTrace {
  internal static void Register(UpdateSystem updates){
#if RSIK_DIAGNOSTICS
   updates.UpdateBefore<SelectedInfoUISystemTraceBegin,Game.UI.InGame.SelectedInfoUISystem>(SystemUpdatePhase.UIUpdate);
   updates.UpdateAfter<SelectedInfoUISystemTraceEnd,Game.UI.InGame.SelectedInfoUISystem>(SystemUpdatePhase.UIUpdate);
   updates.UpdateBefore<ToolbarUISystemTraceBegin,Game.UI.InGame.ToolbarUISystem>(SystemUpdatePhase.UIUpdate);
   updates.UpdateAfter<ToolbarUISystemTraceEnd,Game.UI.InGame.ToolbarUISystem>(SystemUpdatePhase.UIUpdate);
   updates.UpdateBefore<TransportationOverviewUISystemTraceBegin,Game.UI.InGame.TransportationOverviewUISystem>(SystemUpdatePhase.UIUpdate);
   updates.UpdateAfter<TransportationOverviewUISystemTraceEnd,Game.UI.InGame.TransportationOverviewUISystem>(SystemUpdatePhase.UIUpdate);
   updates.UpdateBefore<GamePanelUISystemTraceBegin,Game.UI.InGame.GamePanelUISystem>(SystemUpdatePhase.UIUpdate);
   updates.UpdateAfter<GamePanelUISystemTraceEnd,Game.UI.InGame.GamePanelUISystem>(SystemUpdatePhase.UIUpdate);
#endif
  }
 }
#if RSIK_DIAGNOSTICS
 public partial class SelectedInfoUISystemTraceBegin:GameSystemBase {protected override void OnUpdate(){if(HitchTrace.DetailActive)GamePhaseTrace.Point("UI.SelectedInfoUISystem",true);}}
 public partial class SelectedInfoUISystemTraceEnd:GameSystemBase {protected override void OnUpdate(){if(HitchTrace.DetailActive)GamePhaseTrace.Point("UI.SelectedInfoUISystem",false);}}
 public partial class ToolbarUISystemTraceBegin:GameSystemBase {protected override void OnUpdate(){if(HitchTrace.DetailActive)GamePhaseTrace.Point("UI.ToolbarUISystem",true);}}
 public partial class ToolbarUISystemTraceEnd:GameSystemBase {protected override void OnUpdate(){if(HitchTrace.DetailActive)GamePhaseTrace.Point("UI.ToolbarUISystem",false);}}
 public partial class TransportationOverviewUISystemTraceBegin:GameSystemBase {protected override void OnUpdate(){if(HitchTrace.DetailActive)GamePhaseTrace.Point("UI.TransportationOverviewUISystem",true);}}
 public partial class TransportationOverviewUISystemTraceEnd:GameSystemBase {protected override void OnUpdate(){if(HitchTrace.DetailActive)GamePhaseTrace.Point("UI.TransportationOverviewUISystem",false);}}
 public partial class GamePanelUISystemTraceBegin:GameSystemBase {protected override void OnUpdate(){if(HitchTrace.DetailActive)GamePhaseTrace.Point("UI.GamePanelUISystem",true);}}
 public partial class GamePanelUISystemTraceEnd:GameSystemBase {protected override void OnUpdate(){if(HitchTrace.DetailActive)GamePhaseTrace.Point("UI.GamePanelUISystem",false);}}
#endif
}
