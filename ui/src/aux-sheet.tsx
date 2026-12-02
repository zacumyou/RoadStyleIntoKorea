import React, {useLayoutEffect, useRef, useState} from "react";
import {Scrollable} from "cs2/ui";
import {trigger} from "cs2/api";
import {ToolPanelHeader} from "./tool-panel-header";
import styles from "./menu.module.css";

type Props = {
 title: string; closeLabel: string; resizeLabel: string; disabled: boolean;
 layout: number; initialHeight: number; rememberHeight: (height: number) => void; children: React.ReactNode;
};

function limits(workspace: HTMLElement) {
 const rem = parseFloat(getComputedStyle(document.documentElement).fontSize) || 1;
 const available = workspace.clientHeight / rem;
 // Keep part of the original list reachable even at the largest sheet size.
 const max = Math.max(1, Math.floor(available - Math.min(80, available * .24) - 8));
 return {min: Math.min(118, max), max, rem};
}
const clamp = (n: number, min: number, max: number) => Math.max(min, Math.min(n, max));

export function AuxSheet({title, closeLabel, resizeLabel, disabled, layout, initialHeight, rememberHeight, children}: Props) {
 const sheet = useRef<HTMLDivElement>(null);
 const [range, setRange] = useState({min:118, max:initialHeight, rem:1});
 const [requested, setRequested] = useState(initialHeight);
 const height = clamp(requested, range.min, range.max);
 const [resizing, setResizing] = useState(false);
 const gesture = useRef<{y:number; start:number; current:number} | null>(null);
 const remember = useRef(rememberHeight);
 remember.current = rememberHeight;

 useLayoutEffect(() => {
  const workspace = sheet.current!.parentElement!;
  const measure = () => {
   const next = limits(workspace);
   setRange(old => old.min===next.min && old.max===next.max && old.rem===next.rem ? old : next);
  };
  measure();
  const observer = typeof ResizeObserver !== "undefined" ? new ResizeObserver(measure) : null;
  observer?.observe(workspace);
  window.addEventListener("resize", measure);
  return () => {observer?.disconnect();window.removeEventListener("resize", measure);};
 }, [layout, disabled]);

 useLayoutEffect(() => {
  function move(event: MouseEvent) {
   if (!gesture.current || !sheet.current) return;
   const {min,max,rem}=limits(sheet.current.parentElement!);
   const g=gesture.current;
   g.current=clamp(g.start+(g.y-event.clientY)/rem,min,max);
   setRequested(g.current);
  }
  function end() {
   const g=gesture.current;
   if (!g) return;
   if (g.current!==g.start) {
    remember.current(g.current);
    trigger("audio","playSound","select-item",1);
   }
   gesture.current=null;
   setResizing(false);
  }
  function release(event: MouseEvent) {move(event);end();}
  window.addEventListener("mousemove",move);
  window.addEventListener("mouseup",release);
  window.addEventListener("blur",end);
  return () => {
   window.removeEventListener("mousemove",move);
   window.removeEventListener("mouseup",release);
   window.removeEventListener("blur",end);
  };
 },[]);

 function begin(event: React.MouseEvent<HTMLDivElement>) {
  if (disabled || event.button!==0) return;
  event.stopPropagation();event.preventDefault();event.currentTarget.focus();
  const el=sheet.current!, {rem}=limits(el.parentElement!);
  const start=el.getBoundingClientRect().height/rem;
  gesture.current={y:event.clientY,start,current:start};
  setResizing(true);
 }
 function key(event: React.KeyboardEvent) {
  if (disabled) return;
  const steps: Record<string,number>={ArrowUp:height+24,ArrowDown:height-24,Home:range.min,End:range.max};
  if (!(event.key in steps)) return;
  event.preventDefault();event.stopPropagation();
  const next=clamp(steps[event.key],range.min,range.max);
  if (next!==height) {
   setRequested(next);remember.current(next);
   if (!event.repeat) trigger("audio","playSound","select-item",1);
  }
 }
 return <div ref={sheet} role="region" aria-label={title} data-aux-sheet="true" className={styles.auxSheet} style={{height:height+"rem"}}>
  <div role="separator" aria-orientation="horizontal" aria-label={resizeLabel}
   aria-controls="rsik-aux-content" aria-valuemin={Math.round(range.min)} aria-valuemax={Math.round(range.max)}
   aria-valuenow={Math.round(height)} aria-disabled={disabled} tabIndex={disabled?-1:0}
   className={styles.sheetGrip} data-dragging={resizing} onMouseDown={begin} onKeyDown={key}><span/></div>
  <ToolPanelHeader label={closeLabel} disabled={disabled}><div className={styles.groupTitle}>{title}</div></ToolPanelHeader>
  <div id="rsik-aux-content" data-sheet-scroll="true" className={styles.sheetBody}>
   <Scrollable className={styles.auxScroll} vertical horizontal={false} trackVisibility="scrollable" smooth={false}>{children}</Scrollable>
  </div>
 </div>;
}
