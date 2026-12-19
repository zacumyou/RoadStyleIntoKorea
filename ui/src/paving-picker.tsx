import {useFavorites} from "./favorites";
import {AssetTabs,AssetGrid,AssetCard} from "./asset-picker";
import {SearchField} from "./search-field";
import React from 'react';
import {bindValue,useValue,trigger} from 'cs2/api';
import {Button,Tab,navigateTabs} from "./controls";
import {useLocalization} from 'cs2/l10n';
import {localize} from './localization';
import styles from './menu.module.css';
import paving from './paving.svg';

const group='RoadStyleIntoKorea';
export const pavingId=bindValue<string>(group,'pavingId','1');
export const pavingCatalog=bindValue<string>(group,'pavingCatalog','[]');
const pavingWorld=bindValue<boolean>(group,'pavingWorld',false);
type Surface={id:string,name:string,icon:string};
export function usePavingAssets(){
 const raw=useValue(pavingCatalog);
 return React.useMemo<Surface[]>(()=>JSON.parse(raw||'[]'),[raw]);
}
export function PavingPicker(){
 const {translate}=useLocalization(),t=localize(translate,translate('RSIK.Menu.Language','en')==='ko');
 const selected=useValue(pavingId)||'1',world=useValue(pavingWorld),assets=usePavingAssets();
 const builtin=/^[1-5]$/.test(selected);
 const [surfaces,showSurfaces]=React.useState(!builtin),[query,setQuery]=React.useState(''),[page,setPage]=React.useState(0);
 const fav=useFavorites(surfaces?"surface":"paving");
 const [starPage,setStarPage]=React.useState(0);
 const go=fav.only?setStarPage:setPage;
 const blocks=[1,2,3,4,5].filter(n=>fav.accept(String(n)));
 const label=(a:Surface)=>translate('Assets.NAME['+a.name+']',a.name)||a.name;
 const visible=React.useMemo(()=>assets.filter(a=>fav.accept(a.id)&&(label(a)+' '+a.name).toLocaleLowerCase().includes(query.trim().toLocaleLowerCase())).sort((a,b)=>label(a).localeCompare(label(b))),[assets,query,translate,fav.only,fav.ids]);
 const active=assets.find(a=>a.id===selected);
 const pageCount=Math.max(1,Math.ceil(visible.length/6)),current=Math.min(fav.only?starPage:page,pageCount-1);
 return <div ref={fav.list} className={styles.fillControls+' '+styles.pavingPicker}>
  <div className={styles.pavingDirection}>{[false,true].map(v=>
   <Button key={String(v)} theme={{button:styles.pavingMode}} selected={world===v} aria-pressed={world===v}
    onSelect={()=>trigger(group,'pavingWorld',v)}>{t(v?'RSIK.Paving.World':'RSIK.Paving.Along')}</Button>)}</div>
  <div className={styles.pavingTabBar}><div className={styles.pavingTabs} role="tablist" aria-label={t('RSIK.UI.Tool.Paving')} onKeyDown={navigateTabs}>{[false,true].map(v=>
   <Tab key={String(v)} theme={{button:styles.pavingTab}} selected={surfaces===v}
    onSelect={()=>showSurfaces(v)}>{t(v?'RSIK.Paving.Surfaces':'RSIK.Paving.BuiltIn')}</Tab>)}</div></div>
  {surfaces&&<div className={styles.favoriteSearch}><SearchField value={query} label={t('RSIK.Paving.Search')} clearLabel={t('RSIK.UI.ClearSearch')}
    onChange={value=>{setQuery(value);setPage(0);setStarPage(0);}}/></div>}
  <AssetTabs fav={fav}/>
  {!surfaces?<>
   <AssetGrid items={blocks} render={n=><AssetCard key={n} fav={fav} id={String(n)} label={t('RSIK.UI.Paving')+' '+String(n).padStart(2,'0')}
    selected={selected===String(n)} onSelect={()=>trigger(group,'pavingId',String(n))}
    icon={'coui://rsik/RSIKThumb_CSKRBrickPed0'+n+'W8m.png'} fallback={paving}/>}/>
   {!blocks.length&&<div className={styles.hint}>{t("RSIK.UI.NoResults")}</div>}
  </>:<>
   <AssetGrid items={visible.slice(current*6,current*6+6)} render={a=><AssetCard key={a.id} fav={fav} id={a.id} label={label(a)}
    selected={a.id===selected} onSelect={()=>trigger(group,'pavingId',a.id)} icon={a.icon||paving} fallback={paving}/>}/>
   {!visible.length&&<div className={styles.hint}>{t('RSIK.Paving.Empty')}</div>}
   {pageCount>1&&<div className={styles.pavingPager}><Button theme={{button:styles.pavingPage}} disabled={current===0} onSelect={()=>go(current-1)}>{t('RSIK.Paving.Prev')}</Button><span>{current+1} / {pageCount}</span><Button theme={{button:styles.pavingPage}} disabled={current===pageCount-1} onSelect={()=>go(current+1)}>{t('RSIK.Paving.Next')}</Button></div>}
  </>}
  {!builtin&&!active&&<div className={styles.hint}>{t('RSIK.Paving.Missing')}</div>}
 </div>;
}