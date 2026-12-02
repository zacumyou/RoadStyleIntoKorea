using Colossal.UI.Binding;
namespace RoadStyleIntoKorea {
 public partial class RoadMenuUI {
    ValueBinding<string> pavingCatalog,pavingId;
    ValueBinding<bool> pavingWorld;
    void InitializePavingBindings(){
        const string group="RoadStyleIntoKorea";
        AddBinding(pavingCatalog=new ValueBinding<string>(group,"pavingCatalog","[]"));
        AddBinding(pavingId=new ValueBinding<string>(group,"pavingId","1"));
        AddBinding(pavingWorld=new ValueBinding<bool>(group,"pavingWorld",false));
        AddBinding(Tracked<string>(group,"pavingId",id=>{
            var s=World.GetExistingSystemManaged<StyleSystem>();
            if(s!=null&&s.SelectPavingId(id)){pavingId.Update(s.BrushPavingId);QueuePreferenceSave();}
        }));
        AddBinding(Tracked<bool>(group,"pavingWorld",value=>{
            if(Mod.Options==null)return;
            Mod.Options.PavingWorldLocked=value;pavingWorld.Update(value);QueuePreferenceSave();
        }));
    }
    void UpdatePavingBindings(StyleSystem s,EdgeStyleTool tool){
        if(tool?.IsPavingMode!=true||s==null||Mod.Options==null)return;
        pavingId.Update(s.BrushPavingId);pavingWorld.Update(Mod.Options.PavingWorldLocked);pavingCatalog.Update(s.SurfaceCatalog);
    }
 }
}