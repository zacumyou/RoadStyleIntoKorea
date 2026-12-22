import {useSurfaceMotion} from "./surface-motion";
﻿import React from 'react';
import {bindValue,useValue,trigger} from 'cs2/api';

import {Button} from "./controls";
import {useLocalization} from 'cs2/l10n';
import {localeAttributes,localize} from './localization';
import remove from './remove-paint.svg';import close from './close.svg';
import styles from './fill-context.module.css';
const context=bindValue<string>('RoadStyleIntoKorea','fillContext','');
const busy=bindValue<boolean>('RoadStyleIntoKorea','fillBusy',false);
export function FillContext(){const raw=useValue(context),locked=useValue(busy);const {translate}=useLocalization();const t=localize(translate,translate('RSIK.Menu.Language','en')==='ko');const motion=useSurfaceMotion(raw||null);if(!motion.displayed)return null;
 let state:{x:number,y:number,color:number};try{state=JSON.parse(motion.displayed);}catch{return null;}
 const action=(name:string)=>trigger('RoadStyleIntoKorea','fillContextCommand',name);
 const label=t(['RSIK.Fill.White','RSIK.Fill.Yellow','RSIK.Fill.Blue'][state.color]);
 return <div {...localeAttributes(translate)} {...motion.props} className={styles.context} role="dialog" aria-label={t('RSIK.Fill.Context')} style={{left:`${Math.max(2,Math.min(98,state.x*100))}%`,top:`${Math.max(3,Math.min(92,state.y*100))}%`,transform:`translate(${state.x>.65?'-100%':'0'},${state.y>.75?'-100%':'0'})`}} onMouseDown={e=>e.stopPropagation()} onContextMenu={e=>e.preventDefault()}>
 <div className={styles.heading}><span className={styles.ink} style={{backgroundColor:['#fafafa','#e4b849','#4495df'][state.color]}} aria-hidden="true"/><span className={styles.label}>{label}</span><Button disabled={locked} className={styles.close} aria-label={t('RSIK.Fill.Close')} onSelect={()=>action('close')}><img src={close} alt=""/></Button></div>
 <div className={styles.actions}><Button disabled={locked} className={styles.change} onSelect={()=>action('next')}><svg aria-hidden="true" viewBox="0 0 20 20"><circle cx="7" cy="8" r="5" fill="#fafafa"/><circle cx="13" cy="8" r="5" fill="#e4b849"/><circle cx="10" cy="13" r="5" fill="#4495df"/></svg><span>{t('RSIK.Fill.Change')}</span></Button><Button disabled={locked} className={styles.remove} onSelect={()=>action('delete')}><img src={remove} alt=""/><span>{t('RSIK.Fill.Delete')}</span></Button></div>
 </div>;
}
