// Both boxes use screen coordinates, including the current UI scale and scroll position.
export function parallelWindow(top:number,bottom:number,listTop:number,listHeight:number,items:number){
 const count=Math.ceil(items/3);
 if(!count||bottom<=top||listHeight<=0)return {first:0,end:Math.min(5,count)};
 const rowHeight=listHeight/count;
 const first=Math.max(0,Math.min(count-1,Math.floor((top-listTop)/rowHeight)-1));
 const end=Math.max(first+1,Math.min(count,Math.ceil((bottom-listTop)/rowHeight)+1));
 return {first,end};
}
