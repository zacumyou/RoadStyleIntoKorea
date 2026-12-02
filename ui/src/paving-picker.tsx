import React from 'react';
import {bindValue,useValue,trigger} from 'cs2/api';
import {Button,Tab,navigateTabs} from "./controls";
import {useLocalization} from 'cs2/l10n';
import {localize} from './localization';
import styles from './menu.module.css';
import paving from './paving.svg';
import close from './close.svg';

const group='RoadStyleIntoKorea';
export const pavingId=bindValue<string>(group,'pavingId','1');
export const pavingCatalog=bindValue<string>(group,'pavingCatalog','[]');
const pavingWorld=bindValue<boolean>(group,'pavingWorld',false);
type Surface={id:string,name:string,icon:string};
export function usePavingAssets(){
 const raw=useValue(pavingCatalog);
 return React.useMemo<Surface[]>(()=>JSON.parse(raw||'[]'),[raw]);
}
function SelectionMark(){
 return <svg className={styles.pavingCheck} aria-hidden="true" viewBox="0 0 16 16"><path d="m3 8 3.3 3.3L13 4.8" fill="none" stroke="currentColor" strokeWidth="2"/></svg>;
}
export function PavingPicker(){
 const {translate}=useLocalization(),t=localize(translate,translate('RSIK.Menu.Language','en')==='ko');
 const selected=useValue(pavingId)||'1',world=useValue(pavingWorld),assets=usePavingAssets();
 const builtin=/^[1-5]$/.test(selected);
 const [surfaces,showSurfaces]=React.useState(!builtin),[query,setQuery]=React.useState(''),[page,setPage]=React.useState(0);
 const searchInput=React.useRef<HTMLInputElement>(null);
 const label=(a:Surface)=>translate('Assets.NAME['+a.name+']',a.name)||a.name;
 const visible=React.useMemo(()=>assets.filter(a=>(label(a)+' '+a.name).toLocaleLowerCase().includes(query.trim().toLocaleLowerCase())).sort((a,b)=>label(a).localeCompare(label(b))),[assets,query,translate]);
 const active=assets.find(a=>a.id===selected);
 const pageCount=Math.max(1,Math.ceil(visible.length/6)),current=Math.min(page,pageCount-1);
 return <div className={styles.fillControls+' '+styles.pavingPicker}>
  <div className={styles.pavingDirection}>{[false,true].map(v=>
   <Button key={String(v)} theme={{button:styles.pavingMode}} selected={world===v} aria-pressed={world===v}
    onSelect={()=>trigger(group,'pavingWorld',v)}>{t(v?'RSIK.Paving.World':'RSIK.Paving.Along')}</Button>)}</div>
  <div className={styles.pavingTabs} role="tablist" aria-label={t('RSIK.UI.Tool.Paving')} onKeyDown={navigateTabs}>{[false,true].map(v=>
   <Tab key={String(v)} theme={{button:styles.pavingTab}} selected={surfaces===v}
    onSelect={()=>showSurfaces(v)}>{t(v?'RSIK.Paving.Surfaces':'RSIK.Paving.BuiltIn')}</Tab>)}</div>
  {!surfaces?<div className={styles.pavingSwatches}>{[1,2,3,4,5].map(n=>{
   const currentStyle=selected===String(n);
   return <Button key={n} theme={{button:styles.pavingSwatch}} aria-label={t('RSIK.UI.Paving')+' '+n}
    aria-pressed={currentStyle} selected={currentStyle} onSelect={()=>trigger(group,'pavingId',String(n))}>
    <img className={styles.pavingThumb} alt="" src={'coui://rsik/RSIKThumb_CSKRBrickPed0'+n+'W8m.png'}/>
    <span className={styles.pavingNumber}>{String(n).padStart(2,'0')}{currentStyle&&<SelectionMark/>}</span>
   </Button>;
  })}</div>:<>
   <div className={styles.pavingSearch}><input ref={searchInput} value={query} aria-label={t('RSIK.Paving.Search')}
    placeholder={t('RSIK.Paving.Search')} onChange={e=>{setQuery(e.target.value);setPage(0);}}
    onFocus={()=>trigger(group,'menuSearchFocus',true)} onBlur={()=>trigger(group,'menuSearchFocus',false)} onKeyDown={e=>e.stopPropagation()}/>
    {query.length>0&&<Button theme={{button:styles.pavingClear}} aria-label={t('RSIK.Paving.ClearSearch')}
     onSelect={()=>{setQuery('');setPage(0);searchInput.current?.focus();}}><img alt="" src={close}/></Button>}
   </div>
   <div className={styles.pavingRows}>{visible.slice(current*6,current*6+6).map(a=>{
    const chosen=a.id===selected;
    return <Button key={a.id} theme={{button:styles.pavingRow}} selected={chosen} aria-pressed={chosen}
     onSelect={()=>trigger(group,'pavingId',a.id)}>
     <img className={styles.pavingThumb} alt="" src={a.icon||paving} onError={e=>{if(e.currentTarget.getAttribute('src')!==paving)e.currentTarget.src=paving;}}/>
     <span className={styles.pavingName}>{label(a)}</span>{chosen&&<SelectionMark/>}
    </Button>;
   })}</div>
   {!visible.length&&<div className={styles.hint}>{t('RSIK.Paving.Empty')}</div>}
   {pageCount>1&&<div className={styles.pavingPager}><Button theme={{button:styles.pavingPage}} disabled={current===0} onSelect={()=>setPage(current-1)}>{t('RSIK.Paving.Prev')}</Button><span>{current+1} / {pageCount}</span><Button theme={{button:styles.pavingPage}} disabled={current===pageCount-1} onSelect={()=>setPage(current+1)}>{t('RSIK.Paving.Next')}</Button></div>}
  </>}
  {!builtin&&!active&&<div className={styles.hint}>{t('RSIK.Paving.Missing')}</div>}
 </div>;
}