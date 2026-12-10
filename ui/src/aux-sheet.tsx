import type {useSurfaceMotion} from "./surface-motion";
import React, {useLayoutEffect, useRef, useState} from "react";
import {Scrollable,Tooltip} from "cs2/ui";
import {trigger} from "cs2/api";
import {ToolPanelHeader} from "./tool-panel-header";
import styles from "./menu.module.css";



type Props = {
 motion: ReturnType<typeof useSurfaceMotion<string>>;
 title: string; closeLabel: string; resizeLabel: string; toggleLabel:string; disabled: boolean;
 ownScroll: boolean; expanded: boolean; onToggle: () => void; layout: number; initialHeight: number; children: React.ReactNode;
};

export function AuxSheet({motion, title, closeLabel, resizeLabel, toggleLabel, disabled, layout, initialHeight, ownScroll, expanded, onToggle, children}: Props) {
 const sheet = useRef<HTMLDivElement>(null);
 const ruler = useRef<HTMLSpanElement>(null);
 const initialized = useRef(false);
 const [large, setLarge] = useState(false);

 useLayoutEffect(() => {
  const el=sheet.current!, workspace=el.parentElement!, gauge=ruler.current!;
  let frame=0, target=-1;
  const measure=()=>{
   const unit=gauge.getBoundingClientRect().width/100;
   const available=workspace.getBoundingClientRect().height;
   if(unit<=0||available<=0)return;
   const reserve=large?Math.min(48*unit,available*.12):Math.min(80*unit,available*.24);
   const limit=Math.max(1,available-reserve-8*unit);
   const next=motion.closing?0:expanded?(large?limit:Math.min(initialHeight*unit,limit)):Math.min(46*unit,limit);
   if(Math.abs(next-target)<.1)return;
   target=next;
   cancelAnimationFrame(frame);
   const start=initialized.current?el.getBoundingClientRect().height:0;
   initialized.current=true;
   const finish=()=>{
    el.style.height=next+"px";
    el.setAttribute("data-folded",String(!expanded));
    el.dispatchEvent(new Event("rsik-sheet-size"));
   };
   if(Math.abs(next-start)<.5||window.matchMedia?.("(prefers-reduced-motion: reduce)").matches){
    finish();return;
   }
   el.style.height=start+"px";
   el.setAttribute("data-folded","false");
   const began=performance.now();
   const tick=(now:number)=>{
    const t=Math.min(1,Math.max(0,(now-began)/(motion.closing?120:200)));
    if(t>=1){finish();return;}
    el.style.height=(start+(next-start)*(1-Math.pow(1-t,3)))+"px";
    if(typeof ResizeObserver==="undefined")el.dispatchEvent(new Event("rsik-sheet-size"));
    frame=requestAnimationFrame(tick);
   };
   frame=requestAnimationFrame(tick);
  };
  measure();
  const observer=typeof ResizeObserver!=="undefined"?new ResizeObserver(measure):null;
  observer?.observe(workspace);observer?.observe(gauge);
  window.addEventListener("resize",measure);
  return ()=>{cancelAnimationFrame(frame);observer?.disconnect();window.removeEventListener("resize",measure);};
 },[layout,initialHeight,expanded,large,motion.closing]);

 function toggle() {
  onToggle();
  trigger("audio","playSound","select-item",1);
 }
 function toggleSize() {
  setLarge(!expanded || !large);
  if (!expanded) onToggle();
  trigger("audio","playSound","select-item",1);
 }
 return <div {...motion.props} ref={sheet} role="region" aria-label={title} data-aux-sheet="true" className={styles.auxSheet} data-expanded={expanded}>
  <span ref={ruler} className={styles.sheetRuler} aria-hidden="true"/>
  <ToolPanelHeader label={closeLabel} disabled={disabled}>
   <span className={styles.groupTitle}>{title}</span>
   <Tooltip tooltip={toggleLabel}><button type="button" disabled={disabled} aria-controls="rsik-aux-content" aria-expanded={expanded}
    aria-label={toggleLabel} className={styles.sheetToggle} onClick={toggle}>
    <span aria-hidden="true" className={styles.sheetChevron}/>
   </button></Tooltip>
   <Tooltip tooltip={resizeLabel}><button type="button" disabled={disabled} aria-controls="rsik-aux-content" aria-pressed={expanded && large}
    aria-label={resizeLabel} className={styles.sheetToggle} onClick={toggleSize}>
    <svg viewBox="0 0 20 20" aria-hidden="true" className={styles.sheetSizeIcon}>
     <path d={expanded && large ? "M2 8h6V2m0 6L2 2m16 10h-6v6m0-6 6 6" : "M2 8V2h6M2 2l6 6m10 4v6h-6m6 0-6-6"}
      fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round"/>
    </svg>
   </button></Tooltip>
  </ToolPanelHeader>
  <div id="rsik-aux-content" data-sheet-scroll="true" aria-hidden={!expanded} className={styles.sheetBody}>
   {ownScroll?children:<Scrollable className={styles.auxScroll} vertical horizontal={false} trackVisibility="scrollable" smooth={false}>{children}</Scrollable>}
  </div>
 </div>;
}
