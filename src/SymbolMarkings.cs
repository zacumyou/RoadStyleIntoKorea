using Game.Tools;
namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  internal static bool IsSymbolKind(int kind)=>kind>=2&&kind<=4;
  // UI slots 10 and 11 are the existing separate U-turn and diamond tools.
  internal static int SymbolCount=>ManualArrowSymbols.Length+2;
  internal int SymbolBrush(int kind)=>kind==3?10:kind==4?11:ManualArrowBrush<10?ManualArrowBrush:ManualArrowBrush+2;
  internal void SelectSymbol(int value){
   if(value<0||value>=SymbolCount)return;
   var menu=World.GetExistingSystemManaged<EdgeMenuSystem>();
   string key=value<10||value>=12?"ManualArrow":value==10?"ManualUTurn":"ManualDiamond";
   if(menu==null||!menu.Tools.TryGetValue(key,out var prefab))return;
   if(value<10||value>=12)ManualArrowBrush=value<10?value:value-2;
   var tools=World.GetOrCreateSystemManaged<ToolSystem>();
   if(!(tools.activeTool is EdgeStyleTool tool)||tool.GetPrefab()!=prefab)tools.ActivatePrefabTool(prefab);
   InvalidateToolPreview();PlayStyleSound(StyleSound.Select);
  }
 }
}
