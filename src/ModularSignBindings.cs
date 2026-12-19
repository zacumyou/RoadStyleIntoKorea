using Colossal.UI.Binding;
namespace RoadStyleIntoKorea {
 public partial class RoadMenuUI {
  ValueBinding<int> modularSpec,modularTarget,modularSize;
  ValueBinding<bool> modularEdit,modularPinned;
  ValueBinding<int> modularLiveSpeed;
  ValueBinding<string> modularIcons,modularAdvice,modularError;
  bool modularWasActive;
  (int,int,int,int,bool,bool) lastStack;
  ValueBinding<string> modularStack;
  int lastStackSpeed;
  int modularCatalogSize;
  void InitializeModularBindings(){
   const string group="RoadStyleIntoKorea";
   AddBinding(modularSize=new ValueBinding<int>(group,"modularSize",StyleSystem.ModularSizeMode));
   AddBinding(new TriggerBinding<int>(group,"modularSetSize",value=>{
    World.GetExistingSystemManaged<StyleSystem>()?.ResizeSign(value);
   }));
   AddBinding(modularStack=new ValueBinding<string>(group,"modularStack",""));
   AddBinding(new TriggerBinding<int>(group,"modularAction",value=>{
    if(modularWasActive)World.GetExistingSystemManaged<StyleSystem>()?.SignAction(value);
   }));
   AddBinding(new TriggerBinding<int>(group,"modularPick",value=>{
    if(!modularWasActive)return;
    int action=value>>21;
    // Cohtml's onSelect may omit the mouse event. Check native keys as a fallback.
    var keys=UnityEngine.InputSystem.Keyboard.current;
    if(action==0&&keys!=null)action=keys.leftCtrlKey.isPressed||keys.rightCtrlKey.isPressed?2:
     keys.leftShiftKey.isPressed||keys.rightShiftKey.isPressed?1:0;
    World.GetExistingSystemManaged<StyleSystem>()?.PickPanel(value&0x1fffff,action);
   }));
   AddBinding(modularTarget=new ValueBinding<int>(group,"modularTarget",0));
   AddBinding(modularSpec=new ValueBinding<int>(group,"modularSpec",ModularSignSpec.AutoSpeed));
   AddBinding(modularEdit=new ValueBinding<bool>(group,"modularEdit",false));
   AddBinding(modularIcons=new ValueBinding<string>(group,"modularIcons","{}"));
   AddBinding(modularLiveSpeed=new ValueBinding<int>(group,"modularLiveSpeed",0));
   AddBinding(modularPinned=new ValueBinding<bool>(group,"modularPinned",false));
   AddBinding(new TriggerBinding<bool>(group,"modularPin",value=>{
    if(modularWasActive)World.GetExistingSystemManaged<StyleSystem>()?.SignAdvice.SetPinned(value);
   }));
   AddBinding(modularAdvice=new ValueBinding<string>(group,"modularAdvice",""));
   AddBinding(modularError=new ValueBinding<string>(group,"modularError",""));
   AddBinding(new TriggerBinding<int>(group,"modularSelect",value=>{
    var system=World.GetExistingSystemManaged<StyleSystem>();if(system==null||!ModularSignSpec.Valid(value))return;
    system.ModularSelection=ModularSignSpec.Normalize(value);system.ModularFailure="";
    if(ModularSignSpec.Mount(value)==1)system.ModularReplaceMount=false;
   }));
   AddBinding(new TriggerBinding<bool>(group,"modularReplace",value=>{
    var system=World.GetExistingSystemManaged<StyleSystem>();system?.SetSignEditMode(value);
   }));
  }
  void UpdateModularBindings(StyleSystem system,EdgeStyleTool tool){
   bool active=system!=null&&tool?.ManualDecalKind==ManualDecalChoice.Modular;
   if(active){
    if(!modularWasActive||modularCatalogSize!=system.ModularCatalogSize){
     modularIcons.Update(system.ModularIcons());modularCatalogSize=system.ModularCatalogSize;
    }
    modularSize.Update(system.CurrentSize);
    var snap=system.SignSnapshot();
    if(!modularWasActive||!lastStack.Equals(snap)||lastStackSpeed!=system.SignAdvice.Speed){
     lastStackSpeed=system.SignAdvice.Speed;
     lastStack=snap;
     modularStack.Update($"{snap.Item1},{snap.Item2},{snap.Item3},{snap.Item4},{(snap.Item5?1:0)},{(snap.Item6?1:0)},{system.LowClearance()}");
    }
    modularTarget.Update(system.ModularTarget);
    modularSpec.Update(system.ModularSelection);modularEdit.Update(system.ModularReplaceMount);
    modularAdvice.Update(system.SignAdvice.Text);
    modularPinned.Update(system.SignAdvice.Pinned);
    modularLiveSpeed.Update(system.SignAdvice.Speed);
    modularError.Update(system.ModularFailure);
   }else if(modularWasActive){
    if(system!=null){system.SetSignEditMode(false);system.SignAdvice.Reset();system.ModularFailure="";}
    modularAdvice.Update("");modularPinned.Update(false);modularLiveSpeed.Update(0);
   }
   modularWasActive=active;
  }
 }
 public partial class StyleSystem {internal int ModularCatalogSize=>assets.Named.Count;}
}
