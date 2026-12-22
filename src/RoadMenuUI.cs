using Colossal.UI.Binding;
using Game;
using Game.Tools;
namespace RoadStyleIntoKorea {
public partial class RoadMenuUI:Game.UI.UISystemBase {
 bool preferenceSavePending;float preferenceSaveAt;
 void QueuePreferenceSave(){preferenceSavePending=true;preferenceSaveAt=UnityEngine.Time.realtimeSinceStartup+.75f;}
 internal void FlushPreferenceSave(){if(!preferenceSavePending)return;preferenceSavePending=false;try{MeasureHandler("preferencesFlush",()=>Mod.Options?.ApplyAndSave());}catch(System.Exception e){TestTrace.Event("ERROR","Preference save "+e);}}
 protected override void OnDestroy(){FlushPreferenceSave();base.OnDestroy();}
 ValueBinding<bool> loadVisible,loadFinishing,loadComplete;ValueBinding<int> loadDone,loadTotal;
 ValueBinding<string> recentTools,recentTextSigns,favorites;
 ValueBinding<string> fillContext;
 ValueBinding<bool> fillKeep,fillShoulder,fillManual,fillRayMiss,fillEditing,fillBusy,fillValid;ValueBinding<float> fillSpacing,fillAngle,fillWidth;ValueBinding<bool> fillMirror;ValueBinding<int> lineFill,fillDecal,fillRange;ValueBinding<bool> open;ValueBinding<string> selected;ValueBinding<int> brush,brushNext;
 ValueBinding<string> signIcons;float nextSignIcons;ValueBinding<string> presetState;string lastPresetState="";
 bool opened;ValueBinding<string> signHover,menuQuery,menuPlacement;
 ValueBinding<bool> guideReady;ValueBinding<int> guideStep;
 public override GameMode gameMode=>GameMode.Game;
 protected override void OnCreate(){base.OnCreate();InitializeParallelBindings();InitializePavingBindings();InitializeModularBindings();
  AddBinding(new TriggerBinding<string>("RoadStyleIntoKorea","testDom",v=>{if(v!=null&&v.Length<65536)testDom=v;}));
  AddBinding(loadVisible=new ValueBinding<bool>("RoadStyleIntoKorea","loadVisible",false));
  AddBinding(loadFinishing=new ValueBinding<bool>("RoadStyleIntoKorea","loadFinishing",false));
  AddBinding(loadComplete=new ValueBinding<bool>("RoadStyleIntoKorea","loadComplete",false));
  AddBinding(loadDone=new ValueBinding<int>("RoadStyleIntoKorea","loadDone",0));
  AddBinding(loadTotal=new ValueBinding<int>("RoadStyleIntoKorea","loadTotal",0));
  AddBinding(favorites=new ValueBinding<string>("RoadStyleIntoKorea","favorites",Mod.Options?.AssetFavorites??"{}"));
  AddBinding(Tracked<string,string>("RoadStyleIntoKorea","toggleFavorite",(group,id)=>{
   var options=Mod.Options;
   if(options==null)return;
   try{
    options.AssetFavorites=AssetFavorites.Toggle(options.AssetFavorites,group,id);
    favorites.Update(options.AssetFavorites);
    QueuePreferenceSave();
   }catch(Newtonsoft.Json.JsonException e){TestTrace.Event("ERROR","Asset favorites "+e.Message);}
  }));
  AddBinding(recentTools=new ValueBinding<string>("RoadStyleIntoKorea","recentTools",Mod.Options?.RecentTools??""));
  AddBinding(recentTextSigns=new ValueBinding<string>("RoadStyleIntoKorea","recentTextSigns",Mod.Options?.RecentTextSigns??""));
  AddBinding(Tracked<string,string>("RoadStyleIntoKorea","saveRecent",(key,value)=>{
   var options=Mod.Options;if(options==null||value==null||value.Length>2048||(key!="tools"&&key!="text-signs"))return;
   var entries=new System.Collections.Generic.List<string>();
   foreach(var id in value.Split('\n')){
    if(id.Length==0||id.Length>100)continue;bool valid=true;foreach(char c in id)if(!char.IsLetterOrDigit(c)&&c!='-'&&c!='_')valid=false;
    if(valid&&!entries.Contains(id))entries.Add(id);if(entries.Count==(key=="tools"?24:16))break;
   }
   var next=string.Join("\n",entries);bool tools=key=="tools";var previous=tools?options.RecentTools:options.RecentTextSigns;if(previous==next)return;
   try{if(tools)options.RecentTools=next;else options.RecentTextSigns=next;QueuePreferenceSave();}
   catch(System.Exception error){if(tools)options.RecentTools=previous;else options.RecentTextSigns=previous;TestTrace.Event("ERROR","SaveRecent "+error);}
  }));
  AddBinding(signIcons=new ValueBinding<string>("RoadStyleIntoKorea","signIcons","{}"));
  AddBinding(presetState=new ValueBinding<string>("RoadStyleIntoKorea","presetState","{}"));
  AddBinding(Tracked<string,string>("RoadStyleIntoKorea","presetCommand",(command,value)=>World.GetExistingSystemManaged<StyleSystem>()?.PresetCommand(command,value)));
  AddBinding(menuPlacement=new ValueBinding<string>("RoadStyleIntoKorea","menuPlacement",Mod.Options?.MenuPlacement??""));
  AddBinding(Tracked<string>("RoadStyleIntoKorea","saveMenuPlacement",v=>{
   var options=Mod.Options;if(options==null||v==null||v.Length>2048||options.MenuPlacement==v)return;
   var previous=options.MenuPlacement;
   try{options.MenuPlacement=v;QueuePreferenceSave();menuPlacement.Update(v);}
   catch(System.Exception traceError){TestTrace.Event("ERROR", "RoadMenuUI.cs "+traceError);options.MenuPlacement=previous;}
  }));
  AddBinding(menuQuery=new ValueBinding<string>("RoadStyleIntoKorea","menuQuery",""));
  AddBinding(Tracked<string>("RoadStyleIntoKorea","menuSearch",v=>menuQuery.Update(v??"")));
  AddBinding(Tracked<bool>("RoadStyleIntoKorea","menuSearchFocus",v=>{var system=World.GetExistingSystemManaged<StyleSystem>();if(system!=null)system.MenuSearchFocused=v;}));
  AddBinding(open=new ValueBinding<bool>("RoadStyleIntoKorea","open",false));
  AddBinding(guideReady=new ValueBinding<bool>("RoadStyleIntoKorea","guideReady",false));
  AddBinding(guideStep=new ValueBinding<int>("RoadStyleIntoKorea","guideStep",0));
  AddBinding(selected=new ValueBinding<string>("RoadStyleIntoKorea","selected",""));
  AddBinding(brush=new ValueBinding<int>("RoadStyleIntoKorea","brush",2));
  AddBinding(brushNext=new ValueBinding<int>("RoadStyleIntoKorea","brushNext",3));
  AddBinding(fillContext=new ValueBinding<string>("RoadStyleIntoKorea","fillContext",""));
  AddBinding(Tracked<string>("RoadStyleIntoKorea","fillContextCommand",v=>World.GetExistingSystemManaged<StyleSystem>()?.FillContextCommand(v)));
  AddBinding(fillRayMiss=new ValueBinding<bool>("RoadStyleIntoKorea","fillRayMiss",false));
  AddBinding(fillRange=new ValueBinding<int>("RoadStyleIntoKorea","fillRange",24));
  AddBinding(Tracked<int>("RoadStyleIntoKorea","fillRange",v=>World.GetExistingSystemManaged<StyleSystem>()?.SetFillRange(v)));
  AddBinding(fillKeep=new ValueBinding<bool>("RoadStyleIntoKorea","fillKeep",false));
  AddBinding(Tracked<bool>("RoadStyleIntoKorea","fillKeep",v=>{if(v)World.GetExistingSystemManaged<StyleSystem>()?.SetFillKeep();}));
  AddBinding(fillShoulder=new ValueBinding<bool>("RoadStyleIntoKorea","fillShoulder",false));
  AddBinding(Tracked<bool>("RoadStyleIntoKorea","fillShoulder",v=>World.GetExistingSystemManaged<StyleSystem>()?.SetFillShoulder(v)));
  AddBinding(fillManual=new ValueBinding<bool>("RoadStyleIntoKorea","fillManual",false));
  AddBinding(Tracked<bool>("RoadStyleIntoKorea","fillManual",v=>World.GetExistingSystemManaged<StyleSystem>()?.SetFillManual(v)));
  AddBinding(fillEditing=new ValueBinding<bool>("RoadStyleIntoKorea","fillEditing",false));
  AddBinding(fillValid=new ValueBinding<bool>("RoadStyleIntoKorea","fillValid",false));
  AddBinding(fillBusy=new ValueBinding<bool>("RoadStyleIntoKorea","fillBusy",false));
  AddBinding(Tracked<string>("RoadStyleIntoKorea","fillEdit",v=>World.GetExistingSystemManaged<StyleSystem>()?.FillEditCommand(v)));
  AddBinding(fillDecal=new ValueBinding<int>("RoadStyleIntoKorea","fillDecal",0));
  AddBinding(Tracked<int>("RoadStyleIntoKorea","fillDecal",v=>World.GetExistingSystemManaged<StyleSystem>()?.SetFillDecal(v)));
  AddBinding(fillWidth=new ValueBinding<float>("RoadStyleIntoKorea","fillWidth",PolygonFillGeometry.Width));
  AddBinding(fillSpacing=new ValueBinding<float>("RoadStyleIntoKorea","fillSpacing",1.5f));
  AddBinding(fillAngle=new ValueBinding<float>("RoadStyleIntoKorea","fillAngle",0));
  AddBinding(Tracked<float>("RoadStyleIntoKorea","fillAngle",v=>World.GetExistingSystemManaged<StyleSystem>()?.SetFillAngle(v)));
  AddBinding(fillMirror=new ValueBinding<bool>("RoadStyleIntoKorea","fillMirror",false));
  AddBinding(Tracked<float>("RoadStyleIntoKorea","fillWidth",v=>World.GetExistingSystemManaged<StyleSystem>()?.SetFillWidth(v)));
  AddBinding(Tracked<float>("RoadStyleIntoKorea","fillSpacing",v=>World.GetExistingSystemManaged<StyleSystem>()?.SetFillSpacing(v)));
  AddBinding(Tracked<bool>("RoadStyleIntoKorea","fillMirror",v=>World.GetExistingSystemManaged<StyleSystem>()?.SetFillMirror(v)));
  AddBinding(lineFill=new ValueBinding<int>("RoadStyleIntoKorea","lineFill",0));
  AddBinding(Tracked<int>("RoadStyleIntoKorea","lineFill",v=>World.GetExistingSystemManaged<StyleSystem>()?.SelectLineFill(v)));
  AddBinding(signHover=new ValueBinding<string>("RoadStyleIntoKorea","signHover",""));
  AddBinding(Tracked<int>("RoadStyleIntoKorea","symbolBrush",v=>World.GetExistingSystemManaged<StyleSystem>()?.SelectSymbol(v)));
  AddBinding(Tracked<int>("RoadStyleIntoKorea","speedBrush",v=>World.GetExistingSystemManaged<StyleSystem>()?.SelectRoadSign(5,v)));
  AddBinding(Tracked<int>("RoadStyleIntoKorea","textBrush",v=>World.GetExistingSystemManaged<StyleSystem>()?.SelectRoadSign(6,v)));
  AddBinding(Tracked<bool>("RoadStyleIntoKorea","signFocus",v=>{var s=World.GetExistingSystemManaged<StyleSystem>();if(s!=null)s.SignSearchFocused=v;}));
  AddBinding(Tracked<string>("RoadStyleIntoKorea","command",Command));
 }
 void Command(string command){
  
{
  var tools=World.GetOrCreateSystemManaged<ToolSystem>();
  if(command=="exit"){if(tools.activeTool is EdgeStyleTool)tools.activeTool=World.GetOrCreateSystemManaged<DefaultToolSystem>();return;}
  if(command=="cycle"||command=="wider"||command=="narrower"){
   var selectedTool=tools.activeTool as EdgeStyleTool;if(selectedTool==null)return;
   if(command=="cycle")selectedTool.CycleSelection();
   else {var system=World.GetExistingSystemManaged<StyleSystem>();int delta=command=="wider"?1:-1;if(selectedTool.IsSideRoadMode)system?.AdjustSideRoadWidth(delta);else if(selectedTool.IsUTurnMode)system?.AdjustUTurnLength(Unity.Entities.Entity.Null,delta);}
   return;
  }
  if(command=="menu"){opened=!opened;if(!opened){var system=World.GetExistingSystemManaged<StyleSystem>();if(system!=null){system.MenuSearchFocused=false;system.ClearPresetSample();}}if(!opened&&tools.activeTool is EdgeStyleTool)tools.activeTool=World.GetOrCreateSystemManaged<DefaultToolSystem>();return;}
  if(command=="TactileDraw"||command=="CyclePathDraw"){
   var s=World.GetExistingSystemManaged<StyleSystem>();var menus=World.GetExistingSystemManaged<EdgeMenuSystem>();
   if(s!=null&&menus!=null&&menus.Tools.TryGetValue("DrawLine",out var drawPrefab)){s.EndLineEdit();s.LineBrush=command=="TactileDraw"?17:18;tools.ActivatePrefabTool(drawPrefab);}return;
  }
  var menu=World.GetExistingSystemManaged<EdgeMenuSystem>();
  if(menu!=null&&menu.Tools.TryGetValue(command,out var prefab)){
   if(tools.activeTool is EdgeStyleTool active&&active.GetPrefab()==prefab)tools.activeTool=World.GetOrCreateSystemManaged<DefaultToolSystem>();
   else {if(command=="Paving")World.GetExistingSystemManaged<StyleSystem>()?.RefreshPavingSurfaces();if(command=="ParallelLane")World.GetExistingSystemManaged<StyleSystem>()?.RefreshParallelAssets();tools.ActivatePrefabTool(prefab);}
  }
 }
 }
 protected override void OnUpdate(){if(preferenceSavePending&&UnityEngine.Time.realtimeSinceStartup>=preferenceSaveAt)FlushPreferenceSave();using(RuntimeCostTrace.Measure("RoadMenuUI"))using(TestTrace.Measure("RoadMenuUI.OnUpdate")){base.OnUpdate();open.Update(opened);favorites.Update(Mod.Options?.AssetFavorites??"{}");recentTools.Update(Mod.Options?.RecentTools??"");recentTextSigns.Update(Mod.Options?.RecentTextSigns??"");menuPlacement.Update(Mod.Options?.MenuPlacement??"");
  var tool=World.GetExistingSystemManaged<ToolSystem>()?.activeTool as EdgeStyleTool;
  selected.Update(tool?.GetPrefab()?.name??"");
  var system=World.GetExistingSystemManaged<StyleSystem>();
  fillContext.Update(system?.FillContextState??"");
  UpdateModularBindings(system,tool);UpdateParallelBindings(system,tool);UpdatePavingBindings(system,tool);fillRayMiss.Update(tool?.IsPolygonFillMode==true&&system?.FillRayMiss==true);fillKeep.Update(system?.FillKeepMode==true);fillShoulder.Update(system?.FillShoulderMode==true);fillManual.Update(system?.FillManualMode==true);fillEditing.Update(system?.FillEditing==true);fillBusy.Update(system?.FillMenuLocked==true);fillValid.Update(system?.FillPreviewValid==true);
  fillRange.Update(system?.FillRange??24);fillDecal.Update(system?.DisplayedFillDecal??0);lineFill.Update(system?.SuggestedFillMode??0);fillWidth.Update(system?.LineFillWidth??PolygonFillGeometry.Width);fillSpacing.Update(system?.LineFillSpacing??1.5f);fillMirror.Update(system?.SuggestedFillMirror??false);fillAngle.Update(system?.SuggestedFillAngle??0);
  loadVisible.Update(system?.LoadProgressVisible==true);loadFinishing.Update(system?.LoadProgressFinishing==true);loadComplete.Update(system?.LoadProgressComplete==true);
  loadDone.Update(system?.LoadProgressDone??0);loadTotal.Update(system?.LoadProgressTotal??0);
  if(opened&&presetState.active&&system!=null){var state=system.PresetStateJson();if(state!=lastPresetState){lastPresetState=state;presetState.Update(state);}}guideReady.Update(tool?.IsGuideMode==true&&system?.GuideReady==true);guideStep.Update(system?.GuideStep??0);
  if(system!=null&&tool?.ManualDecalKind==6&&UnityEngine.Time.realtimeSinceStartup>=nextSignIcons){nextSignIcons=UnityEngine.Time.realtimeSinceStartup+1;signIcons.Update(system.RoadSignIcons());}
  if(system!=null){if(tool==null||(tool.ManualDecalKind!=5&&tool.ManualDecalKind!=6&&!StyleSystem.IsSymbolKind(tool.ManualDecalKind)))system.SignSearchFocused=false;signHover.Update(tool?.IsPolygonFillMode==true?system.LineFillHint:tool?.IsRedPavingMode==true?system.RedPavingHint:(tool?.IsDrawLineMode==true||tool?.IsColorGuideMode==true)?system.LineAssetStatus:tool!=null&&tool.ManualDecalKind>=5?system.SignHover:"");}
  if(tool!=null&&system!=null&&Mod.Options!=null){bool crossing=tool.IsCrosswalkMode;int value=tool.IsRedPavingMode?system.RedPavingBrush:tool.IsColorGuideMode?system.ColorGuideBrush:tool.IsDrawLineMode?system.LineBrush:tool.IsCrossingDistanceMode?system.CrossingDistanceValue(system.CrossingDistanceHover):tool.ManualDecalKind==ManualDecalChoice.Chevron?system.ChevronBrush:tool.ManualDecalKind==8?system.HumpBrush:tool.IsSideRoadMode?system.SideRoadWidth:tool.DividerGroup==1?system.MergeDividerBrush:tool.DividerGroup==2?system.BusDividerBrush:tool.ManualDecalKind==5?system.SpeedBrush:tool.ManualDecalKind==6?system.TextBrush:tool.IsGutterMode?system.GutterBrush:StyleSystem.IsSymbolKind(tool.ManualDecalKind)?system.SymbolBrush(tool.ManualDecalKind):tool.IsCenterMode?(int)Mod.Options.CenterBrush:tool.IsPavingMode?(int)Mod.Options.PavingBrush:tool.IsUTurnMode?Mod.Options.UTurnZoneLength:tool.IsDiagnosticMode?system.CaptureScope:crossing?(int)Mod.Options.CrosswalkBrush:(int)Mod.Options.Brush;brush.Update(value);brushNext.Update(tool.IsRedPavingMode?1-value:tool.IsColorGuideMode?(value+1)%DrawnLinePolicy.ColorCount:tool.IsDrawLineMode?(value+1)%DrawnLinePolicy.LineCount:tool.ManualDecalKind==ManualDecalChoice.Chevron?ChevronPolicy.Next(value):tool.ManualDecalKind==8?1-value:tool.IsSideRoadMode?(value>=12?3:value+1):tool.DividerGroup>0?DividerStylePolicy.Next(tool.DividerGroup,value):tool.ManualDecalKind==6?RoadSignPolicy.NextText(value):tool.ManualDecalKind==5?value/13*13+(value%13+1)%13:tool.IsGutterMode?3-value:StyleSystem.IsSymbolKind(tool.ManualDecalKind)?(value+1)%StyleSystem.SymbolCount:tool.IsCenterMode?CenterLinePolicy.Next(value):tool.IsPavingMode?PavingPolicy.NextStyle(value):tool.IsDiagnosticMode?(value+1)%3:ToolText.Next(crossing,value));}
 }}
 protected override void OnGamePreload(Colossal.Serialization.Entities.Purpose purpose,GameMode mode){FlushPreferenceSave();opened=false;menuQuery.Update("");var system=World.GetExistingSystemManaged<StyleSystem>();if(system!=null)system.MenuSearchFocused=false;base.OnGamePreload(purpose,mode);}
}}
