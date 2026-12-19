import {useEffect,useState} from 'react';
import {bindValue,trigger,useValue} from 'cs2/api';
const tools=bindValue<string>('RoadStyleIntoKorea','recentTools','~');
const signs=bindValue<string>('RoadStyleIntoKorea','recentTextSigns','~');
export function useRecent(key:string,valid:(id:string)=>boolean){
 const saved=useValue(key==='tools'?tools:signs);
 const clean=(items:string[])=>Array.from(new Set(items.filter(valid))).slice(0,key==='tools'?24:16);
 const [recent,setRecent]=useState<string[]>([]);
 useEffect(()=>{
  if(saved==='~')return;
  let items=clean(saved.split('\n'));
  // Import the previous UI cache only when no durable history exists.
  if(!saved){try{const old=JSON.parse(localStorage.getItem('RSIK.recent.'+key)||'[]');if(Array.isArray(old))items=clean(old.filter(x=>typeof x==='string'));}catch{}
   if(items.length)trigger('RoadStyleIntoKorea','saveRecent',key,items.join('\n'));
  }
  setRecent(items);
 },[saved,key]);
 const remember=(id:string)=>{
  if(!valid(id)||saved==='~')return;
  const next=clean([id,...recent]);setRecent(next);
  trigger('RoadStyleIntoKorea','saveRecent',key,next.join('\n'));
  try{localStorage.setItem('RSIK.recent.'+key,JSON.stringify(next));}catch{}
 };
 return {recent,remember};
}
