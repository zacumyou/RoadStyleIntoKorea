import {ValueUnit} from "ui-units";
import chevronLedIcon from "./chevron-signs-led.svg";
import chevronSignIcon from "./chevron-signs.svg";
import {useSurfaceMotion} from "./surface-motion";
import {symbolKeys,symbolIcons} from './road-signs';
import {localeAttributes,localize,LocalText} from "./localization";
import {pavingId,usePavingAssets} from './paving-picker';
import React,{useEffect,useRef} from "react";
import {bindValue,useValue,trigger} from "cs2/api";
import {Button} from "./controls";
import {useLocalization} from "cs2/l10n";
import {signName} from './road-signs';
import minusIcon from "./minus.svg";
import plusIcon from "./plus.svg";
import styles from "./brush-hint.module.css";
const fillRayMiss$=bindValue<boolean>("RoadStyleIntoKorea","fillRayMiss",false);
const fillContext$=bindValue<string>("RoadStyleIntoKorea","fillContext","");
const fillValid$=bindValue<boolean>("RoadStyleIntoKorea","fillValid",false);
const fillBusy$=bindValue<boolean>("RoadStyleIntoKorea","fillBusy",false);
const fillEditing$=bindValue<boolean>('RoadStyleIntoKorea','fillEditing',false);
const shoulder$=bindValue<boolean>("RoadStyleIntoKorea","fillShoulder",false);
const keep$=bindValue<boolean>("RoadStyleIntoKorea","fillKeep",false);
const lineFill$=bindValue<number>("RoadStyleIntoKorea","lineFill",0);
const selected$=bindValue<string>('RoadStyleIntoKorea','selected','');
const brush$=bindValue<number>('RoadStyleIntoKorea','brush',2);
const next$=bindValue<number>('RoadStyleIntoKorea','brushNext',3);
const signHover$=bindValue<string>('RoadStyleIntoKorea','signHover','');
const step$=bindValue<number>('RoadStyleIntoKorea','guideStep',0);
function label(crossing:boolean,value:number,ko:boolean,t:LocalText){
 if(crossing)return `${value===13?(t("RSIK.UI.SingleRow")):(t("RSIK.UI.DoubleRow"))} ${value===13?3:value} m`;
 return ([t("RSIK.UI.Original"),t("RSIK.UI.NoMarkings"),t("RSIK.UI.WhiteSolid"),t("RSIK.UI.YellowSolid"),t("RSIK.UI.DoubleYellow"),t("RSIK.UI.YellowZigzag")])[value]||'';
}
function thumbnail(crossing:boolean,value:number){
 const name=crossing?`Crosswalk${value}`:(['Original','None','White','Yellow','Double','Zigzag'][value]||'None');
 return `coui://rsik/Hint${name}.svg`;
}
export function BrushHint({docked=false}:{docked?:boolean}={}){
 const fillRayMiss=useValue(fillRayMiss$),fillContext=useValue(fillContext$),fillValid=useValue(fillValid$),fillBusy=useValue(fillBusy$),fillEditing=useValue(fillEditing$);const fillMode=useValue(lineFill$),keep=useValue(keep$),shoulder=useValue(shoulder$);
 const signHover=useValue(signHover$),selected=useValue(selected$),value=useValue(brush$),next=useValue(next$);
 const {translate}=useLocalization();const ko=translate('RSIK.Menu.Language','en')==='ko';const t=localize(translate,ko);
 const pavingSelection=useValue(pavingId),surfaces=usePavingAssets();
 const surface=surfaces.find(a=>a.id===pavingSelection);
 const rawMode=selected.replace('RSIK','').replace('Tool',''),nextMode=['ManualUTurn','ManualDiamond'].includes(rawMode)?'ManualArrow':rawMode,step=useValue(step$);
 const active=['ChevronSigns','Diagnostic','RedPaving','ColorGuide','DrawLine','PolygonFill','CrossingDistance','Tactile','CyclePath','SpeedHump','BridgeJoint','SolidDivider','MergeDivider','BusDivider','RemovePaint','Gutter','Curb','SideRoad','Crosswalk','RoadEdge','Center','Paving','UTurn','Guide','GuideAuto','Approach','ManualStop','ManualArrow','ManualUTurn','ManualDiamond','ManualSpeed','ManualText','AddAll','RemoveAll'].includes(nextMode);
 const [pointerVisible,setPointerVisible]=React.useState(false);
 const pointer=useRef({x:-1,y:-1});
 const motion=useSurfaceMotion(active&&!(nextMode==='PolygonFill'&&fillContext)&&(docked||pointerVisible)?nextMode:null);
 const mode=motion.displayed??nextMode,crossing=mode==='Crosswalk';
 const cycling=['ChevronSigns','Diagnostic','RedPaving','ColorGuide','DrawLine','SpeedHump','SideRoad','MergeDivider','BusDivider','Gutter','Crosswalk','RoadEdge','Center','Paving','ManualArrow','ManualSpeed','ManualText'].includes(mode);
 const symbols=['Straight','Left','Right','StraightLeft','StraightRight','LeftRight','StraightLeftRight','DiagonalLeft','DiagonalRight','LeftUTurn'];
 const manualName:Record<string,string>={BridgeJoint:t("RSIK.UI.Tool.BridgeJoint"),ManualStop:t("RSIK.UI.StopLine"),ManualUTurn:t("RSIK.UI.UTurnMarking"),ManualDiamond:t("RSIK.UI.DiamondMarking")};
 const lineNames=[t("RSIK.UI.WhiteSolid"),t("RSIK.UI.YellowSolid"),t("RSIK.UI.DoubleYellow"),t("RSIK.UI.YellowZigzag"),t("RSIK.UI.WhiteDotted"),t("RSIK.UI.YellowDotted"),t("RSIK.UI.DoubleYellowDotted"),t("RSIK.UI.CenterYellow"),t("RSIK.UI.CenterDoubleYellow"),t("RSIK.UI.WhiteRL"),t("RSIK.UI.WhiteLR"),t("RSIK.UI.BusBlueSolid"),t("RSIK.UI.BusBlueDashed"),t("RSIK.UI.BusBlueRL"),t("RSIK.UI.BusBlueLR"),t("RSIK.UI.UTurnDotted"),t("RSIK.UI.UrbanWhiteLaneDivider"),t("RSIK.UI.TactilePaving030M"),t("RSIK.UI.SidewalkCycleStrip180M")];
 const colorNames=[t("RSIK.UI.PinkChevron"),t("RSIK.UI.LightGreenChevron"),t("RSIK.UI.GreenChevron"),t("RSIK.UI.PinkJunction"),t("RSIK.UI.LightGreenJunction"),t("RSIK.UI.GreenJunction"),t("RSIK.UI.BlueChevron"),t("RSIK.UI.BlueJunction")];
 const chevronName=(v:number)=>(v>=4?(ko?'발광 ':'LED '):'')+[t('RSIK.UI.Automatic'),t('RSIK.UI.Left'),t('RSIK.UI.Right'),'V'][v&3];
 const name=(v:number):string=>mode==='ChevronSigns'?chevronName(v):mode==='SolidDivider'?t("RSIK.UI.WhiteSolid"):mode==='Diagnostic'?([t('RSIK.UI.CaptureLocal'),t('RSIK.UI.CaptureNearby'),t('RSIK.UI.CaptureWide')][v]||''):mode==='RedPaving'?(translate('RSIK.RedPaving.'+v,v===0?(t("RSIK.UI.Continuous")):(t("RSIK.UI.Stripes3mGap6m")))||''):mode==='ColorGuide'?colorNames[[0,1,2,6,3,4,5,7][v]]:mode==='PolygonFill'?t(keep?'RSIK.Fill.Keep':'RSIK.Fill.Mode.'+fillMode):mode==='DrawLine'?lineNames[v]:mode==='CrossingDistance'?`${t("RSIK.UI.CrosswalkTargetDistance")} ${v} m`:mode==='Tactile'?(t("RSIK.UI.TactilePaving030M")):mode==='CyclePath'?(t("RSIK.UI.SidewalkCycleStrip180M")):mode==='SpeedHump'?(([t("RSIK.UI.SpeedHumpClean"),t("RSIK.UI.SpeedHumpWorn")])[v]):['MergeDivider','BusDivider'].includes(mode)?([t("RSIK.UI.Automatic"),t("RSIK.UI.WhiteRL"),t("RSIK.UI.WhiteLR"),t("RSIK.UI.BlueSolid"),t("RSIK.UI.BlueDashed"),t("RSIK.UI.BlueRL"),t("RSIK.UI.BlueLR")])[v]:['ManualSpeed','ManualText'].includes(mode)?signName(mode==='ManualSpeed',v,ko,t):mode==='SideRoad'?`${t("RSIK.UI.SideRoadEntrance")} ${v} m`:mode==='RemovePaint'?(t("RSIK.UI.RemoveMarking")):mode==='Gutter'?((v===1?t("RSIK.UI.GutterAGrating"):t("RSIK.UI.GutterBSlots"))):mode==='Curb'?(t("RSIK.UI.Curb")):mode==='ManualArrow'?t('RSIK.UI.'+symbolKeys[v]):manualName[mode]?manualName[mode]:mode==='Center'?(v===6?t("RSIK.UI.WhiteDotted"):[t("RSIK.UI.Original"),t("RSIK.UI.None"),t("RSIK.UI.WhiteSolid"),t("RSIK.UI.YellowSolid"),t("RSIK.UI.DoubleYellow")][v]):mode==='Paving'?(v===value&&surface?(translate('Assets.NAME['+surface.name+']',surface.name)||surface.name):v===value&&pavingSelection&&!/^[1-5]$/.test(pavingSelection)?t('RSIK.Paving.Missing'):`${t("RSIK.UI.Paving")} ${String(v).padStart(2,'0')}`):mode==='UTurn'?`${t("RSIK.UI.UTurnZone")} ${v} m`:mode==='AddAll'?(t("RSIK.UI.AddAll")):mode==='RemoveAll'?(t("RSIK.UI.RemoveAll")):mode==='Approach'?(t("RSIK.UI.AutoDecals")):mode==='Guide'?(t("RSIK.UI.GuideEditor")):mode==='GuideAuto'?(t("RSIK.UI.AutomaticLeftTurnGuides")):label(crossing,v,ko,t);
 const icon=(v:number):string=>mode==='ChevronSigns'?(v>=4?chevronLedIcon:chevronSignIcon):mode==='SolidDivider'?'coui://rsik/SolidDivider.svg':mode==='PolygonFill'?'coui://rsik/PolygonFill.svg':mode==='RedPaving'?`coui://rsik/RedPaving${v}.svg`:mode==='ColorGuide'?`coui://rsik/ColorGuide${[0,1,2,6,3,4,5,7][v]}.svg`:mode==='DrawLine'?(v===17?'coui://rsik/Tactile.svg':v===18?'coui://rsik/CyclePath.svg':`coui://rsik/DrawLine${v}.svg`):mode==='CrossingDistance'?'coui://rsik/CrossingDistance.svg':mode==='Tactile'?'coui://rsik/Tactile.svg':mode==='CyclePath'?'coui://rsik/CyclePath.svg':mode==='BridgeJoint'?'coui://rsik/BridgeJoint.svg':mode==='SpeedHump'?'coui://rsik/SpeedHump.svg':['MergeDivider','BusDivider'].includes(mode)?`coui://rsik/HintDivider${v}.svg`:['ManualSpeed','ManualText'].includes(mode)?`coui://rsik/${mode}.svg`:mode==='SideRoad'?'coui://rsik/SideRoad.svg':mode==='RemovePaint'?'coui://rsik/RemovePaint.svg':mode==='Gutter'?`coui://rsik/Gutter${v===1?'A':'B'}.png`:mode==='Curb'?'coui://rsik/HintCurb.svg':mode==='ManualArrow'?(v===11?'coui://rsik/HintDiamond.svg':`coui://rsik/HintArrow${symbolIcons[v]}.svg`):mode==='ManualUTurn'?'coui://rsik/HintArrowUTurn.svg':mode==='ManualDiamond'?'coui://rsik/HintDiamond.svg':mode==='ManualStop'?'coui://rsik/HintStop.svg':mode==='Center'&&v===6?'coui://rsik/DrawLine4.svg':mode==='Center'?`coui://rsik/Hint${['Original','None','White','Yellow','Double'][v]}.svg`:mode==='Paving'?(v===value&&surface?surface.icon||'coui://rsik/Paving.svg':`coui://rsik/RSIKThumb_CSKRBrickPed0${v}W8m.png`):mode==='UTurn'?'coui://rsik/HintZone.svg':['Guide','GuideAuto','Approach','AddAll','RemoveAll'].includes(mode)?`coui://rsik/${mode}.svg`:thumbnail(crossing,v);
 const left=mode==='BridgeJoint'?translate('Assets.DESCRIPTION[RSIKBridgeJointTool]',ko?'도로 전체 폭에 설치':'Place across the full road width'):mode==='SolidDivider'?t("RSIK.UI.Preset.DragApply"):mode==='RedPaving'?translate('RSIK.RedPaving.Left',t("RSIK.UI.StartEnd")):mode==='ColorGuide'?(t("RSIK.UI.StartEnd")):mode==='PolygonFill'?(!fillRayMiss&&!fillEditing&&['RSIK.Fill.Context','RSIK.Fill.Help'].includes(signHover)?t(shoulder?'RSIK.UI.Preset.DragApply':'RSIK.Fill.Apply'):''):mode==='DrawLine'?t('RSIK.UI.ConnectDragMidpoint'):mode==='CrossingDistance'?(t("RSIK.UI.Increase1m")):['AddAll','RemoveAll','Approach'].includes(mode)?(t("RSIK.UI.DragAndRelease")):mode==='RemovePaint'?(t("RSIK.UI.RemoveSelected")):mode==='AddAll'?(t("RSIK.UI.AddAll")):mode==='RemoveAll'?(t("RSIK.UI.RemoveAll")):mode==='Guide'?((step===2?t("RSIK.UI.ConnectEnd"):t("RSIK.UI.SelectStart"))):(mode==='GuideAuto'||mode==='Approach')?(t("RSIK.UI.Generate")):(t("RSIK.UI.Apply"));
 const right=mode==='RedPaving'?translate('RSIK.RedPaving.Right',t("RSIK.UI.DeleteGroupCancel")):mode==='ColorGuide'?(t("RSIK.UI.DeleteGuideCancel")):mode==='PolygonFill'?(fillRayMiss?(fillBusy?'':t(fillEditing?'RSIK.Fill.Cancel':'RSIK.UI.ExitTool')):fillEditing?(fillValid&&!fillBusy?t('RSIK.Fill.Confirm')+' · '+t('RSIK.Fill.Context'):''):signHover==='RSIK.Fill.Context'?t('RSIK.Fill.Context'):''):mode==='DrawLine'?t('RSIK.UI.DeleteCancel'):mode==='CrossingDistance'?(t("RSIK.UI.ExitTool")):mode==='RemovePaint'?(t("RSIK.UI.RestoreRemoved")):mode.startsWith('Manual')?(t("RSIK.UI.DeleteMarking")):['AddAll','RemoveAll'].includes(mode)?(t("RSIK.UI.ExitTool")):mode==='GuideAuto'?(t("RSIK.UI.ClearAll")):mode==='Guide'?(t("RSIK.UI.CancelDelete")):(t("RSIK.UI.Reset"));
 const card=useRef<HTMLDivElement>(null);
 const placeCard=React.useCallback(()=>{
  const el=card.current,{x,y}=pointer.current;
  if(!el||docked||x<0)return;
  const box=el.getBoundingClientRect(),gap=18,pad=10;
  const left=x+gap+box.width>window.innerWidth-pad?x-box.width-gap:x+gap;
  const top=y+gap+box.height>window.innerHeight-pad?y-box.height-gap:y+gap;
  el.style.left=Math.max(pad,Math.min(left,window.innerWidth-box.width-pad))+'px';
  el.style.top=Math.max(pad,Math.min(top,window.innerHeight-box.height-pad))+'px';
 },[docked]);
 React.useLayoutEffect(placeCard,[motion.displayed,placeCard]);
 useEffect(()=>{
  if(!active||docked){setPointerVisible(false);return;}
  let frame=0,visible=false;
  const show=(next:boolean)=>{if(visible!==next){visible=next;setPointerVisible(next);}};
  const hide=()=>show(false);
  const place=()=>{frame=0;placeCard();};
  const schedule=()=>{if(!frame)frame=window.requestAnimationFrame(place);};
  const move=(e:MouseEvent)=>{
   if(e.target instanceof Element&&e.target.closest('button,input,[data-rsik-menu]')){hide();return;}
   pointer.current.x=e.clientX;pointer.current.y=e.clientY;show(true);schedule();
  };
  window.addEventListener('mousemove',move);window.addEventListener('resize',schedule);
  window.addEventListener('blur',hide);document.addEventListener('mouseleave',hide);
  return()=>{if(frame)window.cancelAnimationFrame(frame);window.removeEventListener('mousemove',move);window.removeEventListener('resize',schedule);window.removeEventListener('blur',hide);document.removeEventListener('mouseleave',hide);};
 },[active,docked,placeCard]);
 if(motion.displayed===null)return null;
 const detailMessages:Record<string,string>={
  'line.missing':t("RSIK.UI.SelectedNetLaneAssetIsUnavailable"),
  'detail.position':t("RSIK.UI.PositionOnSidewalk"),
  'detail.snapped':t("RSIK.UI.SnappedToAdjacentStrip"),
  'detail.narrow':t("RSIK.UI.SidewalkIsTooNarrow"),
  'detail.missing':t("RSIK.UI.RequiredNetLaneAssetIsMissing")
 };
 const hoverText=mode==='RedPaving'?translate(signHover,signHover):detailMessages[signHover]||(signHover||'').replace('에셋 없음 / Unavailable',t("RSIK.UI.Unavailable"));
 const send=(command:string)=>trigger('RoadStyleIntoKorea','command',command);
 return <div {...localeAttributes(translate)} {...motion.props} ref={card} className={docked?styles.docked:styles.card} data-rsik-hint="true" data-chevron={mode==="ChevronSigns"?"true":undefined} role={docked?'region':'tooltip'} aria-label={t("RSIK.UI.SelectedToolInstructions")}>
  <div key={mode+"-"+value+"-"+fillMode} className={styles.current}><img className={styles.thumb} src={icon(value)} alt=""/><div><span className={styles.caption}>{t("RSIK.UI.Selected")}</span><strong>{name(value)}</strong></div></div>
  {['RedPaving','ColorGuide','DrawLine','ManualSpeed','Tactile','CyclePath'].includes(mode)&&signHover&&<div className={styles.caption}>{hoverText}</div>}
  {cycling&&(docked?<Button className={styles.change} onSelect={()=>send('cycle')}><img className={styles.thumb} src={icon(next)} alt=""/><span>{t("RSIK.UI.ChangeToNext")}<strong>{name(next)}</strong></span><span>›</span></Button>:<div className={styles.next}><img className={styles.thumb} src={icon(next)} alt=""/><div><span className={styles.caption}>{t("RSIK.UI.Next")}</span><span className={styles.name}>{name(next)}</span></div></div>)}
  {mode==='RedPaving'&&<div className={styles.instruction}>{translate('RSIK.RedPaving.Help',t("RSIK.UI.SelectStartAndEndOnTheSameLane"))}</div>}
  {docked&&mode!=='RedPaving'&&mode!=='BridgeJoint'&&<div className={styles.instruction}>{(['Tactile','CyclePath'].includes(mode)?t("RSIK.UI.PositionAcrossTheSidewalkClickApplyToSegmentRightClickRemoveThisStrip"):(mode==='SideRoad'?t("RSIK.UI.MoveThePointerNearEitherRoadEdge"):(mode==='SpeedHump'?t("RSIK.UI.HoverALaneToPreviewTheFullSpanInThatDirection"):(['AddAll','RemoveAll','Approach'].includes(mode)?t("RSIK.UI.DragOverRoadsToSelectTheAffectedArea"):(mode==='Guide'?(step===2?t("RSIK.UI.ClickAYellowEndpointToConnect"):t("RSIK.UI.SelectTheStartingLaneEndpoint")):t("RSIK.UI.HoverOverARoadToPreviewThenClickToApply"))))))}</div>}
  {mode==='PolygonFill'&&!fillRayMiss&&['RSIK.Fill.ManualHelp','RSIK.Fill.Closed','RSIK.Fill.ManualInvalid','RSIK.Fill.Changed','RSIK.Fill.Tip','RSIK.Fill.Unavailable'].includes(signHover)&&<div className={styles.instruction}>{t(signHover)}</div>}
  {(left||right)&&<div className={styles.actions}>
   {left&&<span><img src="coui://rsik/RSIKMouseLeft.png" alt=""/>{left}</span>}
   {right&&<span><img src="coui://rsik/RSIKMouseRight.png" alt=""/>{right}</span>}
  </div>}
  {cycling&&<div className={styles.keys}><kbd>Shift</kbd><span>+</span><kbd>R</kbd><span className={styles.keyLabel}>{t("RSIK.UI.Style")}</span></div>}
  {mode==='DrawLine'&&<div className={styles.keys}><kbd>Ctrl</kbd><span className={styles.keyLabel}>{t("RSIK.UI.StraightWhileHeld")}</span></div>}
  {cycling&&<div className={styles.keys}><kbd>Shift</kbd><span>+</span><kbd>T</kbd><span className={styles.keyLabel}>{t("RSIK.UI.ReverseStyleHint")}</span></div>}
  {mode==='CrossingDistance'&&<div className={styles.keys}><kbd>Shift</kbd><span>{t("RSIK.UI.Click1m020m")}</span></div>}
 {crossing&&<div className={styles.keys}><kbd>Ctrl</kbd><span className={styles.keyLabel}>{t("RSIK.UI.ClickAllCrossings")}</span></div>}
  {crossing&&<div className={styles.keys}><kbd>Shift</kbd><span>+</span><span className={styles.keyLabel}>{t("RSIK.UI.ClickPedestrianArrows")}</span></div>}
  {crossing&&<div className={styles.keys}><kbd>Alt</kbd><span>+</span><span className={styles.keyLabel}>{t("RSIK.UI.ClickCrosswalkWithoutArrows")}</span></div>}
  {mode==='SpeedHump'&&<div className={styles.keys}><span className={styles.keyLabel}>{t("RSIK.UI.ShiftClickBothDirections")}</span></div>}
  {mode.startsWith('Manual')&&<div className={styles.keys}><kbd>Alt</kbd><span className={styles.keyLabel}>{t("RSIK.UI.ReverseSharedLane")}</span></div>}
  {mode.startsWith('Manual')&&<div className={styles.keys}><kbd>Shift</kbd><span className={styles.keyLabel}>{t("RSIK.UI.SameDirectionLanes")}</span></div>}
  {(mode==='UTurn'||mode==='SideRoad')&&<div className={styles.keys}><kbd>+</kbd><kbd>−</kbd><span className={styles.keyLabel}>{t("RSIK.UI.AdjustLength")}</span></div>}
  {docked&&(mode==='UTurn'||mode==='SideRoad')&&<div className={styles.controls}><Button disabled={value<=(mode==='SideRoad'?3:4)} onSelect={()=>send('narrower')} aria-label={t("RSIK.UI.DecreaseBy1m")}><img src={minusIcon} alt=""/></Button><ValueUnit value={value} unit="m"/><Button disabled={value>=(mode==='SideRoad'?12:24)} onSelect={()=>send('wider')} aria-label={t("RSIK.UI.IncreaseBy1m")}><img src={plusIcon} alt=""/></Button></div>}
  {docked&&<Button className={styles.exit} onSelect={()=>send('exit')}>{t("RSIK.UI.DeselectTool")}</Button>}
 </div>;
}


















