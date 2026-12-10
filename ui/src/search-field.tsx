import React from "react";
import {trigger} from "cs2/api";
import {Button} from "./controls";
import search from "./sign-search.svg";
import close from "./close.svg";
import styles from "./search-field.module.css";

type Props = {
 value:string; label:string; clearLabel:string; disabled?:boolean;
 onChange:(value:string)=>void; focusBinding?:"signFocus"|"menuSearchFocus";
};

export function SearchField({value,label,clearLabel,disabled,onChange,focusBinding="menuSearchFocus"}:Props){
 const input=React.useRef<HTMLInputElement>(null);
 const focused=React.useRef(false);
 function focus(active:boolean){
  focused.current=active;
  trigger("RoadStyleIntoKorea",focusBinding,active);
 }
 React.useEffect(()=>()=>{if(focused.current)trigger("RoadStyleIntoKorea",focusBinding,false);},[focusBinding]);
 return <div className={styles.field}>
  <img className={styles.searchIcon} src={search} alt=""/>
  <input ref={input} disabled={disabled} value={value} aria-label={label} placeholder={label}
   onChange={e=>onChange(e.target.value)} onFocus={()=>focus(true)} onBlur={()=>focus(false)}
   onKeyDown={e=>{
    e.stopPropagation();
    if(e.key!=="Escape"||e.nativeEvent.isComposing)return;
    e.preventDefault();
    if(value)onChange("");else e.currentTarget.blur();
   }}/>
  {!!value&&<Button theme={{button:styles.clear}} aria-label={clearLabel} disabled={disabled}
   onSelect={()=>{onChange("");input.current?.focus();}}><img src={close} alt=""/></Button>}
 </div>;
}
