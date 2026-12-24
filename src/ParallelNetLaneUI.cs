using Colossal.UI.Binding;
using Game.Tools;
namespace RoadStyleIntoKorea {public partial class RoadMenuUI {
 ValueBinding<string> parallelTrim,parallelHistory,parallelCatalog,parallelAsset,parallelStatus;ValueBinding<bool> parallelEditing,parallelDrawn,parallelReverse,parallelBusy,parallelConnect,parallelBoth,parallelEdit;ValueBinding<float> parallelOffset,parallelHeight;
 ValueBinding<int> parallelRail,signSide,signUp;
 ValueBinding<bool> signSnap,signFlush;
 void InitializeParallelBindings(){
  AddBinding(signSide=new ValueBinding<int>("RoadStyleIntoKorea","chevronSide",0));
  AddBinding(signUp=new ValueBinding<int>("RoadStyleIntoKorea","chevronUp",0));
  AddBinding(signFlush=new ValueBinding<bool>("RoadStyleIntoKorea","chevronFlush",false));
  AddBinding(Tracked<bool>("RoadStyleIntoKorea","chevronFlush",v=>{var s=World.GetExistingSystemManaged<StyleSystem>();if(s!=null){s.ChevronFlush=v;if(v)s.ChevronSnap=true;}}));
  AddBinding(signSnap=new ValueBinding<bool>("RoadStyleIntoKorea","chevronSnap",true));
  AddBinding(Tracked<int>("RoadStyleIntoKorea","chevronSide",v=>{var s=World.GetExistingSystemManaged<StyleSystem>();if(s!=null)s.ChevronSide=Unity.Mathematics.math.clamp(v,-50,50);}));
  AddBinding(Tracked<int>("RoadStyleIntoKorea","chevronUp",v=>{var s=World.GetExistingSystemManaged<StyleSystem>();if(s!=null)s.ChevronUp=Unity.Mathematics.math.clamp(v,-30,100);}));
  AddBinding(Tracked<bool>("RoadStyleIntoKorea","chevronSnap",v=>{var s=World.GetExistingSystemManaged<StyleSystem>();if(s!=null){s.ChevronSnap=v;s.ChevronFlush=false;}}));
  AddBinding(parallelEditing=new ValueBinding<bool>("RoadStyleIntoKorea","parallelEditing",false));
  AddBinding(parallelTrim=new ValueBinding<string>("RoadStyleIntoKorea","parallelTrim",""));
  AddBinding(Tracked<int>("RoadStyleIntoKorea","parallelConfirm",token=>{
   var tool=World.GetExistingSystemManaged<ToolSystem>()?.activeTool as EdgeStyleTool;
   if(tool?.IsParallelLaneMode==true)tool.ConfirmTrim(token);
  }));
  AddBinding(parallelRail=new ValueBinding<int>("RoadStyleIntoKorea","parallelRail",2));
  AddBinding(Tracked<int>("RoadStyleIntoKorea","parallelRail",v=>{var s=World.GetExistingSystemManaged<StyleSystem>();if(s!=null&&v>=0&&v<=3)s.RailMode=v;}));
  AddBinding(parallelBoth=new ValueBinding<bool>("RoadStyleIntoKorea","parallelBoth",false));
  AddBinding(parallelEdit=new ValueBinding<bool>("RoadStyleIntoKorea","parallelEdit",false));
  AddBinding(Tracked<bool>("RoadStyleIntoKorea","parallelBoth",v=>{var s=World.GetExistingSystemManaged<StyleSystem>();if(s!=null)s.ParallelBoth=v;}));
  AddBinding(Tracked<bool>("RoadStyleIntoKorea","parallelEdit",v=>{var s=World.GetExistingSystemManaged<StyleSystem>();if(s!=null){s.ParallelEdit=v;if(v)s.ParallelConnect=false;}}));
  AddBinding(parallelConnect=new ValueBinding<bool>("RoadStyleIntoKorea","parallelConnect",false));
  AddBinding(Tracked<bool>("RoadStyleIntoKorea","parallelConnect",v=>{var s=World.GetExistingSystemManaged<StyleSystem>();if(s!=null){s.ParallelConnect=v;if(v)s.ParallelEdit=false;}}));
  AddBinding(parallelHistory=new ValueBinding<string>("RoadStyleIntoKorea","parallelHistory",Mod.Options?.RecentParallelLanes??""));
  AddBinding(parallelCatalog=new ValueBinding<string>("RoadStyleIntoKorea","parallelCatalog","[]"));
  AddBinding(parallelAsset=new ValueBinding<string>("RoadStyleIntoKorea","parallelAsset",""));
  AddBinding(parallelStatus=new ValueBinding<string>("RoadStyleIntoKorea","parallelStatus","RSIK.Parallel.Pick"));
  AddBinding(parallelDrawn=new ValueBinding<bool>("RoadStyleIntoKorea","parallelDrawn",false));
  AddBinding(parallelReverse=new ValueBinding<bool>("RoadStyleIntoKorea","parallelReverse",false));
  AddBinding(parallelBusy=new ValueBinding<bool>("RoadStyleIntoKorea","parallelBusy",false));
  AddBinding(parallelOffset=new ValueBinding<float>("RoadStyleIntoKorea","parallelOffset",0));
  AddBinding(parallelHeight=new ValueBinding<float>("RoadStyleIntoKorea","parallelHeight",0));
  AddBinding(Tracked<string>("RoadStyleIntoKorea","parallelAsset",v=>{
   var system=World.GetExistingSystemManaged<StyleSystem>();if(system==null||string.IsNullOrEmpty(v))return;
   system.SetParallelAsset(v);var options=Mod.Options;if(options==null||system.ParallelAsset!=v)return;
   var ids=new System.Collections.Generic.List<string>{v};
   foreach(var id in (options.RecentParallelLanes??"").Split('\n'))if(id.Length>0&&id!=v)ids.Add(id);
   var history=string.Join("\n",ids);if(options.RecentParallelLanes==history)return;
   options.RecentParallelLanes=history;parallelHistory.Update(history);QueuePreferenceSave();
  }));
  AddBinding(Tracked<float>("RoadStyleIntoKorea","parallelOffset",v=>World.GetExistingSystemManaged<StyleSystem>()?.SetParallelOffset(v)));
  AddBinding(Tracked<float>("RoadStyleIntoKorea","parallelHeight",v=>World.GetExistingSystemManaged<StyleSystem>()?.SetParallelHeight(v)));
  AddBinding(Tracked<bool>("RoadStyleIntoKorea","parallelDrawn",v=>{var s=World.GetExistingSystemManaged<StyleSystem>();if(s!=null)s.ParallelDrawn=v;}));
  AddBinding(Tracked<bool>("RoadStyleIntoKorea","parallelReverse",v=>{var s=World.GetExistingSystemManaged<StyleSystem>();if(s!=null)s.ParallelReverse=v;}));
 }
 void UpdateParallelBindings(StyleSystem s,EdgeStyleTool tool){
  if(s!=null&&opened){signSide.Update(s.ChevronSide);signUp.Update(s.ChevronUp);signSnap.Update(s.ChevronSnap);signFlush.Update(s.ChevronFlush);}
  parallelEditing.Update(!string.IsNullOrEmpty(tool?.ParallelTrimUI));
  parallelTrim.Update(tool?.ParallelTrimUI??"");
  parallelBusy.Update(tool?.ParallelInputBusy==true);if(s==null||!opened||tool?.IsParallelLaneMode!=true)return;
  parallelRail.Update(s.RailMode);parallelBoth.Update(s.ParallelBoth);parallelEdit.Update(s.ParallelEdit);parallelHistory.Update(Mod.Options?.RecentParallelLanes??"");parallelConnect.Update(s.ParallelConnect);parallelCatalog.Update(s.ParallelCatalog);parallelAsset.Update(s.ParallelAsset);parallelStatus.Update(s.ParallelStatus);parallelDrawn.Update(s.ParallelDrawn);parallelReverse.Update(s.ParallelReverse);parallelOffset.Update(s.ParallelOffset);parallelHeight.Update(s.ParallelHeight);
 }
}}
