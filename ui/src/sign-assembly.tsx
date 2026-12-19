import React from "react";
import styles from "./menu.module.css";

const shafts=[
 "M30 9h3v47h-3z",
 "M33 13h9v3h-9z M33 20h9v3h-9z",
 "M46 57V22q0-12-12-12H10V7h24q15 0 15 15v35z",
 "M30 9h3v47h-3z M21 4h22l-2 6H19z M31 29l5 5-5 5-5-5z M34 42h4v8h-4z"
];
export function MountShape({mount}:{mount:number}){
 return <svg className={styles.mountShape} viewBox="0 0 64 60" aria-hidden="true"><path fill="currentColor" d={shafts[mount]}/></svg>;
}
function Plate({src,x,y}:{src:string;x:number;y:number}){
 return <svg x={x-9} y={y-9} width="18" height="18" viewBox="95 45 356 356" overflow="hidden">
  <image href={src} xlinkHref={src} x="0" y="0" width="512" height="512"/>
 </svg>;
}
export function Assembly({mount,icon,extra,speed,led,large}:{mount:number;large:boolean;icon?:string;extra?:string;speed?:string;led:boolean}){
 const x=(large?[31,23,14,31]:[31,26,11,31])[mount],y=(large?[16,17,14,22]:[16,17,10,18])[mount];
 const scale=large?1.5:1;
 return <svg className={styles.signAssembly} viewBox="0 0 64 62" aria-hidden="true">
  {mount===1?<path d="M40 6v47" stroke="#657480" strokeWidth="4" strokeDasharray="4 2"/>:<path d="M8 57h48" stroke="#55646d"/>}<path fill="#aebdc6" d={large&&mount===3?"M30 9h3v47h-3z M21 4h22l-2 6H19z M34 50h4v6h-4z":shafts[mount]}/>
  {large&&mount===3&&<path d="M31 35l7 7-7 7-7-7z" fill="#d5ac58"/>}
  <g transform={"translate("+x+" "+y+") scale("+scale+") translate("+(-x)+" "+(-y)+")"}>
  {speed!==undefined?<g>{led&&<rect x={x-9} y={y-9} width="18" height="18" rx="1" fill="#151b20"/>}
   <circle cx={x} cy={y} r="7.6" fill="#f6f5f1" stroke="#de4f46" strokeWidth="2"/>
   <text x={x} y={y+2.2} textAnchor="middle" fill="#15212a" fontSize="6.6" fontWeight="bold">{speed}</text></g>:
   icon&&<Plate src={icon} x={x} y={y}/>}
  {extra&&mount!==3&&<Plate src={extra} x={x} y={y+15}/>}
  </g>
 </svg>;
}

export type SlotView={lit:boolean;icon?:string;extra?:string;large:boolean;speed?:string;name:string;id:number};
export function SlotImage({slot}:{slot:SlotView}){
 if(slot.icon)return <img className={styles.slotIcon} src={slot.icon} alt=""/>;
 return <svg className={styles.slotIcon} viewBox="0 0 18 18" aria-hidden="true">
  <circle cx="9" cy="9" r="7.5" fill="#fff" stroke="#e55145" strokeWidth="2"/>
  <text x="9" y="11" textAnchor="middle" fill="#15212a" fontSize="6" fontWeight="bold">{slot.speed||"–"}</text>
 </svg>;
}
export function StackPreview({slots,lamp,mirror,focus,choose,attaching}:{
 attaching:boolean;
 slots:SlotView[];lamp:boolean;mirror:boolean;focus:number;choose:(i:number)=>void;
}){
 // Schematic view. Slot 1 is the lowest sign or the sign at the free end.
 const weights=slots.map(s=>(s.large?1.35:1)*(lamp||!s.extra?1:1.65));
 const total=weights.reduce((a,b)=>a+b,0),unit=Math.min(30,(lamp?74:66)/total);
 const shaft=mirror?6:84;
 let offset=0;
 return <svg viewBox="0 0 90 80" className={styles.signAssembly}>
  {attaching?<path d="M45 3V77" stroke="#869fac" strokeDasharray="4 2" strokeWidth="4"/>:<>
  <path d="M9 77H81" stroke="#536775" strokeWidth="1"/>
  <path d={lamp?"M"+shaft+" 77V35q0-11 "+(mirror?10:-10)+"-11H"+(mirror?78:12):"M45 77V"+(75-total*unit)}
    stroke="#acbbc4" fill="none" strokeWidth="2.5"/></>}
  {slots.map((s,i)=>{
    const w=weights[i]*unit,size=unit*(s.large?1.35:1);
    const x=lamp?(mirror?82-offset-w/2:8+offset+w/2):45,y=lamp?24:74-offset-w+size/2;
    offset+=w;
    return <g key={i} onClick={()=>choose(i)} style={{cursor:"pointer"}}>
     <title>{s.name}</title>
     {s.extra&&lamp&&<path d={"M"+x+" 24v"+size*.78} stroke="#acbbc4" strokeWidth="1.6"/>}
     {i===focus&&<rect x={x-size/2} y={y-size/2} width={size} height={size} rx="3" stroke="#69d8ff" strokeWidth="1" fill="#2e607b"/>}
     <svg x={x-size*.49} y={y-size*.49} width={size*.98} height={size*.98} viewBox="0 0 18 18">
      {s.icon?<Plate src={s.icon} x={9} y={9}/>:<circle cx="9" cy="9" r="7" fill="white" stroke="#e55145" strokeWidth="2"/>}
     </svg>
     {s.extra&&<svg x={x-size*.47} y={y+size*.32} width={size*.94} height={size*.94} viewBox="0 0 18 18">
      <Plate src={s.extra} x={9} y={9}/>
     </svg>}
    </g>;
  })}
 </svg>;
}
