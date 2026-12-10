import {SearchField} from "./search-field";
import {useSurfaceMotion} from "./surface-motion";
import plusIcon from './plus.svg';
import minusIcon from './minus.svg';
import React from 'react';
import {bindValue,useValue,trigger} from 'cs2/api';
import {Tooltip,Scrollable} from "cs2/ui";
import {Button} from "./controls";
import {useLocalization} from 'cs2/l10n';
import {localeAttributes,localize} from './localization';
import styles from './menu.module.css';
import fallback from './parallel-lane.svg';
import connectIcon from './connect-ends.svg';
import {parallelWindow} from './parallel-window';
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
const busy$=bindValue<boolean>('RoadStyleIntoKorea','parallelBusy',false);
const offset$=bindValue<number>('RoadStyleIntoKorea','parallelOffset',0);
const height$=bindValue<number>('RoadStyleIntoKorea','parallelHeight',0);
type Asset={id:string;key:string;cskr:boolean;icon:string};
const set=(name:string,value:string|number|boolean)=>trigger('RoadStyleIntoKorea',name,value);
export function ParallelLanes(){
 const {translate}=useLocalization();const t=localize(translate,translate('RSIK.Menu.Language','en')==='ko');
 const connect=useValue(connect$),raw=useValue(catalog$),selected=useValue(asset$),status=useValue(status$),reverse=useValue(reverse$),busy=useValue(busy$),offset=useValue(offset$),height=useValue(height$);
 const [query,setQuery]=React.useState(''),[onlyCSKR,setOnlyCSKR]=React.useState(true),[rows,setRows]=React.useState({first:0,end:5});
 const start=localeAttributes(translate).dir==='rtl'?'right':'left';
 const history=useValue(history$);
 const [sort,setSort]=React.useState<typeof sortModes[number]>('Recent');
 const rank=React.useMemo(()=>new Map(history.split('\n').map((id,i)=>[id,i])),[history]);
 const assets:Asset[]=React.useMemo(()=>{try{return JSON.parse(raw);}catch{return [];}},[raw]);
 const label=(a:Asset)=>translate(a.key,a.id)||a.id;
 const search=query.trim().toLocaleLowerCase();const visible=assets.filter(a=>(!onlyCSKR||a.cskr)&&(!search||(label(a)+' '+a.id).toLocaleLowerCase().includes(search))).sort((a,b)=>{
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
  measure();
 },[selected,query,onlyCSKR,raw,sort,history,measure]);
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
  <div className={styles.modeButtons}><Button disabled={busy} selected={connect} aria-pressed={connect} onSelect={()=>set('parallelConnect',!connect)}><img className={styles.parallelConnectIcon} src={connectIcon}/>{t('RSIK.Parallel.Connect')}</Button></div>
  <div className={styles.searchRow}><SearchField value={query} onChange={setQuery} disabled={busy} label={t('RSIK.Parallel.Search')} clearLabel={t('RSIK.UI.ClearSearch')}/></div><div className={styles.parallelFilterRow}><Button className={styles.parallelToggle} role="switch" aria-checked={onlyCSKR} disabled={busy} selected={onlyCSKR} aria-pressed={onlyCSKR} onSelect={()=>{setOnlyCSKR(!onlyCSKR);}}><span className={styles.parallelToggleTrack}><span/></span>{t('RSIK.Parallel.CSKR')}</Button>
   <SortPicker value={sort} disabled={busy} label={mode=>t('RSIK.Parallel.Sort'+mode)} onChange={setSort}/></div>
  {active&&<div className={styles.parallelSelectionBar}><img src={active.icon||fallback} onError={e=>{e.currentTarget.onerror=null;e.currentTarget.src=fallback;}}/><div className={styles.parallelSelectionText}><div className={styles.parallelSelectionLabel}>{t('RSIK.UI.Selected')}</div><div className={styles.parallelSelectionName}>{label(active)}</div></div></div>}
   <div ref={spacer} style={{height:Math.ceil(visible.length/3)*104+'rem',flexShrink:0,position:'relative'}}>{visible.slice(rows.first*3,rows.end*3).map((a,n)=>{const index=rows.first*3+n;return <div key={a.id} className={styles.parallelVirtualCard} style={{top:Math.floor(index/3)*104+'rem',[start]:index%3*33.333+'%'}}><Tooltip tooltip={label(a)===a.id?a.id:label(a)+' · '+a.id}><Button disabled={busy} selected={selected===a.id} aria-pressed={selected===a.id} onSelect={()=>set('parallelAsset',a.id)}><img src={a.icon||fallback} onError={e=>{if(e.currentTarget.getAttribute('src')!==fallback)e.currentTarget.src=fallback;}}/><span>{label(a)}</span></Button></Tooltip></div>;})}</div>
   {visible.length===0&&<div className={styles.hint}>{t('RSIK.UI.NoResults')}</div>}
  </Scrollable></div>
  <div className={styles.parallelFooter}>
  <div className={styles.parallelAdjustments}>
   {([['parallelOffset','RSIK.Parallel.Offset',offset,.25,-10,10],['parallelHeight','RSIK.Parallel.Height',height,.1,-3,10]] as const)
    .map(([key,title,value,step,min,max])=><div key={key} role="group" aria-label={t(title)} className={styles.parallelAdjustment}>
     <span className={styles.parallelAdjustmentLabel}>{t(title)}</span>
     <div className={styles.parallelStepper}>
      <Button disabled={busy||value<=min} aria-label={t(title)+' −'} onSelect={()=>set(key,value-step)}><img src={minusIcon} alt=""/></Button>
      <strong>{value.toFixed(2)+'\u00a0m'}</strong>
      <Button disabled={busy||value>=max} aria-label={t(title)+' +'} onSelect={()=>set(key,value+step)}><img src={plusIcon} alt=""/></Button>
     </div>
    </div>)}
  </div>
  <div className={styles.modeButtons}><Button disabled={busy} selected={reverse} aria-pressed={reverse} onSelect={()=>set('parallelReverse',!reverse)}>{t('RSIK.Parallel.Reverse')}</Button></div>
  <div className={styles.hint}>{t(connect&&(status==='RSIK.Parallel.Pick'||status==='RSIK.Parallel.Place')?'RSIK.Parallel.ConnectHelp':status)}</div>
  </div>
 </div>;
}
