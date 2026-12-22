import catalog from "./text-catalog.json";
import panels from "./modular-panels.json";
import {symbolKeys,textSigns} from "./road-signs";
import type {LocalText} from "./localization";

const ui=(list:string)=>list.split(" ").map(x=>"UI."+x);
const lines="WhiteSolid YellowSolid DoubleYellow YellowZigzag";
const features:Record<string,string[]>={
 PolygonFill:"Keep Shoulder Automatic Manual Mode.1 Mode.2 Mode.3 Range Mirror Rotation Spacing StrokeWidth EditHint Change Delete White Yellow Blue".split(" ").map(x=>"Fill."+x),
 ParallelLane:"DetailHint Connect Edit Both Reverse Height Offset Drawn Road CSKR".split(" ").map(x=>"Parallel."+x),
 ChevronSigns:["Chevron.Flush","Chevron.Snap","Chevron.Rim","Chevron.Offset","Parallel.Height"],
 ManualArrow:symbolKeys.map(x=>"UI."+x),
 ManualText:textSigns.map((_,i)=>"UI.Sign."+i),
 ManualSpeed:ui("RoadSpeed SpeedMarking"),
 RoadEdge:ui(lines+" NoMarkings"),
 Center:ui("WhiteSolid YellowSolid DoubleYellow NoMarkings CenterYellow CenterDoubleYellow DoubleYellowDotted YellowDotted"),
 DrawLine:ui(lines+" WhiteDotted YellowDotted DoubleYellowDotted CenterYellow CenterDoubleYellow WhiteRL WhiteLR BusBlueSolid BusBlueDashed BusBlueRL BusBlueLR UTurnDotted UrbanWhiteLaneDivider TactilePaving030M SidewalkCycleStrip180M"),
 BusDivider:ui("BusBlueSolid BusBlueDashed BlueSolid BlueDashed BlueLR BlueRL WhiteRL WhiteLR"),
 MergeDivider:ui("BlueSolid BlueDashed BlueLR BlueRL WhiteRL WhiteLR"),
 SolidDivider:ui("WhiteSolid"),
 Diagnostic:ui("CaptureLocal CaptureNearby CaptureWide"),
 Gutter:ui("GutterAGrating GutterBSlots"),
 CyclePath:ui("SidewalkCycleStrip180M"),
 CrossingDistance:ui("CrosswalkTargetDistance"),
 ManualStop:ui("StopLine"),
 SideRoad:ui("SideRoadEntrance"),
 RemovePaint:ui("RestoreRemoved RemoveMarking"),
 GuideAuto:ui("AutomaticLeftTurnGuides"),
 ColorGuide:ui("BlueChevron BlueJunction PinkChevron PinkJunction LightGreenChevron LightGreenJunction GreenChevron GreenJunction"),
 SpeedHump:ui("SpeedHumpClean SpeedHumpWorn"),
 Paving:["Paving.Surfaces","Paving.Along","Paving.World","Paving.BuiltIn"],
 RedPaving:["RedPaving.0","UI.Stripes3mGap6m","RedPaving.Left"],
 Tactile:ui("TactilePaving030M"),
 Eyedropper:ui("Preset.Pick Preset.ShiftPick Preset.DragApply"),
 PresetLibrary:ui("Preset.Save Preset.Rename Preset.Load Preset.Delete Preset.Undo Preset.Targets"),
 UTurn:ui("UTurnZone UTurnDotted")
};
const synonyms:Record<string,string>={
 "Fill.Keep":"정차 금지 구역 꼬리물기 방지 교차로 노란 박스 yellow box box junction",
 "Fill.Mode.2":"빗금 사선 해칭 분기부 합류부 hatch hatching",
 "Fill.Mode.3":"갈매기 무늬 브이자 chevron",
 "Parallel.Edit":"늘리기 끊기 자르기 연장 trim extend",
 "Parallel.DetailHint":"ctrl 클릭 정밀 배치",
 "Chevron.Flush":"방음벽 부착 noise barrier sound wall",
 "UI.DiamondMarking":"마름모 다이아 diamond"
};
const extra:Record<string,string[][]>={
 ParallelLane:[["방음벽","Noise barrier","sound wall"],["가드레일","Guardrail","방호 울타리"],["울타리","Fence","펜스"]],
 ChevronSigns:[["발광","LED","조명"],["V자","V-shaped","브이"],["좌회전","Left turn",""],["우회전","Right turn",""]],
 ModularSigns:[["보조표지","Supplementary signs","보조판"],["제한속도","Speed limit","최고속도"],["발광","LED",""]],
 Diagnostic:[["도로 진단 기록","Network capture","로그 log"]],
 ManualSpeed:[["제한속도","Speed limit","최고속도"]]
};
export const compact=(s:string)=>s.toLowerCase().replace(/[\s·.\-_/]+/g,"");
type Entry={item:string[],category:string,fields:{label:string,terms:string[]}[]};
export function indexTools(items:string[][],groups:[string,string[]][],t:LocalText,ko:boolean,asset:(name:string)=>string){
 return items.map(item=>{
  const key=item[0],category=t(groups.find(g=>g[1].includes(key))?.[0]||"RSIK.UI.AllTools");
  const fields:Entry["fields"]=[];
  function add(label:string,...terms:string[]){fields.push({label,terms:[label,...terms].filter(Boolean).map(compact)});}
  add(t("RSIK.UI.Tool."+key),...item.slice(0,3));
  for(const short of features[key]||[]){
   const id="RSIK."+short;
   const label=t(id);
   if(label!==id)add(label,(catalog.ko as Record<string,string>)[id],(catalog.en as Record<string,string>)[id],synonyms[short]);
  }
  for(const [kr,en,alias] of extra[key]||[])add(ko?kr:en,kr,en,alias);
  if(key==="ModularSigns")for(const p of panels)add(asset(p.name)||(ko?p.label:p.name),p.label,p.name);
  add(category);
  return {item,category,fields};
 });
}
export function searchTools(index:Entry[],query:string){
 const q=compact(query),parts=query.split(/\s+/).map(compact).filter(Boolean);
 const hits=new Map<string,{score:number,detail:string,category:string}>();
 if(!q)return hits;
 for(const {item,category,fields} of index){
  const rank=(terms:string[],word:string)=>terms.reduce((best,s)=>Math.min(best,s===word?0:s.startsWith(word)?1:s.includes(word)?2:9),9);
  let score=99,labels:string[]=[];
  for(let i=0;i<fields.length;i++){
   const r=rank(fields[i].terms,q);
   if(r===9)continue;
   const priority=r*2+(i?1:0);
   if(priority<score){score=priority;labels=[];}
   if(priority===score&&i&&labels.length<2&&!labels.includes(fields[i].label))labels.push(fields[i].label);
  }
  if(score===99&&parts.length>1&&parts.every(word=>{
   const match=fields.find(f=>rank(f.terms,word)<9);
   if(match&&match!==fields[0]&&!labels.includes(match.label))labels.push(match.label);
   return !!match;
  }))score=7;
  if(score<99)hits.set(item[0],{score,detail:labels.join(" · "),category});
 }
 return hits;
}
