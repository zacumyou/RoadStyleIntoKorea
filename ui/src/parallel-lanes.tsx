import {ValueUnit} from "ui-units";
import {useFavorites} from "./favorites";
import {AssetTabs,AssetGrid,AssetCard} from "./asset-picker";
import {SearchField} from "./search-field";
import {useSurfaceMotion} from "./surface-motion";
import plusIcon from './plus.svg';
import minusIcon from './minus.svg';
import React from 'react';
import {bindValue,useValue,trigger} from 'cs2/api';
import {Scrollable} from "cs2/ui";
import {Button} from "./controls";
import {useLocalization} from 'cs2/l10n';
import {localize} from './localization';
import styles from './menu.module.css';
import fallback from './parallel-lane.svg';
import connectIcon from './connect-ends.svg';
import {parallelWindow} from './parallel-window';
const rail$=bindValue<number>('RoadStyleIntoKorea','parallelRail',2);
const both$=bindValue<boolean>('RoadStyleIntoKorea','parallelBoth',false);
const edit$=bindValue<boolean>('RoadStyleIntoKorea','parallelEdit',false);
const connect$=bindValue<boolean>('RoadStyleIntoKorea','parallelConnect',false);
const history$=bindValue<string>('RoadStyleIntoKorea','parallelHistory','');
const sortModes=['Recent','Name','NameReverse'] as const;
type SortMode=typeof sortModes[number];
function SortPicker({value,disabled,label,onChange}:{
 value:SortMode;disabled:boolean;label:(mode:SortMode)=>string;onChange:(mode:SortMode)=>void
}){
 const [open,setOpen]=React.useState(false);
 const motion=useSurfaceMotion(open&&!disabled?true:null);
 const root=React.useRef<HTMLDivElement>(null);
 const toggle=()=>root.current?.querySelector<HTMLButtonElement>('button');
 const options=()=>Array.from(root.current?.querySelectorAll<HTMLButtonElement>('[role="menuitemradio"]')||[]);
 React.useEffect(()=>{
  if(!open)return;
  if(disabled){setOpen(false);return;}
  options()[sortModes.indexOf(value)]?.focus();
  const outside=(event:MouseEvent)=>{if(!root.current?.contains(event.target as Node))setOpen(false);};
  document.addEventListener('mousedown',outside,true);
  return ()=>document.removeEventListener('mousedown',outside,true);
 },[open,disabled,value]);
 function close(){setOpen(false);toggle()?.focus();}
 function keyDown(e:React.KeyboardEvent){
  if(e.key==='Escape'&&open){e.preventDefault();e.stopPropagation();close();return;}
  if(e.key!=='ArrowDown'&&e.key!=='ArrowUp')return;
  e.preventDefault();e.stopPropagation();
  if(!open){setOpen(true);return;}
  const items=options(),i=items.indexOf(document.activeElement as HTMLButtonElement);
  items[(i+(e.key==='ArrowDown'?1:-1)+items.length)%items.length]?.focus();
 }
 return <div ref={root} className={styles.sortPicker} onKeyDown={keyDown}
  onBlur={e=>{if(e.relatedTarget&&!e.currentTarget.contains(e.relatedTarget as Node))setOpen(false);}}>
  <Button theme={{button:styles.sortTrigger}} disabled={disabled} aria-haspopup="menu" aria-expanded={open}
   onSelect={()=>setOpen(!open)}><span>{label(value)}</span>
   <svg viewBox="0 0 12 8" aria-hidden="true"><path fill="currentColor" d={open?'M1 7 6 1 11 7Z':'M1 1 6 7 11 1Z'}/></svg>
  </Button>
  {motion.displayed&&<div {...motion.props} className={styles.sortMenu} role="menu">{sortModes.map(mode=>
   <Button key={mode} disabled={!open||disabled} theme={{button:styles.sortOption}} role="menuitemradio" aria-checked={mode===value}
    onSelect={()=>{onChange(mode);close();}}><span>{label(mode)}</span>
    {mode===value&&<svg viewBox="0 0 16 16" aria-hidden="true"><path d="m2 8 4 4 8-9" fill="none" stroke="currentColor" strokeWidth="2"/></svg>}
   </Button>)}</div>}
 </div>;
}
const catalog$=bindValue<string>('RoadStyleIntoKorea','parallelCatalog','[]');
const asset$=bindValue<string>('RoadStyleIntoKorea','parallelAsset','');
const status$=bindValue<string>('RoadStyleIntoKorea','parallelStatus','RSIK.Parallel.Pick');
const reverse$=bindValue<boolean>('RoadStyleIntoKorea','parallelReverse',false);
const trim$=bindValue<boolean>("RoadStyleIntoKorea","parallelEditing",false);
const busy$=bindValue<boolean>('RoadStyleIntoKorea','parallelBusy',false);
const offset$=bindValue<number>('RoadStyleIntoKorea','parallelOffset',0);
const height$=bindValue<number>('RoadStyleIntoKorea','parallelHeight',0);
type Asset={id:string;key:string;cskr:boolean;icon:string};
const set=(name:string,value:string|number|boolean)=>trigger('RoadStyleIntoKorea',name,value);
export function ParallelLanes(){
 const {translate}=useLocalization();const t=localize(translate,translate('RSIK.Menu.Language','en')==='ko');
 const editing=!!useValue(trim$);
 const rail=useValue(rail$),both=useValue(both$),edit=useValue(edit$),connect=useValue(connect$),raw=useValue(catalog$),selected=useValue(asset$),status=useValue(status$),reverse=useValue(reverse$),busy=useValue(busy$),offset=useValue(offset$),height=useValue(height$);
 const [query,setQuery]=React.useState(''),[onlyCSKR,setOnlyCSKR]=React.useState(true),[rows,setRows]=React.useState({first:0,end:5});
 const history=useValue(history$);
 const [recentOnly,setRecent]=React.useState(false),recent=recentOnly&&!!history;
 const [sort,setSort]=React.useState<typeof sortModes[number]>('Recent');
 const rank=React.useMemo(()=>new Map(history.split('\n').map((id,i)=>[id,i])),[history]);
 const assets:Asset[]=React.useMemo(()=>{try{return JSON.parse(raw);}catch{return [];}},[raw]);
 const label=(a:Asset)=>translate(a.key,a.id)||a.id;
 const fav=useFavorites('parallel');
 const search=query.trim().toLocaleLowerCase();const visible=assets.filter(a=>fav.accept(a.id)&&(!recent||fav.only||rank.has(a.id))&&(!onlyCSKR||a.cskr)&&(!search||(label(a)+' '+a.id).toLocaleLowerCase().includes(search))).sort((a,b)=>{
  if(sort==='Recent'){
   const diff=(rank.get(a.id)??rank.size)-(rank.get(b.id)??rank.size);if(diff)return diff;
  }
  const byName=label(a).localeCompare(label(b))||a.id.localeCompare(b.id);
  return sort==='NameReverse'?-byName:byName;
 });
 const scroll=React.useRef<HTMLElement|null>(null);
 const frame=React.useRef<HTMLDivElement>(null),spacer=React.useRef<HTMLDivElement>(null);
 const measure=React.useCallback(()=>{
  if(!frame.current||!spacer.current)return;
  const view=frame.current.getBoundingClientRect(),list=spacer.current.getBoundingClientRect();
  const next=parallelWindow(view.top,view.bottom,list.top,list.height,visible.length);
  setRows(old=>old.first===next.first&&old.end===next.end?old:next);
 },[visible.length]);
 React.useLayoutEffect(()=>{
  if(scroll.current)scroll.current.scrollTop=0;
 },[selected,query,onlyCSKR,raw,sort,history,recent]);
 React.useLayoutEffect(()=>{
  const el=frame.current!,sheet=el.closest('[data-aux-sheet]');
  measure();
  const observer=typeof ResizeObserver!=="undefined"?new ResizeObserver(measure):null;
  observer?.observe(el);
  sheet?.addEventListener("rsik-sheet-size",measure);
  window.addEventListener("resize",measure);
  return ()=>{observer?.disconnect();sheet?.removeEventListener("rsik-sheet-size",measure);window.removeEventListener("resize",measure);};
 },[measure,connect,selected]);
 const active=assets.find(a=>a.id===selected);
 return <div className={styles.parallelPanel}>
  <div ref={frame} className={styles.parallelBrowser} onScrollCapture={e=>{scroll.current=e.target as HTMLElement;measure();}}>
  <Scrollable className={styles.parallelViewport} vertical horizontal={false} trackVisibility="scrollable" smooth={false}>
  <div className={styles.modeButtons+' '+styles.railTools}><Button disabled={busy} selected={connect} aria-pressed={connect} onSelect={()=>set('parallelConnect',!connect)}><img className={styles.parallelConnectIcon} src={connectIcon}/>{t('RSIK.Parallel.Connect')}</Button><Button disabled={busy} selected={edit} aria-pressed={edit} onSelect={()=>set('parallelEdit',!edit)}>{t('RSIK.Parallel.Edit')}</Button><Button disabled={busy||connect} selected={both&&!connect} aria-pressed={both&&!connect} onSelect={()=>set('parallelBoth',!both)}>{t('RSIK.Parallel.Both')}</Button><Button disabled={busy} selected={reverse} aria-pressed={reverse} onSelect={()=>set('parallelReverse',!reverse)}>{t('RSIK.Parallel.Reverse')}</Button></div>
  <div className={styles.parallelFilterRow}><Button className={styles.parallelToggle} role="switch" aria-checked={onlyCSKR} disabled={busy} selected={onlyCSKR} aria-pressed={onlyCSKR} onSelect={()=>{setOnlyCSKR(!onlyCSKR);}}><span className={styles.parallelToggleTrack}><span/></span>{t('RSIK.Parallel.CSKR')}</Button>
   <SortPicker value={sort} disabled={busy} label={mode=>t('RSIK.Parallel.Sort'+mode)} onChange={setSort}/></div>
  {active&&<div className={styles.parallelSelectionBar}><img src={active.icon||fallback} onError={e=>{e.currentTarget.onerror=null;e.currentTarget.src=fallback;}}/><div className={styles.parallelSelectionText}><div className={styles.parallelSelectionLabel}>{t('RSIK.UI.Selected')}</div><div className={styles.parallelSelectionName}>{label(active)}</div></div></div>}
  <div ref={fav.list} className={styles.favoriteSearch}><SearchField value={query} onChange={setQuery} disabled={busy} label={t('RSIK.Parallel.Search')} clearLabel={t('RSIK.UI.ClearSearch')}/></div>
  <AssetTabs fav={fav} disabled={busy} recent={recent} onRecent={history?setRecent:undefined}/>
  <div ref={spacer} style={{height:Math.ceil(visible.length/3)*92+'rem',flexShrink:0,position:'relative'}}>
   <div style={{position:'absolute',left:0,right:0,top:rows.first*92+'rem'}}>
    <AssetGrid items={visible.slice(rows.first*3,rows.end*3)} render={a=><AssetCard key={a.id} fav={fav} id={a.id}
     label={label(a)} tooltip={label(a)===a.id?a.id:label(a)+' · '+a.id} selected={selected===a.id} disabled={busy}
     onSelect={()=>set('parallelAsset',a.id)} icon={a.icon||fallback} fallback={fallback}/>}/>
   </div>
  </div>
   {visible.length===0&&<div className={styles.hint}>{t('RSIK.UI.NoResults')}</div>}
  </Scrollable></div>
  <div className={styles.parallelFooter}>
  {!editing&&!connect&&!edit&&<div className={styles.modeButtons+' '+styles.railSnap} role="group" aria-label={t('RSIK.Parallel.Rail')}>
   <span>{t('RSIK.Parallel.Rail')}</span>
   {['Off','Inside','Center','Outside'].map((side,i)=><Button key={side} disabled={busy} selected={rail===i} aria-pressed={rail===i} onSelect={()=>set('parallelRail',i)}>{t('RSIK.Parallel.Rail'+side)}</Button>)}
  </div>}
  <div className={styles.parallelAdjustments}>
   {([['parallelOffset','RSIK.Parallel.Offset',offset,.1,-10,10],['parallelHeight','RSIK.Parallel.Height',height,.1,-3,10]] as const)
    .map(([key,title,value,step,min,max])=><div key={key} role="group" aria-label={t(title)} className={styles.parallelAdjustment}>
     <span className={styles.parallelAdjustmentLabel}>{t(title)}</span>
     <div className={styles.parallelStepper}>
      <Button disabled={busy||value<=min} aria-label={t(title)+' −'} onSelect={()=>set(key,value-step)}><img src={minusIcon} alt=""/></Button>
      <strong><ValueUnit value={value.toFixed(2)} unit="m"/></strong>
      <Button disabled={busy||value>=max} aria-label={t(title)+' +'} onSelect={()=>set(key,value+step)}><img src={plusIcon} alt=""/></Button>
     </div>
    </div>)}
  </div>

  {!editing&&!connect&&!edit&&<div className={styles.actionHint}><kbd>Ctrl</kbd><span className={styles.keyPlus}>+</span><img src="coui://rsik/RSIKMouseLeft.png" alt=""/><span>{t("RSIK.Parallel.DetailHint")}</span></div>}
  <div className={styles.hint}>{!editing&&t(edit&&status==='RSIK.Parallel.Remove'?'RSIK.Parallel.Edit':connect&&(status==='RSIK.Parallel.Pick'||status==='RSIK.Parallel.Place')?'RSIK.Parallel.ConnectHelp':status)}</div>
  </div>
 </div>;
}
