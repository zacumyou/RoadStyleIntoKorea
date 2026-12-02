import React from "react";

type CardPhase="hidden"|"shown"|"leaving";
export function useCardPhase(active:boolean, delay=0) {
 const [phase,setPhase]=React.useState<CardPhase>("hidden");
 const shownAt=React.useRef<number|null>(null);
 React.useEffect(()=>{
  let timer:number|undefined;
  if(active){
   const show=()=>{shownAt.current=Date.now();setPhase("shown");};
   if(shownAt.current!==null || delay===0)show();
   else timer=window.setTimeout(show,delay);
  }else if(shownAt.current!==null){
   const reduced=window.matchMedia?.("(prefers-reduced-motion: reduce)").matches;
   if(reduced){shownAt.current=null;setPhase("hidden");return;}
   const leave=()=>{
    setPhase("leaving");
    timer=window.setTimeout(()=>{shownAt.current=null;setPhase("hidden");},160);
   };
   // Let a delayed card finish entering before reversing its movement.
   const hold=delay?Math.max(0,200-(Date.now()-shownAt.current)):0;
   if(hold)timer=window.setTimeout(leave,hold);else leave();
  }
  return ()=>window.clearTimeout(timer);
 },[active,delay]);
 return phase;
}
