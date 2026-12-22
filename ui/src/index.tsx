import {FillDistance} from "./fill-distance";
import {ValueUnit} from "ui-units";
import modularSignIcon from "./modular-sign.svg";
import {ModularSigns} from "./modular-signs";
import {CategoryIcon} from "./category-icon";
import {compact,indexTools,searchTools} from "./tool-search";
import {SearchField} from "./search-field";
import {MotionSection, useSurfaceMotion} from "./surface-motion";
import {ToolLabel} from "./tool-label";
import {AuxSheet} from "./aux-sheet";

import {ParallelTrimOverlay} from "./parallel-trim";
import {PavingPicker} from './paving-picker';
import {FillContext} from './fill-context';
import {useCardPhase} from "./use-card-phase";
import {LoadProgress} from './load-progress';
import {useRecent} from './use-recent';
import presetLibrary from './preset-library.svg';
import eyedropper from "./eyedropper.svg";
import {StylePresets} from "./style-presets";
import diagnostic from "./diagnostic.svg";
import {localeAttributes,localize,LocalText} from "./localization";
import './panel-layout.js';
import plusIcon from './plus.svg';
import minusIcon from './minus.svg';
import React from "react";
import {useMenuPlacement} from "./use-menu-placement";
import {ModRegistrar} from "cs2/modding";
import {bindValue,trigger,useValue} from "cs2/api";
import {Tooltip} from "cs2/ui";
import {FloatingButton,Button,Tab,navigateTabs} from "./controls";
import {useLocalization} from "cs2/l10n";
import tactile from "./tactile.svg";import cyclePath from "./cycle-path.svg";
import layoutHorizontal from './layout-horizontal.svg';import layoutVertical from './layout-vertical.svg';import layoutIcons from './layout-icons.svg';import layoutLabels from './layout-labels.svg';
import menu from "./menu.svg";
import edge from "./edge.svg";
import keepIcon from "./keep-clear.svg";
import shoulderIcon from "./fill-shoulder.svg";
import center from "./center.svg";
import crossing from "./crossing.svg";
import paving from "./paving.svg";
import curb from "./curb.svg"; import gutter from "./gutter.svg";
import sideRoad from "./side-road.svg";import bridgeJoint from "./bridge-joint.svg";import hump from "./speed-hump.svg";
import uturn from "./uturn.svg";
import redPaving from "./red-paving.svg";
import colorGuide from "./color-guide.svg";import guide from "./guide.svg";import drawLine from "./draw-line.svg";
import polygonFill from "./polygon-fill.svg";
import chevronSigns from "./chevron-signs.svg";import parallelLane from "./parallel-lane.svg";import {ParallelLanes} from "./parallel-lanes";
import fillAuto from "./fill-auto.svg";import fillManualIcon from "./fill-manual.svg";import rotateCcw from "./rotate-ccw.svg";import rotateCw from "./rotate-cw.svg";
import guideAuto from "./guide-auto.svg";
import approach from "./approach.svg";
import manualStop from "./manual-stop.svg";
import manualArrow from "./manual-arrow.svg";
import manualUTurn from "./manual-uturn.svg";
import manualDiamond from "./manual-diamond.svg";
import addAll from "./add-all.svg";
import removeAll from "./remove-all.svg";
import removePaint from "./remove-paint.svg"; import close from "./close.svg";
import styles from "./menu.module.css";
import {RoadSigns} from './road-signs';
import speedIcon from './manual-speed.svg';import textIcon from './manual-text.svg';
import mergeDivider from './merge-divider.svg';import busDivider from './bus-divider.svg';
import crossingDistance from './crossing-distance.svg';
import solidDivider from "./solid-divider.svg";
import {BrushHint} from "./brush-hint";
const fillStatus$=bindValue<string>("RoadStyleIntoKorea","signHover","");
const fillProblems=["RSIK.Fill.Changed","RSIK.Fill.ManualInvalid","RSIK.Fill.Tip","RSIK.Fill.Unavailable"];
const signSide$=bindValue<number>("RoadStyleIntoKorea","chevronSide",0);
const signUp$=bindValue<number>("RoadStyleIntoKorea","chevronUp",0);
const signFlush$=bindValue<boolean>("RoadStyleIntoKorea","chevronFlush",false);
const signSnap$=bindValue<boolean>("RoadStyleIntoKorea","chevronSnap",true);
const fillRange$=bindValue<number>("RoadStyleIntoKorea","fillRange",24);
const fillKeep$=bindValue<boolean>("RoadStyleIntoKorea","fillKeep",false);
const fillShoulder$=bindValue<boolean>("RoadStyleIntoKorea","fillShoulder",false);
const fillManual$=bindValue<boolean>("RoadStyleIntoKorea","fillManual",false);
const fillEditing$=bindValue<boolean>("RoadStyleIntoKorea","fillEditing",false);
const fillValid$=bindValue<boolean>("RoadStyleIntoKorea","fillValid",false);
const fillBusy$=bindValue<boolean>("RoadStyleIntoKorea","fillBusy",false);
const fillAngle$=bindValue<number>("RoadStyleIntoKorea","fillAngle",0);
const fillDecal$=bindValue<number>("RoadStyleIntoKorea","fillDecal",0);
const fillWidth$=bindValue<number>("RoadStyleIntoKorea","fillWidth",.15);
const fillSpacing$=bindValue<number>("RoadStyleIntoKorea","fillSpacing",1.5);
const fillMirror$=bindValue<boolean>("RoadStyleIntoKorea","fillMirror",false);
const lineFill$=bindValue<number>("RoadStyleIntoKorea","lineFill",0);
const query$=bindValue<string>("RoadStyleIntoKorea","menuQuery","");
const open$=bindValue<boolean>("RoadStyleIntoKorea","open",false);
const selected$=bindValue<string>("RoadStyleIntoKorea","selected","");
const guideReady$=bindValue<boolean>("RoadStyleIntoKorea","guideReady",false);
const guideStep$=bindValue<number>("RoadStyleIntoKorea","guideStep",0);
const command=(s:string)=>trigger("RoadStyleIntoKorea","command",s);
const items=[['ModularSigns','교통표지 설치','Traffic signs',modularSignIcon],['ChevronSigns','갈매기표지','Chevron signs',chevronSigns],['ParallelLane','평행 넷레인 만들기','Parallel net lanes',parallelLane],['Eyedropper','스포이드','Style eyedropper',eyedropper],['PresetLibrary','스포이드 관리','Manage styles',presetLibrary],['Diagnostic','도로 진단','Network capture',diagnostic],['RedPaving','적색 포장','Red pavement',redPaving],['RoadEdge','가장자리','Edge lines',edge],['Center','중앙선','Center lines',center],['Crosswalk','횡단보도','Crosswalks',crossing],['Paving','보도블록','Sidewalk paving',paving],['Curb','경계석','Curb',curb],['Gutter','배수로','Gutter',gutter],['SolidDivider','실선으로 바꾸기','Solid lane divider',solidDivider],['MergeDivider','합류 구분선','Merge divider',mergeDivider],['BusDivider','버스 구분선','Bus divider',busDivider],['UTurn','유턴 점선','U-turn zone',uturn],['Approach','데칼 자동 생성','Auto decals',approach],['ManualStop','정지선','Stop line',manualStop],['ManualArrow','화살표 유턴 다이아몬드 표지','Arrow U-turn diamond marking',manualArrow],['ManualSpeed','속도 표지','Speed marking',speedIcon],['ManualText','글자 표지','Text marking',textIcon],['Guide','유도선 추가','Guide editor',guide],['GuideAuto','자동 그리기','Automatic guides',guideAuto],['AddAll','모두 추가','Add all',addAll],['RemoveAll','모두 제거','Remove all',removeAll],['RemovePaint','하나씩 표시 제거','Remove marking',removePaint],['SideRoad','샛길 만들기','Side road entrance',sideRoad],['SpeedHump','방지턱','Speed hump',hump],['BridgeJoint','교량 신축이음','Bridge expansion joint',bridgeJoint],['Tactile','점자블록','Tactile paving',tactile],['CyclePath','보도 자전거도로','Sidewalk cycle strip',cyclePath],['CrossingDistance','횡단보도 거리','Crosswalk distance',crossingDistance],['DrawLine','차선 그리기','Draw lane lines',drawLine],['PolygonFill','채우기','Fill markings',polygonFill],['ColorGuide','컬러 유도선','Color guidance',colorGuide]];
// Older Korean locale packs can still return the pre-split category names.
const categoryKo:Record<string,string>={"RSIK.UI.AllTools":"모두","RSIK.UI.Group.1":"횡단보도","RSIK.UI.Group.3":"보도블럭","RSIK.UI.Group.4":"종합 관리"};
const categories: [string,string[]][]=[
 ["RSIK.UI.Group.0",["RoadEdge","Center","SolidDivider","MergeDivider","BusDivider","UTurn","DrawLine","PolygonFill"]],
 ["RSIK.UI.Group.1",["Crosswalk","CrossingDistance"]],
 ["RSIK.UI.Group.6",["Guide","GuideAuto","ColorGuide"]],
 ["RSIK.UI.Group.2",["RedPaving","ManualStop","ManualArrow","ManualSpeed","ManualText","SpeedHump","BridgeJoint","Approach"]],
 ["RSIK.UI.Group.3",["Paving","Tactile","CyclePath","Curb","SideRoad"]],
 ["RSIK.UI.Group.7",["Gutter","ParallelLane","ModularSigns","ChevronSigns"]],
 ["RSIK.UI.Group.4",["Eyedropper","PresetLibrary","AddAll","RemovePaint","RemoveAll","Diagnostic"]],
];
function MenuButton(){const open=useValue(open$),busy=useValue(fillBusy$);return <Tooltip tooltip="Road Style Into Korea"><FloatingButton disabled={busy} data-rsik-top="true" src={menu} tinted={false} selected={open} onSelect={()=>command('menu')}/></Tooltip>;}
function Menu(){
 React.useLayoutEffect(()=>{const node=document.querySelector('[data-rsik-root]'); window.csPanelLayoutV1.add(node, '[data-rsik-menu]'); window.csPanelLayoutV1.moved(node);});
 const signSide=useValue(signSide$),signUp=useValue(signUp$),signSnap=useValue(signSnap$),signFlush=useValue(signFlush$);
 const fillStatus=useValue(fillStatus$),fillKeep=useValue(fillKeep$),fillShoulder=useValue(fillShoulder$),fillManual=useValue(fillManual$),fillRange=useValue(fillRange$),fillValid=useValue(fillValid$),fillEditing=useValue(fillEditing$),fillBusy=useValue(fillBusy$);
 const fillMode=useValue(lineFill$),fillDecal=useValue(fillDecal$),fillSpacing=useValue(fillSpacing$),fillWidth=useValue(fillWidth$),fillMirror=useValue(fillMirror$),fillAngle=useValue(fillAngle$);
 const [library,setLibrary]=React.useState(false);
 const [category,setCategory]=React.useState(-1);
 const {recent,remember}=useRecent('tools',id=>items.some(item=>item[0]===id));
 const {layout,position,shell,drag,setLayout}=useMenuPlacement();
 const {translate}=useLocalization();const ko=translate('RSIK.Menu.Language','en')==='ko';const t=localize(translate,ko);
 const query=useValue(query$)||"",term=compact(query);
 const index=React.useMemo(()=>term?indexTools(items,categories,t,ko,name=>translate("Assets.NAME["+name+"]","")||""):[],[!!term,translate,ko]);
 const hits=React.useMemo(()=>searchTools(index,query),[index,query]);
 const matches=(item:string[])=>!term||hits.has(item[0]);
 const results=items.filter(matches).sort((a,b)=>(hits.get(a[0])?.score||0)-(hits.get(b[0])?.score||0));
 const activeCategory=term?-1:category;
 const [offset,setOffset]=React.useState(0);
 const recentItems=recent.map(id=>items.find(item=>item[0]===id)!).filter(matches);
 const capacity=layout%2?12:6;
 const limit=Math.max(0,recentItems.length-capacity),start=Math.min(offset,limit);
 React.useEffect(()=>setOffset(0),[recent[0],layout]);
 const slide=(n:number)=>setOffset(Math.max(0,Math.min(limit,start+n)));
 function chooseCategory(value:number){if(query)trigger('RoadStyleIntoKorea','menuSearch','');setCategory(value);}
 const open=useValue(open$),rawSelected=useValue(selected$),selected=['RSIKManualUTurnTool','RSIKManualDiamondTool'].includes(rawSelected)?'RSIKManualArrowTool':rawSelected,ready=useValue(guideReady$),step=useValue(guideStep$);const renderTool=(([key,korean,english,icon]:string[])=><div key={key} data-rsik-tool={key} className={term?styles.resultCell:styles.toolCell}><Tooltip tooltip={t('RSIK.UI.Tool.'+key)}><Button disabled={fillBusy} className={(term?styles.resultButton:styles.tool)+' '+((key==='PresetLibrary'?library:selected==='RSIK'+key+'Tool')?styles.selected:'')} aria-label={t('RSIK.UI.Tool.'+key)} selected={key==='PresetLibrary'?library:selected==='RSIK'+key+'Tool'} onSelect={()=>{if(key==='PresetLibrary'?!library:selected!=='RSIK'+key+'Tool')remember(key);if(key==='PresetLibrary'){setLibrary(!library);command('exit');}else {setLibrary(false);command(key);}}}><img src={icon} alt=""/>{term?<span className={styles.resultText}><strong>{t('RSIK.UI.Tool.'+key)}</strong><span>{hits.get(key)?.detail||hits.get(key)?.category}</span></span>:<ToolLabel text={t('RSIK.UI.Tool.'+key)}/>}</Button></Tooltip></div>);const menuMotion=useSurfaceMotion(open?selected:null);
 const shownSelected=menuMotion.displayed??selected;
 function renderToolGroup(group:string[][]){
  if(layout!==0)return <div className={styles.toolGrid}>{group.map(renderTool)}</div>;
  const rows:React.ReactNode[]=[];
  for(let i=0;i<group.length;i+=2){
   rows.push(<div className={styles.toolPair} key={group[i][0]}>
    {renderTool(group[i])}
    {group[i+1]?renderTool(group[i+1]):<div aria-hidden="true" className={styles.toolCell}/>}
   </div>);
  }
  return rows;
 }
 const auxMotion=useSurfaceMotion(['RSIKModularSignsTool','RSIKPavingTool','RSIKTactileTool','RSIKCyclePathTool','RSIKParallelLaneTool','RSIKChevronSignsTool','RSIKPolygonFillTool'].includes(shownSelected)?shownSelected:null);
 const presetMotion=useSurfaceMotion(library?'library':shownSelected==='RSIKEyedropperTool'?'eyedropper':null);
 const signMotion=useSurfaceMotion(['RSIKManualArrowTool','RSIKManualSpeedTool','RSIKManualTextTool'].includes(shownSelected)?shownSelected:null);
 const auxTool=auxMotion.displayed;
 const cardPhase=useCardPhase(open&&fillBusy,220);
 const [sheetCollapsed,setSheetCollapsed]=React.useState(false);
 React.useLayoutEffect(()=>{setSheetCollapsed(false);},[selected,open]);
 const hasAuxPanel=auxTool!==null;
 const locked=fillBusy||!open;
 const blockLocked=(event:React.SyntheticEvent)=>{if(locked){event.preventDefault();event.stopPropagation();}};
 if(menuMotion.displayed===null)return null;
return <div {...localeAttributes(translate)} {...menuMotion.props} ref={shell} data-rsik-root="true" data-locked={locked?"yes":"no"} aria-busy={fillBusy} onMouseDownCapture={blockLocked} onMouseUpCapture={blockLocked} onClickCapture={blockLocked} onKeyDownCapture={blockLocked} className={styles.menuShell+' '+(layout%2?styles.horizontal:'')+' '+(layout>=2?styles.iconsOnly:'')} style={position?{left:position.x,top:position.y,right:'auto'}:undefined}><div className={styles.panel} data-rsik-menu="true" data-aux-open={hasAuxPanel} data-aux-collapsed={sheetCollapsed} role="region" aria-label="Road Style Into Korea"><div className={styles.header} onMouseDown={e=>{if(e.button!==0||(e.target instanceof Element&&e.target.closest('button')))return;const r=shell.current?.getBoundingClientRect();if(r){window.csPanelLayoutV1.drag(shell.current);e.preventDefault();drag.current={x:e.clientX,y:e.clientY,left:r.left,top:r.top};}}}><span className={styles.title}>Road Style Into Korea</span><div className={styles.headerActions}><Tooltip tooltip={t("RSIK.UI.VerticalHorizontal")}><Button disabled={fillBusy} className={styles.layoutButton} onSelect={()=>setLayout(layout^1)} aria-pressed={!!(layout%2)} aria-label={t("RSIK.UI.VerticalHorizontal")}><img src={layout%2?layoutHorizontal:layoutVertical} alt=""/></Button></Tooltip><Tooltip tooltip={t("RSIK.UI.IconsOnlyShowLabels")}><Button disabled={fillBusy} className={styles.layoutButton} onSelect={()=>setLayout(layout^2)} aria-pressed={layout>=2} aria-label={t("RSIK.UI.IconsOnlyShowLabels")}><img src={layout>=2?layoutIcons:layoutLabels} alt=""/></Button></Tooltip><Button disabled={fillBusy} className={styles.close} onSelect={()=>command('menu')} aria-label={t("RSIK.UI.Close")}><img src={close} alt=""/></Button></div></div>
<div className={styles.menuWorkspace}><div className={styles.menuBody}><div data-menu-background="true" className={styles.searchRow}><SearchField value={query} label={t("RSIK.UI.SearchTools")} clearLabel={t("RSIK.UI.ClearSearch")} disabled={fillBusy} onChange={value=>trigger('RoadStyleIntoKorea','menuSearch',value)}/>{term&&<span className={styles.resultCount} role="status">{hits.size}</span>}</div>{!term&&<div data-menu-background="true" className={styles.categoryTabs} role="tablist" aria-label={ko?categoryKo["RSIK.UI.AllTools"]:t("RSIK.UI.AllTools")} onKeyDown={navigateTabs}><Tab disabled={fillBusy} selected={activeCategory===-1} onSelect={()=>chooseCategory(-1)}><span className={styles.categoryLabel}><CategoryIcon labelKey={"RSIK.UI.AllTools"}/><span>{ko?categoryKo["RSIK.UI.AllTools"]:t("RSIK.UI.AllTools")}</span></span></Tab>{categories.map(([title],i)=><Tab disabled={fillBusy} key={i} selected={activeCategory===i} onSelect={()=>chooseCategory(i)}><span className={styles.categoryLabel}><CategoryIcon labelKey={title}/><span>{ko&&categoryKo[title]||t(title)}</span></span></Tab>)}</div>}{!term&&category===-1&&recent.some(id=>matches(items.find(item=>item[0]===id)!))&&<div data-menu-background="true" className={styles.recentTools}><div className={styles.recentHead}><div className={styles.groupTitle}>{t('RSIK.UI.Recent')}</div>{limit>0&&[-1,1].map(dir=><Button key={dir} disabled={dir<0?!start:start===limit} aria-label={dir<0?(ko?'이전 최근 도구':'Previous recent tools'):(ko?'다음 최근 도구':'Next recent tools')} onSelect={()=>slide(dir*capacity)}><i className={dir<0?styles.prevRecent:styles.nextRecent}/></Button>)}</div><div className={styles.toolGrid} onWheel={e=>{if(limit){e.stopPropagation();slide(Math.sign(e.deltaY||e.deltaX));}}}>{recentItems.slice(start,start+capacity).map(renderTool)}</div></div>}<div data-menu-background="true" key={term||" "} className={term?styles.resultList:styles.toolList+(layout===0?" "+styles.pairedList:"")}>{term?results.map(renderTool):categories.map(([title,keys],index)=>{if(activeCategory!==-1&&activeCategory!==index)return null;const group=keys.map(key=>items.find(item=>item[0]===key)!).filter(matches);return group.length>0?<div key={index} className={(layout===0?styles.pairGroup:styles.tools)+' '+styles.group}>{activeCategory===-1&&<div className={styles.groupTitle}>{ko&&categoryKo[title]||t(title)}</div>}{renderToolGroup(group)}</div>:null;})}{!items.some(matches)&&<div className={styles.hint}>{t("RSIK.UI.NoMatchingTools")}</div>}</div></div>{auxTool&&<AuxSheet motion={auxMotion} ownScroll={auxTool==="RSIKParallelLaneTool"} key={auxTool} layout={layout} toggleLabel={t(sheetCollapsed?'RSIK.UI.ExpandPanel':'RSIK.UI.CollapsePanel')} resizeLabel={t("RSIK.UI.ResizeToolPanel")} expanded={!sheetCollapsed} onToggle={()=>setSheetCollapsed(v=>!v)} title={auxTool==='RSIKPolygonFillTool'?t(fillEditing?"RSIK.Fill.EditingTitle":"RSIK.Fill.Title"):t('RSIK.UI.Tool.'+auxTool.slice(4,-4))} closeLabel={t('RSIK.UI.Close')} disabled={fillBusy} initialHeight={(auxTool==='RSIKModularSignsTool'?514:auxTool==='RSIKParallelLaneTool'?544:auxTool==='RSIKChevronSignsTool'?218:auxTool==='RSIKPolygonFillTool'?(fillKeep?186:(!fillEditing?34:0)+(fillMode===2?410:370)+(!fillShoulder&&!fillManual&&!fillEditing?44:0)):auxTool==='RSIKPavingTool'?368:118)}>{(auxTool==='RSIKTactileTool'||auxTool==='RSIKCyclePathTool')&&<div className={styles.fillControls}><Button onSelect={()=>command(auxTool==='RSIKTactileTool'?'TactileDraw':'CyclePathDraw')}><img className={styles.parallelConnectIcon} src={drawLine}/>{t('RSIK.UI.Tool.DrawLine')}</Button></div>}{auxTool==='RSIKModularSignsTool'&&<ModularSigns ko={ko}/>}{auxTool==='RSIKParallelLaneTool'&&<ParallelLanes/>}
{auxTool==='RSIKChevronSignsTool'&&<div className={styles.fillControls}>
 <div className={styles.modeButtons}><Button selected={!signSnap} aria-pressed={!signSnap} onSelect={()=>trigger("RoadStyleIntoKorea","chevronSnap",false)}>{t("RSIK.Chevron.Rim")}</Button>
<Button selected={signSnap&&!signFlush} aria-pressed={signSnap&&!signFlush} onSelect={()=>trigger("RoadStyleIntoKorea","chevronSnap",true)}>{t("RSIK.Chevron.Snap")}</Button>
<Button selected={signFlush} aria-pressed={signFlush} onSelect={()=>trigger("RoadStyleIntoKorea","chevronFlush",true)}>{t("RSIK.Chevron.Flush")}</Button></div>
 <div className={styles.parallelAdjustments}>
 {([["chevronSide","RSIK.Chevron.Offset",signSide,-50,50],["chevronUp","RSIK.Parallel.Height",signUp,-30,100]] as const).map(([key,label,value,min,max])=>
  <div key={key} className={styles.parallelAdjustment} role="group" aria-label={t(label)}>
   <span className={styles.parallelAdjustmentLabel}>{t(label)}</span>
   <div className={styles.parallelStepper}>
    <Button disabled={value<=min} aria-label={t(label)+" −"} onSelect={()=>trigger("RoadStyleIntoKorea",key,value-1)}><img src={minusIcon} alt=""/></Button>
    <strong><ValueUnit value={(value/10).toFixed(1)} unit="m"/></strong>
    <Button disabled={value>=max} aria-label={t(label)+" +"} onSelect={()=>trigger("RoadStyleIntoKorea",key,value+1)}><img src={plusIcon} alt=""/></Button>
   </div>
  </div>)}
 </div>
 <div className={styles.modeButtons}><Button disabled={!signSide&&!signUp} onSelect={()=>{trigger("RoadStyleIntoKorea","chevronSide",0);trigger("RoadStyleIntoKorea","chevronUp",0)}}>{t("RSIK.Chevron.Reset")}</Button></div>
</div>}{auxTool==='RSIKPavingTool'&&<PavingPicker/>}{auxTool==='RSIKPolygonFillTool'&&<div className={styles.fillControls}><div className={styles.modeButtons}>{[false,true].map(v=><Button className={styles.fillAreaMode} key={String(v)} disabled={fillBusy||fillEditing} selected={!fillKeep&&!fillShoulder&&fillManual===v} aria-pressed={!fillKeep&&!fillShoulder&&fillManual===v} onSelect={()=>trigger("RoadStyleIntoKorea","fillManual",v)}><img src={v?fillManualIcon:fillAuto} aria-hidden="true"/>{t(v?"RSIK.Fill.Manual":"RSIK.Fill.Automatic")}</Button>)}<Button className={styles.fillAreaMode} disabled={fillBusy||fillEditing} selected={fillShoulder} aria-pressed={fillShoulder} onSelect={()=>trigger("RoadStyleIntoKorea","fillShoulder",true)}><img src={shoulderIcon} aria-hidden="true"/>{t("RSIK.Fill.Shoulder")}</Button><Button className={styles.fillAreaMode} disabled={fillBusy||fillEditing} selected={fillKeep} aria-pressed={fillKeep} onSelect={()=>trigger("RoadStyleIntoKorea","fillKeep",true)}><img src={keepIcon} aria-hidden="true"/>{t("RSIK.Fill.Keep")}</Button></div>
{!fillKeep&&<>
{!fillShoulder&&!fillManual&&!fillEditing&&<FillDistance label={t("RSIK.Fill.Range")} value={fillRange} disabled={fillBusy}/>}
<div className={styles.modeButtons}>{[1,2,3].map(v=><Button disabled={fillBusy||(fillShoulder&&!fillEditing&&v!==2)} key={v} selected={fillMode===v} aria-pressed={fillMode===v} onSelect={()=>trigger("RoadStyleIntoKorea","lineFill",v)}>{t("RSIK.Fill.Mode."+v)}</Button>)}</div>
<div className={styles.modeButtons} role="group" aria-label={t('RSIK.Fill.Change')}>
 {['White','Yellow','Blue'].map((key,index)=>{
  const decal=index+1;
  return <Button key={key} className={styles.fillColorButton} disabled={fillBusy} selected={fillDecal===decal} aria-pressed={fillDecal===decal} onSelect={()=>trigger('RoadStyleIntoKorea','fillDecal',decal)}>
   <span className={styles.fillSwatch} style={{backgroundColor:['#fafafa','#c09830','#4495df'][index]}} aria-hidden="true"/>{t('RSIK.Fill.'+key)}
  </Button>;
 })}
</div><div className={styles.fillOptions}>{fillMode>0&&<><span>{t("RSIK.Fill.Spacing")}</span><Button disabled={fillBusy||fillSpacing<=.5} aria-label={t("RSIK.Fill.Tighter")} onSelect={()=>trigger("RoadStyleIntoKorea","fillSpacing",fillSpacing-.25)}><img className={styles.stepIcon} src={minusIcon} alt=""/></Button><strong className={styles.fillSpacingValue}><ValueUnit value={fillSpacing.toFixed(2)} unit="m"/></strong><Button disabled={fillBusy||fillSpacing>=6} aria-label={t("RSIK.Fill.Wider")} onSelect={()=>trigger("RoadStyleIntoKorea","fillSpacing",fillSpacing+.25)}><img className={styles.stepIcon} src={plusIcon} alt=""/></Button></>}</div>{fillMode>0&&<div className={styles.fillOptions}><span>{t("RSIK.Fill.StrokeWidth")}</span><Button disabled={fillBusy||Math.round(fillWidth*100)<=10} aria-label={t("RSIK.Fill.StrokeWidth")+" −"} onSelect={()=>trigger("RoadStyleIntoKorea","fillWidth",fillWidth-.05)}><img className={styles.stepIcon} src={minusIcon} alt=""/></Button><strong className={styles.fillSpacingValue}><ValueUnit value={fillWidth.toFixed(2)} unit="m"/></strong><Button disabled={fillBusy||Math.round(fillWidth*100)>=60} aria-label={t("RSIK.Fill.StrokeWidth")+" +"} onSelect={()=>trigger("RoadStyleIntoKorea","fillWidth",fillWidth+.05)}><img className={styles.stepIcon} src={plusIcon} alt=""/></Button></div>}<MotionSection visible={fillMode===2} className={styles.fillOptions}><span>{t("RSIK.Fill.Rotation")}</span><Tooltip tooltip={t("RSIK.Fill.RotateCCW")}><Button disabled={fillBusy} aria-label={t("RSIK.Fill.RotateCCW")} onSelect={()=>trigger("RoadStyleIntoKorea","fillAngle",fillAngle+15)}><img className={styles.fillRotationIcon} src={rotateCcw} aria-hidden="true"/></Button></Tooltip><strong><ValueUnit value={fillAngle} unit="°"/></strong><Tooltip tooltip={t("RSIK.Fill.RotateCW")}><Button disabled={fillBusy} aria-label={t("RSIK.Fill.RotateCW")} onSelect={()=>trigger("RoadStyleIntoKorea","fillAngle",fillAngle-15)}><img className={styles.fillRotationIcon} src={rotateCw} aria-hidden="true"/></Button></Tooltip>{fillMode===2&&<Button disabled={fillBusy} selected={fillMirror} aria-pressed={fillMirror} onSelect={()=>trigger("RoadStyleIntoKorea","fillMirror",!fillMirror)}>{t("RSIK.Fill.Mirror")} {fillMirror?"↘":"↙"}</Button>}</MotionSection></>}
{!fillEditing&&<div className={styles.actionHint}><img src="coui://rsik/RSIKMouseRight.png" alt=""/><span>{t("RSIK.Fill.EditHint")}</span></div>}
{fillProblems.includes(fillStatus)&&<div role="status" className={styles.fillIssue}>{t(fillStatus)}</div>}<MotionSection visible={fillEditing} className={styles.fillActions}><Button className={styles.fillConfirm} disabled={fillBusy||!fillValid} onSelect={()=>trigger("RoadStyleIntoKorea","fillEdit","confirm")}>{t("RSIK.Fill.Confirm")}</Button><Button disabled={fillBusy} onSelect={()=>trigger("RoadStyleIntoKorea","fillEdit","cancel")}>{t("RSIK.Fill.Cancel")}</Button><Button disabled={fillBusy} onSelect={()=>trigger("RoadStyleIntoKorea","fillEdit","delete")}>{t("RSIK.Fill.Delete")}</Button></MotionSection></div>}</AuxSheet>}</div>{cardPhase!=="hidden"&&<div className={styles.busySlot}><div className={styles.busyCard} data-leaving={cardPhase==="leaving"?"yes":"no"} role="status"><span className={styles.busyDot}/>{t("RSIK.Fill.Busy")}</div></div>}</div>{presetMotion.displayed&&<StylePresets motion={presetMotion.props} library={presetMotion.displayed==='library'} onClose={()=>{setLibrary(false);command('exit');}} onLoad={()=>{setLibrary(false);command('Eyedropper');}} anchor={shell} placementKey={`${position?.x}:${position?.y}:${layout}:${query}`} ko={ko}/>} {signMotion.displayed&&<RoadSigns motion={signMotion.props} key={signMotion.displayed} anchor={shell} placementKey={`${position?.x}:${position?.y}:${layout}:${query}`} symbols={signMotion.displayed==='RSIKManualArrowTool'} speed={signMotion.displayed==='RSIKManualSpeedTool'} ko={ko}/>}</div>;
}
const register:ModRegistrar=registry=>{registry.append('GameTopRight',MenuButton);registry.append('Game',Menu);registry.append('Game',BrushHint);registry.append('Game',LoadProgress);registry.append('Game',FillContext);registry.append('Game',ParallelTrimOverlay);};
export const hasCSS=true;
export default register;










