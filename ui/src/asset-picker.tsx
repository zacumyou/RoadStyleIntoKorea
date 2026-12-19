import React from "react";
import {Tooltip} from "cs2/ui";
import {useLocalization} from "cs2/l10n";
import {Button} from "./controls";
import {FavoriteItem,Favorites,Star} from "./favorites";
import {localize} from "./localization";
import styles from "./menu.module.css";

export function FavoriteTab({fav,disabled}:{fav:Favorites;disabled?:boolean}){
 return <Button className={styles.starTab} selected={fav.only} aria-pressed={fav.only} disabled={disabled||!fav.ready}
  aria-label={fav.label} onSelect={()=>fav.toggle("")}><Star on={fav.only}/>{fav.label}</Button>;
}

export function AssetTabs({fav,disabled,recent,onRecent}:{
 fav:Favorites;disabled?:boolean;recent?:boolean;onRecent?:(recent:boolean)=>void;
}){
 const {translate}=useLocalization(),ko=translate("RSIK.Menu.Language","en")==="ko";
 const t=localize(translate,ko);
 function select(next:boolean){
  onRecent?.(next);
  if(fav.only)fav.toggle("");
 }
 return <div className={styles.quickBar}>
  <Button disabled={disabled} selected={!fav.only&&!recent} aria-pressed={!fav.only&&!recent} onSelect={()=>select(false)}>{ko?"전체":t("RSIK.UI.AllTools")}</Button>
  {onRecent&&<Button disabled={disabled} selected={!fav.only&&!!recent} aria-pressed={!fav.only&&!!recent}
   onSelect={()=>select(true)}>{ko?"최근 선택":translate("RSIK.UI.Recent","Recent")}</Button>}
  <FavoriteTab fav={fav} disabled={disabled}/>
 </div>;
}

// Explicit rows also keep incomplete search results at their original column widths.
export function AssetGrid<T>({items,render,compact=false,short=false,wide=false,source}:{
 items:T[];render:(item:T)=>React.ReactElement;compact?:boolean;short?:boolean;wide?:boolean;source?:"quick"|"catalog";
}){
 const columns=wide?1:compact?6:3;
 const lines:React.ReactNode[]=[];
 for(let i=0;i<items.length;i+=columns){
  const cells=items.slice(i,i+columns).map(render);
  while(cells.length<columns)cells.push(<div key={"empty"+cells.length} className={styles.emptyPlate} aria-hidden="true"/>);
  lines.push(<div key={i} data-sign-row={source} data-asset-row={columns}
   className={compact?styles.signRecent:styles.modularGrid+(short?" "+styles.shortRow:"")}>{cells}</div>);
 }
 return <div className={styles.plateList}>{lines}</div>;
}

export function AssetCard({fav,id,label,tooltip,selected,onSelect,icon,fallback,disabled,children}:{
 fav:Favorites;id:string;label:string;tooltip?:string;selected:boolean;onSelect:()=>void;icon?:string;
 fallback?:string;disabled?:boolean;children?:React.ReactNode;
}){
 return <FavoriteItem fav={fav} id={id} label={label} disabled={disabled}>
  <Tooltip tooltip={tooltip||label}><Button className={styles.plateCard} selected={selected} aria-pressed={selected}
   aria-label={label} disabled={disabled} onSelect={onSelect}>
   {icon&&<img className={styles.assetThumb} src={icon} alt="" onError={e=>{
    if(fallback&&e.currentTarget.getAttribute("src")!==fallback)e.currentTarget.src=fallback;
   }}/>}
   <span className={styles.plateCaption}><span className={styles.plateLabel}>{children??label}</span></span>
  </Button></Tooltip>
 </FavoriteItem>;
}
