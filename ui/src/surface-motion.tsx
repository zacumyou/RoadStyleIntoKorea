import React, {useLayoutEffect, useRef, useState} from "react";
import "./surface-motion.css";

const exitTime = 140;
const reducedMotion = () => window.matchMedia?.("(prefers-reduced-motion: reduce)").matches;

export function useSurfaceMotion<T>(value: T | null) {
 const active = value !== null;
 const last = useRef<T | null>(value);
 const [retained,setRetained] = useState(active);
 const [entered,setEntered] = useState(false);
 const closing = !active && retained;
 const displayed = active ? value : retained ? last.current : null;

 useLayoutEffect(() => {
  if (value !== null) last.current = value;
 }, [value]);

 useLayoutEffect(() => {
  if (active) {
   setRetained(true);
   if (reducedMotion()) {setEntered(true);return;}
   let frame = requestAnimationFrame(() => frame = requestAnimationFrame(() => setEntered(true)));
   return () => cancelAnimationFrame(frame);
  }
  if (!retained) return;
  const focused = document.activeElement;
  if (focused instanceof HTMLElement && focused.closest('[data-rsik-motion="closing"]')) focused.blur();
  const finish = () => {setEntered(false);setRetained(false);last.current=null;};
  if (reducedMotion()) {finish();return;}
  const timer = window.setTimeout(finish,exitTime);
  return () => window.clearTimeout(timer);
 }, [active,retained]);

 const stopInput = (event: React.SyntheticEvent) => {
  if (!closing) return;
  event.preventDefault();
  event.stopPropagation();
 };
 const props = {
  "data-rsik-motion": closing ? "closing" : entered ? "shown" : "entering",
  "aria-hidden": closing || undefined,
  inert: closing ? "" : undefined,
  onClickCapture: stopInput,
  onKeyDownCapture: stopInput,
  onMouseDownCapture: stopInput,
  onMouseUpCapture: stopInput,
  onFocusCapture: (event: React.FocusEvent<HTMLElement>) => {if (closing) event.target.blur();},
 };
 return {displayed,closing,props};
}

export function MotionSection({visible,className,children}: {
 visible: boolean;className?: string;children: React.ReactNode;
}) {
 const motion = useSurfaceMotion(visible ? true : null);
 return motion.displayed ? <div {...motion.props} className={className}>{children}</div> : null;
}
