import React from "react";
import {bindValue,trigger,useValue} from "cs2/api";
import {useLocalization} from "cs2/l10n";
import {Button} from "./controls";
import {localize} from "./localization";
import styles from "./menu.module.css";

type Group="parallel"|"panel"|"aux"|"paving"|"surface"|"speed"|"symbol"|"text";
const binding=bindValue<string>("RoadStyleIntoKorea","favorites","~");
export function useFavorites(group:Group){
 const {translate}=useLocalization();
 const label=localize(translate,translate("RSIK.Menu.Language","en")==="ko")("RSIK.UI.Favorites");
 const raw=useValue(binding);
 const {only,ids}=React.useMemo(()=>{
  let data;
  try{data=raw==="~"?null:JSON.parse(raw)?.[group];}catch{}
  return {only:data?.Only===true,ids:new Set<string>(Array.isArray(data?.Ids)?data.Ids:[])};
 },[raw,group]);
 const list=React.useRef<HTMLDivElement>(null);
 const saved=React.useRef(new Map<Group,{scroll:HTMLElement;top:number}>());
 const pending=React.useRef<Group|null>(null);
 // Resolve the game's scrolling ancestor only when switching lists, before
 // the filtered result can shrink it. Keep each tab's offset separate.
 function toggle(id:string){
  if(raw==="~")return;
  if(id===""){
   pending.current=group;
   if(!only)saved.current.delete(group);
   let node=list.current?.parentElement;
   while(node&&!node.hasAttribute("data-rsik-root")){
    if(node.scrollTop>0){
     if(!only)saved.current.set(group,{scroll:node,top:node.scrollTop});
     else node.scrollTop=0;
     break;
    }
    node=node.parentElement;
   }
  }
  trigger("RoadStyleIntoKorea","toggleFavorite",group,id);
 }
 React.useLayoutEffect(()=>{
  const entry=saved.current.get(group);
  if(pending.current===group&&entry&&entry.scroll.isConnected)
   entry.scroll.scrollTop=only?0:entry.top;
  pending.current=null;
 },[only,group]);
 return {ids,only,label,toggle,list,ready:raw!=="~",accept:(id:string)=>!only||ids.has(id)};
}
export type Favorites=ReturnType<typeof useFavorites>;

export function Star({on}:{on:boolean}){
 return <svg viewBox="0 0 24 24" aria-hidden="true">
  <path d="M10.65 3.65 Q12 .8 13.35 3.65 L15.45 8.05 20.35 8.7 Q23.35 9.1 21.15 11.25 L17.6 14.65 18.5 19.5 Q19.05 22.5 16.35 21.05 L12 18.7 7.65 21.05 Q4.95 22.5 5.5 19.5 L6.4 14.65 2.85 11.25 Q.65 9.1 3.65 8.7 L8.55 8.05 Z"
   stroke="currentColor" strokeWidth="1.65" strokeLinejoin="round" fill={on?"currentColor":"none"}/>
 </svg>;
}
export function FavoriteItem({fav,id,label,children,disabled,className="",style}:{
 fav:Favorites;id:string;label:string;children:React.ReactNode;disabled?:boolean;className?:string;style?:React.CSSProperties;
}){
 const on=fav.ids.has(id);
 return <div className={styles.favoriteItem+" "+className} style={style}>
  {children}
  <Button className={styles.favoriteStar} aria-label={fav.label+" · "+label} selected={on}
   aria-pressed={on} disabled={disabled||!fav.ready} onSelect={()=>fav.toggle(id)}><Star on={on}/></Button>
 </div>;
}
