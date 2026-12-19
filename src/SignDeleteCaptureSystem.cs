using Game;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;

namespace RoadStyleIntoKorea {
 public partial class SignDeleteConfirmSystem:GameSystemBase {
  protected override void OnUpdate()=>World.GetExistingSystemManaged<StyleSystem>()?.FinishSignDeletes();
 }
 public partial class SignDeleteCaptureSystem:GameSystemBase {
  EntityQuery candidates;
  protected override void OnCreate(){base.OnCreate();candidates=GetEntityQuery(ComponentType.ReadOnly<Temp>(),ComponentType.ReadOnly<Game.Objects.Object>());}
  protected override void OnUpdate(){
   if(!(World.GetExistingSystemManaged<ToolSystem>()?.activeTool is BulldozeToolSystem)||candidates.IsEmptyIgnoreFilter)return;
   var styles=World.GetExistingSystemManaged<StyleSystem>();if(styles==null)return;
   using(var temps=candidates.ToComponentDataArray<Temp>(Allocator.Temp))foreach(var temp in temps){
    if((temp.m_Flags&(TempFlags.Delete|TempFlags.Cancel))!=TempFlags.Delete)continue;
    styles.CaptureSignDelete(temp.m_Original);
   }
  }
 }
}
