using Game;
using Game.Tools;
using Game.Prefabs;
using Unity.Entities;
namespace RoadStyleIntoKorea {
 internal static class NativeLaneGuard {
  internal static NetLanePrefab Selected(ToolSystem tools)=>
   tools?.activeTool is NetToolSystem net ? net.GetPrefab() as NetLanePrefab : null;
 }
 public partial class StyleSystem {
  NetLanePrefab lastNativeLane;
  bool NativeLaneBusy(){
   var lane=NativeLaneGuard.Selected(World.GetExistingSystemManaged<ToolSystem>());
   if(!ReferenceEquals(lastNativeLane,lane)){
    lastNativeLane=lane;
    TestTrace.Event("NETLANE_TOOL","frame="+UnityEngine.Time.frameCount+" native="+(lane==null?"exit":lane.name)+" pending="+pending.Count+" topology="+topologyDirty.Count);
   }
   return lane!=null;
  }
 }
}
