import React from "react";
import styles from "./menu.module.css";

export function ToolLabel({text}:{text:string}){
 const box=React.useRef<HTMLSpanElement>(null);
 const probe=React.useRef<HTMLSpanElement>(null);
 const [lines,setLines]=React.useState<string[]>([text]);
 React.useLayoutEffect(()=>{
  function measure(){
   const node=probe.current,width=box.current?.getBoundingClientRect().width;
   if(!node||!width)return;
   const next:string[]=[];
   let current="";
   for(const word of text.trim().split(/\s+/)){
    const candidate=current?current+" "+word:word;
    node.textContent=candidate;
    if(current&&node.getBoundingClientRect().width>width){
     next.push(current);current=word;
    }else current=candidate;
   }
   next.push(current);node.textContent="";
   setLines(old=>old.length===next.length&&old.every((line,i)=>line===next[i])?old:next);
  }
  measure();
  const observer=typeof ResizeObserver==="undefined"?null:new ResizeObserver(measure);
  if(box.current)observer?.observe(box.current);
  window.addEventListener("resize",measure);
  return ()=>{observer?.disconnect();window.removeEventListener("resize",measure);};
 },[text]);
 return <span ref={box} className={styles.toolLabel}>
  <span ref={probe} aria-hidden="true" className={styles.labelProbe}/>
  {lines.map((line,i)=><span key={i} className={styles.labelLine}>{line}</span>)}
 </span>;
}
