import {SearchField} from "./search-field";
import {MotionSection, useSurfaceMotion} from "./surface-motion";
import React,{useState,useEffect,useRef} from 'react';
import {bindValue,useValue,trigger} from 'cs2/api';
import {Scrollable} from "cs2/ui";
import {Button} from "./controls";
import {useLocalization} from 'cs2/l10n';
import {localize} from './localization';
import {signPlacement} from './sign-placement';
import dragIcon from './preset-drag.svg';
import shiftIcon from './preset-shift.svg';
import clickIcon from './preset-click.svg';
import cancelIcon from './preset-cancel.svg';
import styles from './menu.module.css';
type Preset={Id:string;Name:string;Road:string;Width:number;Lanes:number};
type State={Current?:Preset;Saved?:Preset[];Pick?:boolean;Busy?:boolean;Undo?:boolean;Selected?:number;Done?:number;Total?:number;Skipped?:number;Message?:string};
const state$=bindValue<string>('RoadStyleIntoKorea','presetState','{}');
const send=(command:string,value='')=>trigger('RoadStyleIntoKorea','presetCommand',command,value);
export function StylePresets({motion,anchor,placementKey,ko,library=false,onClose,onLoad}:{motion:ReturnType<typeof useSurfaceMotion<string>>["props"];anchor:React.RefObject<HTMLDivElement>;placementKey:string;ko:boolean;library?:boolean;onClose:()=>void;onLoad:()=>void}){
 const raw=useValue(state$);let state:State={};try{state=JSON.parse(raw);}catch{}
 const {translate}=useLocalization(),t=localize(translate,ko),text=(key:string)=>t('RSIK.UI.Preset.'+key);
 const [saving,setSaving]=useState(false),[name,setName]=useState(''),[editing,setEditing]=useState(''),[deleting,setDeleting]=useState(''),[query,setQuery]=useState('');
 const panel=useRef<HTMLDivElement>(null),[floating,setFloating]=useState<ReturnType<typeof signPlacement>|null>(null);
 const current=state.Current,busy=!!state.Busy;
 useEffect(()=>{let frame=0;const place=()=>{frame=0;if(!anchor.current||!panel.current)return;const next=signPlacement(anchor.current.getBoundingClientRect(),panel.current.getBoundingClientRect().width,Math.min(panel.current.scrollHeight+2,window.innerHeight*.85),window.innerWidth,window.innerHeight);setFloating(old=>old&&JSON.stringify(old)===JSON.stringify(next)?old:next);};const schedule=()=>{if(!frame)frame=requestAnimationFrame(place);};schedule();const observer=typeof ResizeObserver!=='undefined'?new ResizeObserver(schedule):null;if(anchor.current)observer?.observe(anchor.current);if(panel.current)observer?.observe(panel.current);window.addEventListener('resize',schedule);return()=>{if(frame)cancelAnimationFrame(frame);observer?.disconnect();window.removeEventListener('resize',schedule);};},[anchor,placementKey,library,raw,saving]);
 useEffect(()=>()=>trigger('RoadStyleIntoKorea','menuSearchFocus',false),[]);
 const inputProps={onFocus:()=>trigger('RoadStyleIntoKorea','menuSearchFocus',true),onBlur:()=>trigger('RoadStyleIntoKorea','menuSearchFocus',false),onKeyDown:(e:React.KeyboardEvent<HTMLInputElement>)=>{e.stopPropagation();if(e.key==='Escape')e.currentTarget.blur();}};

 const action=(key:string,callback:()=>void,disabled=false)=><Button disabled={disabled||busy} className={styles.presetButton} onSelect={callback}><span>{text(key)}</span></Button>;
 const info=(p:Preset)=>`${p.Width.toFixed(1)}\u00a0m · ${p.Lanes}\u00a0${text('Lanes')}`;
 const saved=state.Saved??[];
 const filtered=saved.filter(p=>p.Name.toLocaleLowerCase().includes(query.trim().toLocaleLowerCase()));
 const safeName=(p:Preset)=>!p.Name||p.Name===p.Road?text('Captured'):p.Name;
 const hint=(icon:string,key:string)=><div className={styles.presetInstruction}><img src={icon} alt=""/><span>{text(key)}</span></div>;
 return <div {...motion} ref={panel} data-rsik-menu="true" className={styles.signPanel+' '+styles.presetPanel} style={floating?{...floating,position:'fixed',right:'auto',marginTop:0}:undefined}>
  <div className={styles.presetHeader}><span>{text(library?'Manage':'Title')}</span><Button className={styles.presetClose} aria-label={t('RSIK.UI.Close')} onSelect={onClose}><img src={cancelIcon} alt=""/></Button></div>
  {!library&&<>
   <div className={styles.presetInstructions}>{state.Pick?hint(clickIcon,'PickHint'):<>{hint(dragIcon,'DragApply')}{hint(shiftIcon,'ShiftPick')}</>}{!state.Pick&&hint(cancelIcon,'CancelDrag')}</div>
   {current&&!state.Pick&&<><div className={styles.presetSource}><div className={styles.presetName}>{safeName(current)}</div><div className={styles.presetMeta}>{info(current)}</div></div>
    <div className={styles.presetActions}>{action('Save',()=>{setSaving(!saving);setName('');})}{action('Undo',()=>send('undo'),!state.Undo)}</div>
    <MotionSection visible={saving} className={styles.presetSave}><input {...inputProps} maxLength={60} value={name} disabled={busy} placeholder={text('Name')} aria-label={text('Name')} onChange={e=>setName(e.target.value)}/><div className={styles.presetActions}>{action('SaveConfirm',()=>{send('save',name);setSaving(false);},!name.trim())}{action('Cancel',()=>setSaving(false))}</div></MotionSection>
   </>}
  </>}
  {library&&<Scrollable className={styles.presetScroll} vertical horizontal={false} trackVisibility="scrollable" smooth={false}><div className={styles.presetLibrary}><SearchField value={query} onChange={setQuery} label={text('Search')} clearLabel={t('RSIK.UI.ClearSearch')}/>{filtered.map(p=><div className={styles.presetEntry} key={p.Id}>
   <div className={styles.presetName}>{safeName(p)}</div><div className={styles.presetMeta}>{info(p)}</div>
   <MotionSection visible={editing===p.Id}><input {...inputProps} maxLength={60} value={name} aria-label={text('Name')} onChange={e=>setName(e.target.value)}/><div className={styles.presetActions}>{action('Rename',()=>{send('rename',p.Id+'|'+name);setEditing('');},!name.trim())}{action('Cancel',()=>setEditing(''))}</div></MotionSection>{editing!==p.Id&&<div className={styles.presetActions}>{action('Use',()=>{send('load',p.Id);onLoad();})}{action('Rename',()=>{setEditing(p.Id);setName(safeName(p));})}{action(deleting===p.Id?'ConfirmDelete':'Delete',()=>{if(deleting===p.Id){send('delete',p.Id);setDeleting('');}else setDeleting(p.Id);})}{deleting===p.Id&&action('Cancel',()=>setDeleting(''))}</div>}
  </div>)}{!filtered.length&&<div className={styles.hint}>{saved.length?t('RSIK.UI.NoResults'):text('Empty')}</div>}</div></Scrollable>}
  {state.Message&&<div role="status" aria-live="polite" className={styles.presetStatus}>{text(state.Message)}{busy&&` · ${state.Done}/${state.Total}`}{!!state.Skipped&&` · ${text('Skipped')} ${state.Skipped}`}</div>}
 </div>;
}
