import {useSurfaceMotion} from "./surface-motion";
﻿import React from 'react';
import {bindValue,useValue,trigger} from 'cs2/api';
import {Tooltip} from "cs2/ui";
import {Button} from "./controls";
import {useLocalization} from 'cs2/l10n';
import {localeAttributes,localize} from './localization';
import rotate from './rotate-cw.svg';import remove from './remove-paint.svg';import close from './close.svg';
import styles from './fill-context.module.css';
const context=bindValue<string>('RoadStyleIntoKorea','fillContext','');
const busy=bindValue<boolean>('RoadStyleIntoKorea','fillBusy',false);
export function FillContext(){const raw=useValue(context),locked=useValue(busy);const {translate}=useLocalization();const t=localize(translate,translate('RSIK.Menu.Language','en')==='ko');const motion=useSurfaceMotion(raw||null);if(!motion.displayed)return null;
 let state:{x:number,y:number,color:number};try{state=JSON.parse(motion.displayed);}catch{return null;}
 const action=(name:string)=>trigger('RoadStyleIntoKorea','fillContextCommand',name);
 const label=t(['RSIK.UI.WhiteSolid','RSIK.UI.YellowSolid','RSIK.UI.BusBlueSolid'][state.color]);
 return <div {...localeAttributes(translate)} {...motion.props} className={styles.context} role="dialog" aria-label={t('RSIK.Fill.Context')} style={{left:`${Math.max(2,Math.min(98,state.x*100))}%`,top:`${Math.max(3,Math.min(92,state.y*100))}%`,transform:`translate(${state.x>.65?'-100%':'0'},${state.y>.75?'-100%':'0'})`}} onMouseDown={e=>e.stopPropagation()} onContextMenu={e=>e.preventDefault()}>
 <div className={styles.heading}><span>{label}</span><Button disabled={locked} className={styles.close} aria-label={t('RSIK.Fill.Close')} onSelect={()=>action('close')}><img src={close} alt=""/></Button></div>
 <div className={styles.actions}><Tooltip tooltip={t('RSIK.Fill.Change')}><Button disabled={locked} className={styles.change} aria-label={t('RSIK.Fill.Change')} onSelect={()=>action('next')}><img src={rotate} alt=""/><span>{t('RSIK.Fill.Change')}</span></Button></Tooltip><Tooltip tooltip={t('RSIK.Fill.Delete')}><Button disabled={locked} className={styles.remove} aria-label={t('RSIK.Fill.Delete')} onSelect={()=>action('delete')}><img src={remove} alt=""/><span>{t('RSIK.Fill.Delete')}</span></Button></Tooltip></div>
 </div>;
}
