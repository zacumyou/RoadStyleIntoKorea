import React from "react";
import {trigger} from "cs2/api";
import {ValueUnit} from "ui-units";
import styles from "./menu.module.css";

export function FillDistance({label,value,disabled}:{label:string,value:number,disabled:boolean}){
 const [drag,setDrag]=React.useState<number|null>(null);
 const rail=React.useRef<HTMLDivElement>(null);
 const release=React.useRef<(()=>void)|null>(null);
 const shown=drag??value;
 const percent=((shown-1)/47*100)+"%";
 const clamp=(v:number)=>Math.min(48,Math.max(1,Math.round(v)));
 React.useEffect(()=>{
  if(disabled)setDrag(null);
  return ()=>release.current?.();
 },[disabled]);
 function commit(v:number){
  if(!disabled&&v!==value)trigger("RoadStyleIntoKorea","fillRange",v);
 }
 function start(e:React.MouseEvent<HTMLDivElement>){
  if(disabled||e.button!==0||!rail.current)return;
  e.preventDefault();e.stopPropagation();e.currentTarget.focus();
  release.current?.();
  const rect=rail.current.getBoundingClientRect();
  const at=(x:number)=>clamp(1+47*(x-rect.left)/Math.max(1,rect.width));
  const move=(m:MouseEvent)=>setDrag(at(m.clientX));
  const stop=()=>{
   window.removeEventListener("mousemove",move);
   window.removeEventListener("mouseup",finish);
   window.removeEventListener("blur",cancel);
   release.current=null;
  };
  const cancel=()=>{stop();setDrag(null)};
  const finish=(m:MouseEvent)=>{cancel();commit(at(m.clientX))};
  setDrag(at(e.clientX));release.current=stop;
  window.addEventListener("mousemove",move);
  window.addEventListener("mouseup",finish);
  window.addEventListener("blur",cancel);
 }
 function key(e:React.KeyboardEvent){
  if(disabled||release.current)return;
  const steps:Record<string,number>={ArrowLeft:-1,ArrowDown:-1,ArrowRight:1,ArrowUp:1,PageDown:-5,PageUp:5,Home:-48,End:48};
  if(!steps[e.key])return;
  e.preventDefault();e.stopPropagation();commit(clamp(value+steps[e.key]));
 }
 return <div className={styles.fillRange}>
  <span>{label}</span><strong><ValueUnit value={shown} unit="m"/></strong>
  <div className={styles.distanceSlider} role="slider" aria-label={label} aria-valuemin={1} aria-valuemax={48}
   aria-valuenow={shown} aria-valuetext={shown+" m"} aria-disabled={disabled} tabIndex={disabled?-1:0}
   onMouseDown={start} onKeyDown={key} data-dragging={drag!==null?"yes":"no"}>
   <div className={styles.distanceRail} ref={rail}>
    <div className={styles.distanceFill} style={{width:percent}}/>
    <div className={styles.distanceThumb} style={{left:percent}}/>
   </div>
  </div>
 </div>;
}
