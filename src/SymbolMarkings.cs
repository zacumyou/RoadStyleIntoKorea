using Game.Tools;
namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  internal static bool IsSymbolKind(int kind)=>kind>=2&&kind<=4;
  internal int SymbolBrush(int kind)=>kind==3?10:kind==4?11:ManualArrowBrush;
  internal void SelectSymbol(int value){
   if(value<0||value>=12)return;
   var menu=World.GetExistingSystemManaged<EdgeMenuSystem>();
   string key=value<10?"ManualArrow":value==10?"ManualUTurn":"ManualDiamond";
   if(menu==null||!menu.Tools.TryGetValue(key,out var prefab))return;
   if(value<10)ManualArrowBrush=value;
   var tools=World.GetOrCreateSystemManaged<ToolSystem>();
   if(!(tools.activeTool is EdgeStyleTool tool)||tool.GetPrefab()!=prefab)tools.ActivatePrefabTool(prefab);
   InvalidateToolPreview();PlayStyleSound(StyleSound.Select);
  }
 }
}
