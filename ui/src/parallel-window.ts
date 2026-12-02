// A hidden/opening Gameface panel can report zero height and emit scroll events.
export function parallelWindowRow(top:number,height:number,count:number):number {
 if(!Number.isFinite(top)||!Number.isFinite(height)||height<=0||top<=0||count<=0)return 0;
 const last=Math.max(0,Math.ceil(count/3)-1);
 return Math.min(last,Math.max(0,Math.floor(top/(height*104/220))-1));
}
export function clampParallelRow(row:number,count:number):number {
 return Number.isFinite(row)?Math.min(Math.max(0,Math.floor(row)),Math.max(0,Math.ceil(count/3)-1)):0;
}
