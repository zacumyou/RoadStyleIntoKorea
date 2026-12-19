import React from "react";
import {bindValue,trigger,useValue} from "cs2/api";
import {useLocalization} from "cs2/l10n";
import {localize} from "./localization";
import {Button} from "./controls";
import styles from "./parallel-trim.module.css";

const edit=bindValue<string>("RoadStyleIntoKorea","parallelTrim","");
export function ParallelTrimOverlay(){
 const raw=useValue(edit);
 const {translate}=useLocalization();
 if(!raw)return null;
 const [token,x1,y1,a1,x2,y2,a2,x,y,angle]:number[]=JSON.parse(raw);
 const label=localize(translate,translate("RSIK.Menu.Language","en")==="ko")("RSIK.Fill.Confirm");
 function handle(x:number,y:number,angle:number){
  if(x<0||x>1||y<0||y>1)return null;
  return <div className={styles.handle} aria-hidden="true" style={{left:x*100+"%",top:y*100+"%",transform:"translate(-50%,-50%) rotate("+angle+"deg)"}}>
   <svg viewBox="0 0 32 56"><path d="M16 3V53" fill="none" stroke="#073e54" strokeWidth="4" strokeLinecap="round"/>
    <path d="M16 3V53" fill="none" stroke="#67deff" strokeWidth="2" strokeLinecap="round"/>
    <circle cx="16" cy="28" r="10.5" fill="#126484" stroke="#072e43" strokeWidth="3"/>
    <circle cx="16" cy="28" r="9" fill="none" stroke="#89e7ff" strokeWidth="1.5"/>
   </svg>
  </div>;
 }
 // Choose the side with room without rotating the checkmark or the key cap.
 const r=angle*Math.PI/180;
 const dir=Math.sin(r)>0?-1:1;
 const dx=Math.sin(r)*dir,dy=-Math.cos(r)*dir;
 const side=x<.12||y<.13&&dy<0||y>.87&&dy>0?-1:1;
 const offsetX=Math.round(dx*side*48),offsetY=Math.round(dy*side*48);
 return <div className={styles.overlay} data-rsik-trim="true">
  {handle(x1,y1,a1)}{handle(x2,y2,a2)}
  <div className={styles.anchor} style={{left:Math.max(10,Math.min(90,x*100))+"%",top:Math.max(13,Math.min(87,y*100))+"%"}}>
   <div className={styles.offset} style={{left:offsetX+"rem",top:offsetY+"rem"}}>
    <Button className={styles.confirm} aria-label={label+" (Enter)"} onSelect={()=>trigger("RoadStyleIntoKorea","parallelConfirm",token)}>
     <svg className={styles.tick} viewBox="0 0 24 24" aria-hidden="true"><path d="M4 12.2 9.5 18 20 6" stroke="white" strokeWidth="2.7" strokeLinecap="round" strokeLinejoin="round" fill="none"/></svg>
     <span className={styles.enter} aria-hidden="true"><svg viewBox="0 0 20 14"><path d="M17 2V8H3M7 4 3 8 7 12" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" fill="none"/></svg></span>
    </Button>
   </div>
  </div>
 </div>;
}
