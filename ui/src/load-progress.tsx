import {ValueUnit} from "ui-units";
import {useCardPhase} from "./use-card-phase";
import React from 'react';
import {bindValue,useValue} from 'cs2/api';
import {useLocalization} from 'cs2/l10n';
import {localeAttributes,localize} from './localization';
import styles from './load-progress.module.css';
const visible$=bindValue<boolean>('RoadStyleIntoKorea','loadVisible',false);
const done$=bindValue<number>('RoadStyleIntoKorea','loadDone',0);
const total$=bindValue<number>('RoadStyleIntoKorea','loadTotal',0);
const finishing$=bindValue<boolean>('RoadStyleIntoKorea','loadFinishing',false);
const complete$=bindValue<boolean>('RoadStyleIntoKorea','loadComplete',false);
export function LoadProgress(){
 const visible=useValue(visible$),done=useValue(done$),total=useValue(total$),finishing=useValue(finishing$),complete=useValue(complete$);
 const {translate}=useLocalization();const ko=translate('RSIK.Menu.Language','en')==='ko';const t=localize(translate,ko);
 const phase=useCardPhase(visible);
 if(phase==="hidden")return null;
 const percent=complete?100:total>0?Math.min(99,Math.floor(100*done/total)):0;
 const number=(n:number)=>String(n).replace(/\B(?=(\d{3})+(?!\d))/g,',');
 return <div {...localeAttributes(translate)} className={styles.panel} data-leaving={phase==="leaving"?"yes":"no"}>
  <div className={styles.title}>{t(complete?'RSIK.UI.LoadComplete':finishing?'RSIK.UI.LoadFinishing':'RSIK.UI.LoadApplying')}</div>
  <div className={styles.count}>{total>0?`${number(done)}/${number(total)}`:t('RSIK.UI.LoadPreparing')}{(total>0||complete)&&<ValueUnit value={percent} unit="%"/>}</div>
  <div className={styles.track} role="progressbar" aria-label={t('RSIK.UI.LoadApplying')} aria-valuemin={0} aria-valuemax={100} aria-valuenow={total>0||complete?percent:undefined}><div className={styles.fill} style={{width:`${percent}%`}}/></div>
 </div>;
}
