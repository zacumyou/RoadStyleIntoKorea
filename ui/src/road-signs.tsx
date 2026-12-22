import {useFavorites} from "./favorites";
import {AssetTabs,AssetGrid,AssetCard} from "./asset-picker";
import {ValueUnit} from "ui-units";
import {SearchField} from "./search-field";
import type {useSurfaceMotion} from "./surface-motion";
import {ToolPanelHeader} from "./tool-panel-header";
import {useRecent} from './use-recent';
import {textIndex,textGroup,textValue} from './road-sign-policy';
﻿import {useLocalization} from "cs2/l10n";
import {localize,LocalText} from "./localization";
import React,{useState,useEffect,useRef} from 'react';
import {signPlacement} from './sign-placement';
import {bindValue,useValue,trigger} from 'cs2/api';
import {Scrollable} from "cs2/ui";
import {Button} from "./controls";
import autoIcon from './sign-auto.svg';
import placeholderIcon from './sign-placeholder.svg';
import styles from './menu.module.css';
const signIcons$=bindValue<string>('RoadStyleIntoKorea','signIcons','{}');
const brush$=bindValue<number>('RoadStyleIntoKorea','brush',0);
export const textSigns=[['버스전용','Bus only'],['어린이','Children'],['도시대교','City / bridge'],['입구','Entrance'],['출구','Exit'],['고속도로','Expressway'],['진입금지','No entry'],['일방통행','One way'],['보호구역','Protection zone'],['천천히','Slow'],['비보호','Unprotected turn'],['하이패스','Hi-pass'],['톨게이트','Toll gate'],['화물차','Truck'],['노인','Elderly'],['공항','Airport'],['장애인','Disabled'],['주차장','Parking lot']];
export function signName(speed:boolean,value:number,ko:boolean,t:LocalText){const index=speed?value%13:textIndex(value);return speed?(index===0?(t("RSIK.UI.RoadSpeed")):index*10+'\u00a0km/h'):t('RSIK.UI.Sign.'+index);}
export const symbolKeys=['Straight','Left','Right','StraightLeft','StraightRight','LeftRight','StraightLeftRight','DiagonalLeft','DiagonalRight','LeftUTurn','UTurnMarking','DiamondMarking','NoLeft','NoRight','NoStraight','NoUTurn'];
export const symbolIcons=['Straight','Left','Right','StraightLeft','StraightRight','LeftRight','StraightLeftRight','DiagonalLeft','DiagonalRight','LeftUTurn','UTurn','Diamond','NoLeft','NoRight','NoStraight','NoUTurn'];
export function RoadSigns({motion,speed,symbols=false,ko,anchor,placementKey}:{motion:ReturnType<typeof useSurfaceMotion<string>>["props"];speed:boolean,symbols?:boolean,ko:boolean,anchor:React.RefObject<HTMLDivElement>,placementKey:string}){
 const {translate}=useLocalization();const t=localize(translate,ko);
 const icons=JSON.parse(useValue(signIcons$)||'{}') as Record<string,string>;
 const value=useValue(brush$),[query,setQuery]=useState('');const count=symbols?symbolKeys.length:speed?13:textSigns.length,index=symbols?value:speed?value%count:textIndex(value),size=speed?Math.floor(value/count):textGroup(value);
 const {recent,remember}=useRecent('text-signs',id=>textSigns.some((_,i)=>String(i)===id));
 const choose=(v:number)=>{if(!speed&&!symbols)remember(String(textIndex(v)));trigger('RoadStyleIntoKorea',symbols?'symbolBrush':speed?'speedBrush':'textBrush',v);};
 useEffect(()=>()=>{trigger('RoadStyleIntoKorea','signFocus',false);},[]);
 const panel=useRef<HTMLDivElement>(null),[floating,setFloating]=useState<ReturnType<typeof signPlacement>|null>(null);
 useEffect(()=>{
  let frame=0;
  const place=()=>{frame=0;if(!anchor.current||!panel.current)return;
   const a=anchor.current.getBoundingClientRect(),r=panel.current.getBoundingClientRect();
   const next=signPlacement(a,r.width,Math.min(panel.current.scrollHeight+2,window.innerHeight*.7),window.innerWidth,window.innerHeight);
   setFloating(old=>old&&old.left===next.left&&old.top===next.top&&old.maxHeight===next.maxHeight&&old.maxWidth===next.maxWidth?old:next);
  };
  const schedule=()=>{if(!frame)frame=window.requestAnimationFrame(place);};schedule();
  const observer=typeof ResizeObserver!=='undefined'?new ResizeObserver(schedule):null;
  if(anchor.current)observer?.observe(anchor.current);if(panel.current)observer?.observe(panel.current);
  window.addEventListener('resize',schedule);
  return()=>{if(frame)window.cancelAnimationFrame(frame);observer?.disconnect();window.removeEventListener('resize',schedule);};
 },[anchor,placementKey,speed,query]);
 const fav=useFavorites(symbols?"symbol":speed?"speed":"text");
 const assetId=(i:number)=>symbols?symbolKeys[i]:speed?(i===0?"auto":String(i*10)):String(i);
 const q=query.trim().toLowerCase();
 const results=Array.from({length:count},(_,i)=>i).filter(i=>fav.accept(assetId(i))&&(speed||(symbols?[symbolKeys[i],t('RSIK.UI.'+symbolKeys[i])]:[...textSigns[i],t('RSIK.UI.Sign.'+i)]).some(t=>t.toLowerCase().includes(q))));
 const [recentOnly,setRecent]=useState(false);
 const hasHistory=!speed&&!symbols&&recent.length>0;
 const showRecent=hasHistory&&recentOnly&&!fav.only;
 const shown=showRecent?recent.map(Number).filter(i=>results.includes(i)):results;
 function renderSign(i:number){
  // The grid supplies a catalog index. Only the brush hint receives a saved width-coded ID.
  const label=symbols?t('RSIK.UI.'+symbolKeys[i]):speed?signName(true,i,ko,t):t('RSIK.UI.Sign.'+i);
  const icon=symbols?(i===11?'coui://rsik/HintDiamond.svg':'coui://rsik/HintArrow'+symbolIcons[i]+'.svg')
   :speed?(i===0?autoIcon:undefined):icons[textValue(i,size)]||placeholderIcon;
  return <AssetCard key={i} id={assetId(i)} fav={fav} label={label} icon={icon} fallback={placeholderIcon} selected={index===i}
   onSelect={()=>choose(symbols?i:speed?size*count+i:textValue(i,size))}>
   {speed&&i>0?<ValueUnit value={i*10} unit="km/h"/>:label}
  </AssetCard>;
 }
 return <div {...motion} ref={panel} className={styles.signPanel} style={floating?{...floating,position:'fixed',right:'auto',marginTop:0}:undefined} data-rsik-menu="true">
  <ToolPanelHeader label={t("RSIK.UI.Close")}><div className={styles.signTitle}>{(symbols?t("RSIK.UI.SymbolMarkings"):speed?t("RSIK.UI.SpeedMarking"):t("RSIK.UI.Tool.ManualText"))}</div></ToolPanelHeader>
  {!symbols&&<div className={styles.signSizes}>{[0,1,2].map(i=><Button key={i} selected={size===i} aria-pressed={size===i} className={size===i?styles.signSelected:''} onSelect={()=>choose(speed?i*count+index:textValue(index,i))}>{i===0&&<img className={styles.signAutoIcon} src={autoIcon} alt=""/>}<span>{i===0?t("RSIK.UI.AutoWidth"):<ValueUnit value={i+2} unit="m"/>}</span></Button>)}</div>}
  {!speed&&<div className={styles.favoriteSearch}><SearchField value={query} onChange={setQuery} focusBinding="signFocus" label={t(symbols?"RSIK.UI.SearchSymbolMarkings":"RSIK.UI.SearchTextMarkings")} clearLabel={t("RSIK.UI.ClearSearch")}/></div>}
  <AssetTabs fav={fav} recent={showRecent} onRecent={hasHistory?setRecent:undefined}/>
  <Scrollable className={styles.signScroll+(symbols?" "+styles.symbolScroll:"")} vertical horizontal={false} trackVisibility="scrollable" smooth={false}>
   <div ref={fav.list}>
    {speed&&shown.includes(0)&&<AssetGrid items={[0]} short wide render={renderSign}/>}
    <AssetGrid items={speed?shown.filter(i=>i!==0):shown} short={speed} render={renderSign}/>
   </div>
  </Scrollable>
  {shown.length===0&&<div className={styles.hint}>{t("RSIK.UI.NoResults")}</div>}
 </div>;
}
