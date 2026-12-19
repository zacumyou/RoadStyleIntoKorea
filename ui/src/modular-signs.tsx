import {ValueUnit} from "ui-units";
import {AssetGrid,FavoriteTab} from "./asset-picker";
import {FavoriteItem,useFavorites} from "./favorites";
import React,{useState} from "react";
import {bindValue,useValue,trigger} from "cs2/api";
import {useLocalization} from "cs2/l10n";
import {Button as Control,Tab as ControlTab,navigateTabs} from "./controls";
import {Tooltip} from "cs2/ui";
import {SearchField} from "./search-field";
import {Assembly,MountShape,SlotImage,StackPreview,SlotView} from "./sign-assembly";
import panels from "./modular-panels.json";
import styles from "./menu.module.css";

// Gameface can render a disabled control without the native :disabled state.
function signControl(Component:typeof Control){
 return function SignButton(props:React.ComponentProps<typeof Control>){
  if(!props.disabled)return <Component {...props}/>;
  return <Component {...props} aria-disabled={true} className={(props.className||"")+" "+styles.signDisabled}
   tabIndex={-1} onSelect={undefined}/>;
 };
}
const Button=signControl(Control),Tab=signControl(ControlTab);

const largeFlag=1<<18,faceFlag=1<<19,extraFlag=1<<20;
function illuminated(name:string){
 if(name.startsWith("CSKRLED"))return name;
 if(name.startsWith("CSKRSpeedLimitPanel"))return name.replace("CSKRSpeedLimitPanel","CSKRLEDSpeed");
 return name.replace(/^CSKR/,"CSKRLED");
}
function measured(text:string){
 return text.split(/(\d+(?:[.,]\d+)?\s*(?:km\/h|mm|m|%)(?![a-z]))/ig).map((part,i)=>{
  if(!(i%2))return part;
  const match=part.match(/^([\d.,]+)\s*(.*)$/)!;
  return <ValueUnit key={i} value={match[1]} unit={match[2]}/>;
 });
}
const group="RoadStyleIntoKorea";
const specBinding=bindValue<number>(group,"modularSpec",250);
const sizeBinding=bindValue<number>(group,"modularSize",0);
const editBinding=bindValue<boolean>(group,"modularEdit",false);
const stackBinding=bindValue<string>(group,"modularStack","");
const iconsBinding=bindValue<string>(group,"modularIcons","{}");
const pinnedBinding=bindValue<boolean>(group,"modularPinned",false);
const liveSpeedBinding=bindValue<number>(group,"modularLiveSpeed",0);
const adviceBinding=bindValue<string>(group,"modularAdvice","");
const errorBinding=bindValue<string>(group,"modularError","");
type Panel=typeof panels[number];
const recentKey="RSIK.modular.recent";
function readRecent():number[]{
 try {const a=JSON.parse(localStorage.getItem(recentKey)||"[]");return Array.isArray(a)?a.filter(Number.isInteger).slice(0,6):[];}catch{return [];}
}
function family(name:string){
 if(name.startsWith("CSKRWarning"))return "warning";
 if(name.startsWith("CSKRReg"))return "regulatory";
 if(name.startsWith("CSKRDir"))return "directive";
 return name.startsWith("CSKRAux")?"aux":"speed";
}
export function ModularSigns({ko}:{ko:boolean}){
 const {translate}=useLocalization();
 const word=(k:string,e:string)=>ko?k:e;
 const spec=useValue(specBinding),editing=useValue(editBinding),error=useValue(errorBinding);
 const snapshot=useValue(stackBinding);
 const [focus,first,second,third,mirrored,locked,low]=snapshot?snapshot.split(",").map(Number):[0,spec,0,0,0,0,0];
 const waiting=editing&&!locked;
 const multi=!!second;
 const modifier=React.useRef(0);
 const capture=(event:React.MouseEvent)=>{modifier.current=event.ctrlKey?2:event.shiftKey?1:0;};
 const sizeMode=useValue(sizeBinding);
 const mount=(spec>>16)&3,panel=spec&255;
 const large=!!(spec&largeFlag);
 const display=waiting?0:spec;
 const current=panels.find(p=>p.id===panel);
 const auto=panel>=250,led=!!(spec&faceFlag)||panel===251||!!current?.name.startsWith("CSKRLED");
 const [pendingExtraLed,setPendingExtraLed]=useState(false);
 React.useEffect(()=>{setPendingExtraLed(false);},[focus]);
 const extraLed=(spec&0xff00)?!!(spec&extraFlag):pendingExtraLed;
 const faceLed=!!(display&faceFlag)||(display&255)===251||!!panels.find(p=>p.id===(display&255))?.name.startsWith("CSKRLED");
 function variant(p:Panel){
  const light=family(p.name)==="aux"?extraLed:faceLed;
  return light?illuminated(p.name):p.name;
 }
 const keyFor=(p:Panel)=>variant(p)+(large?"Size900":"");
 const supportsExtra=(m:number)=>m!==3;
 const attaching=mount===1;
 const lastPost=React.useRef(0);
 if(!attaching&&!editing)lastPost.current=mount;
 const canAttach=supportsExtra(mount);
 const auxiliary=canAttach?(spec>>8)&255:0;
 const pinned=useValue(pinnedBinding),liveSpeed=useValue(liveSpeedBinding);
 const advice=(useValue(adviceBinding)||"").split("|");
 const raw=useValue(iconsBinding);
 const icons:Record<string,string>=React.useMemo(()=>JSON.parse(raw||"{}"),[raw]);
 const [showExtra,setAux]=useState(false),[query,setQuery]=useState(""),[filter,setFilter]=useState("all"),[recent,setRecent]=useState(readRecent);
 const aux=canAttach&&showExtra;
 // A manual choice survives road hover updates and switching the size.
 const [shortcuts,setShortcuts]=useState<"suggested"|"recent"|null>(null);
 const fav=useFavorites(aux?"aux":"panel");
 const select=(m:number,p:number,a:number,lit=led,litExtra=extraLed,pick=false)=>{
  if(!supportsExtra(m)&&showExtra){setAux(false);setQuery("");}
  const extraId=supportsExtra(m)?a:0;
  const main=panels.find(item=>item.id===p);
  // Speed panels already have separate persisted IDs for LED and standard.
  const flags=(lit&&main&&family(main.name)!=="speed"?faceFlag:0)|(extraId&&litExtra?extraFlag:0);
  const value=flags|m<<16|extraId<<8|p;
  if(pick)trigger(group,"modularPick",value|(modifier.current<<21));
  else trigger(group,"modularSelect",value);
  modifier.current=0;
 };
 const catalog=React.useMemo(()=>{
  const build=(suffix:string)=>panels.filter(p=>{
   const light=family(p.name)==="aux"?extraLed:led;
   if(family(p.name)==="speed"&&light!==p.name.startsWith("CSKRLED"))return false;
   return Object.prototype.hasOwnProperty.call(icons,(light?illuminated(p.name):p.name)+suffix);
  });
  return [build(""),build("Size900")];
 },[icons,led,extraLed]);
 const available=catalog[large?1:0];
 function label(p:Panel){
  const name=variant(p);
  const fallback=(name!==p.name?"LED ":"")+(ko?p.label:p.name);
  return translate("Assets.NAME["+name+"]",fallback)||fallback;
 }
 function choose(p:Panel){
  select(mount,aux?panel:p.id,aux?p.id:auxiliary,led,extraLed,!aux&&mount!==3);
  const ids=[p.id,...recent.filter(n=>n!==p.id)].slice(0,6);setRecent(ids);
  try{localStorage.setItem(recentKey,JSON.stringify(ids));}catch{}
 }
 const action=(text:string,on:boolean,fn:()=>void,icon?:React.ReactNode,disabled=false)=><Button key={text} disabled={disabled} className={on?styles.signActive:styles.signOption} selected={on} aria-pressed={on} onSelect={fn}>{icon}{text}</Button>;
 const mounts=[word("막대","Post"),word("부착하기","Attach"),word("램프","Lamp"),word("태양광","Solar")];
 const primary=panels.find(p=>p.id===(display&255));
 const extra=canAttach?panels.find(p=>p.id===((display>>8)&255)):undefined;
 const detected=liveSpeed>0?String(liveSpeed):"";
 const autoView=!waiting&&auto;
 const speed=autoView?detected||"–":primary&&family(primary.name)==="speed"?primary.name.match(/\d+$/)?.[0]:undefined;
 const matches=available.filter(p=>(family(p.name)==="aux")===aux);
 const suggestion=advice.map(n=>matches.find(p=>p.name===(led?illuminated(n):n)||p.name===n)).filter((p):p is Panel=>!!p).slice(0,6);
 const history=recent.map(id=>matches.find(p=>p.id===id)).filter((p):p is Panel=>!!p);
 const quick=aux?"recent":shortcuts||(suggestion.length||!history.length?"suggested":"recent");
 const quickItems=quick==="suggested"?suggestion:history;
 function pickQuick(next:"suggested"|"recent"){
  setShortcuts(next);
  if(fav.only)fav.toggle("");
 }
 const useLed=aux?extraLed:led;
 function lighting(next:boolean){
  if(aux){
   setPendingExtraLed(next);
   if(auxiliary)select(mount,panel,auxiliary,led,next);
  }else if(auto)select(mount,next?251:250,auxiliary);
  else if(current&&family(current.name)==="speed")changeSpeed(false,next);
  else select(mount,panel,auxiliary,next);
 }
 function canLight(next:boolean){
  const suffix=large?"Size900":"";
  const item=aux?extra:current;
  if(!item)return panels.some(p=>(family(p.name)==="aux")===aux&&Object.prototype.hasOwnProperty.call(icons,(next?illuminated(p.name):p.name)+suffix));
  const key=next?illuminated(item.name):item.name.replace("CSKRLEDSpeed","CSKRSpeedLimitPanel");
  return Object.prototype.hasOwnProperty.call(icons,key+suffix);
 }
 function changeSpeed(follow:boolean,asLed:boolean){
  if(follow){select(mount,asLed?251:250,auxiliary);return;}
  const prefix=asLed?"CSKRLEDSpeed":"CSKRSpeedLimitPanel";
  const number=current?.name.match(/\d+$/)?.[0];
  const speedChoices=panels.filter(p=>family(p.name)==="speed"&&Object.prototype.hasOwnProperty.call(icons,p.name+(large?"Size900":"")));
  const item=speedChoices.find(p=>p.name===prefix+(auto?detected:number))||speedChoices.find(p=>p.name.startsWith(prefix));
  if(item)select(mount,item.id,auxiliary);
 }
 function cards(items:Panel[],mini=false){
  const compact=mini&&items.length>3&&items.every(p=>!!icons[keyFor(p)]);
  function card(p:Panel){
   const name=label(p),selected=(aux?auxiliary:panel)===p.id;
   const order=multi&&!aux?slots.map((s,i)=>s.id===p.id&&s.lit===led?i+1:0).filter(Boolean).join("·"):"";
   return <FavoriteItem key={p.id} fav={fav} id={variant(p)} label={name}>
    <Tooltip tooltip={name}><Button aria-label={name} selected={selected} aria-pressed={selected}
     className={styles.plateCard} onSelect={()=>choose(p)}>
     {icons[keyFor(p)]&&<img className={styles.plateImage} src={icons[keyFor(p)]} alt=""/>}
     {order&&<span className={styles.stackBadge}>{order}</span>}
     {!compact&&<span className={styles.plateCaption}><span className={styles.plateLabel}>{measured(name.replace(/^LED\s+/,""))}</span></span>}
    </Button></Tooltip>
   </FavoriteItem>;
  }
  return <AssetGrid items={items} compact={compact} render={card} source={mini?"quick":"catalog"}/>;
 }
 const categories=[["all",word("전체","All")],["warning",word("주의","Warning")],["regulatory",word("규제","Regulatory")],["directive",word("지시","Directive")],["speed",word("속도","Speed")]];
 const term=query.trim().toLowerCase();
 const shown=matches.filter(p=>fav.accept(variant(p))&&(aux||filter==="all"||family(p.name)===filter)&&(label(p)+" "+p.label+" "+p.name).toLowerCase().includes(term));
 const slots:SlotView[]=[first,second,third].filter(Boolean).map(raw=>{
  const id=raw&255,lit=!!(raw&faceFlag)||id===251||!!panels.find(p=>p.id===id)?.name.startsWith("CSKRLED");
  const primary=panels.find(p=>p.id===id);
  const sub=panels.find(p=>p.id===((raw>>8)&255));
  const large=!!(raw&largeFlag),suffix=large?"Size900":"";
  const key=primary?(lit?illuminated(primary.name):primary.name):(lit?"CSKRLEDSpeed":"CSKRSpeedLimitPanel")+detected;
  const name=primary?translate("Assets.NAME["+key+"]",ko?primary.label:key):word("최고속도","Speed limit");
  return {id,lit,name:name||key,icon:icons[key+suffix],large,speed:detected,
   extra:sub?icons[((raw&extraFlag)?illuminated(sub.name):sub.name)+suffix]:undefined};
 });
 function resetPicker(){
  setPendingExtraLed(false);setQuery("");setFilter("all");setAux(false);setShortcuts(null);
 }
 React.useEffect(resetPicker,[locked]);
 function command(n:number){
  trigger(group,"modularAction",n);
  if(n<=5)resetPicker();
 }
 function mode(next:number){
  if(editing&&next===2)return;
  if(editing)trigger(group,"modularReplace",false);
  const newMount=next===1?1:multi&&lastPost.current===3?0:lastPost.current;
  if(!editing&&newMount!==mount)select(newMount,panel,auxiliary);
  if(editing&&next===1)trigger(group,"modularAction",8);
  if(!editing)trigger(group,"modularReplace",next===2);
  resetPicker();
 }
 function move(step:number){
  const angle=mount===2?((step>0)!==!!mirrored?90:-90):step>0?0:180;
  const name=mount===2?(angle===90?word("오른쪽으로","Move right"):word("왼쪽으로","Move left")):
   step>0?word("위로","Move up"):word("아래로","Move down");
  return <Button aria-label={name} disabled={focus+step<0||focus+step>=slots.length} onSelect={()=>command(step>0?5:4)}>
   <svg viewBox="0 0 20 20" aria-hidden="true"><path d="M4 13L10 7L16 13" transform={"rotate("+angle+" 10 10)"} fill="none" stroke="currentColor" strokeWidth="2.5" strokeLinecap="round" strokeLinejoin="round"/></svg>
  </Button>;
 }
 const failure=error==="host"?word("부착할 기둥이나 벽면을 선택하세요.","Select a pole or wall."):
  error==="space"?word("기둥에 자리가 부족해요. 높이를 바꾸거나 표지 수를 줄이세요.","Not enough space. Change the height or remove a sign."):
  error==="limit"?word("표지를 3개까지 달 수 있어요. 하나를 빼고 추가하세요.","Remove a sign before adding another."):
  error==="changed"?word("설치물이 바뀌었어요. 다시 선택하세요.","The sign changed. Select it again."):
  error==="speed"?word("해당 제한속도 표지가 없어요. 표지를 직접 선택하세요.","No matching speed panel. Select a sign."):
  word("선택한 부품을 찾을 수 없어요.","A selected component is unavailable.");
 return <div ref={fav.list} className={styles.modularPanel} onMouseDownCapture={capture} onClickCapture={capture} onKeyDownCapture={()=>{modifier.current=0;}}>
  <div className={styles.signModes} role="tablist" aria-label={word("설치 방식","Placement")} onKeyDown={navigateTabs}>
   {[word("설치","Place"),mounts[1],word("편집","Edit")].map((name,i)=>
    <Tab key={i} selected={i===(editing?2:attaching?1:0)} onSelect={()=>mode(i)}>{name}</Tab>)}
  </div>
  {error&&<div className={styles.signNotice} role="status">{failure}</div>}
  {waiting?<div className={styles.signSummary}><MountShape mount={0}/><strong>{word("편집할 표지 선택","Select an installed sign")}</strong></div>:<>
  <div className={styles.stackBox}>
   <div className={styles.signSummary}>
    {multi?<StackPreview attaching={attaching} slots={slots} focus={focus} lamp={mount===2} mirror={!!mirrored} choose={command}/>:
     <Assembly mount={mount} large={large} icon={primary&&icons[keyFor(primary)]} extra={extra&&icons[keyFor(extra)]} speed={speed} led={faceLed}/>}
    <div><strong>{autoView?<><span>{(faceLed?"LED ":"")+word("최고속도","Speed limit")}</span>{detected&&<ValueUnit value={detected} unit="km/h"/>}</>:primary?measured(label(primary)):null}</strong>
     <div className={styles.mountInfo}><span>{mounts[mount]+" ·"}</span><ValueUnit value={large?900:600} unit="mm"/></div>
     {extra&&<div className={styles.extraName}>{measured(label(extra))}</div>}
     {multi&&<div className={styles.stackOrder}><span>{focus+1} / {slots.length}</span>
      {move(mount===2&& !mirrored?-1:1)}{move(mount===2&& !mirrored?1:-1)}
      <Button aria-label={word("선택 표지 삭제","Remove selected sign")} onSelect={()=>command(3)}>
       <svg viewBox="0 0 20 20" aria-hidden="true"><path d="M4 4L16 16M16 4L4 16" stroke="#ffc4a8" strokeWidth="2.3" strokeLinecap="round"/></svg>
      </Button>
     </div>}
    </div>
   </div>
   {multi&&<div className={styles.stackList}>{slots.map((s,i)=>
    <Button key={i} aria-pressed={i===focus} selected={i===focus} aria-label={(i+1)+" · "+s.name} onSelect={()=>command(i)}>
     <span>{i+1}</span><SlotImage slot={s}/><span>{s.large?900:600}</span>
    </Button>)}</div>}
  </div>
  {locked===1&&<div className={styles.stackCommit}>
   <Button aria-label={word("취소","Cancel")} onSelect={()=>command(7)}>{word("취소","Cancel")}<span>Esc</span></Button>
   <Button aria-label={word("적용","Apply")} onSelect={()=>command(6)}>{word("적용","Apply")}<span>Enter</span></Button>
  </div>}
  {low>0&&<div className={styles.signNotice}>{word("표지 하단 높이","Bottom clearance")} <ValueUnit value={(low/1000).toFixed(2)} unit="m"/></div>}
  <div className={styles.hardware}>
   {!attaching&&<div className={styles.signMounts}>{[0,2,3].map(i=>action(mounts[i],mount===i,()=>select(i,panel,auxiliary),<MountShape mount={i}/>,multi&&i===3))}</div>}
   <div className={styles.panelSize} role="group" aria-label={word("표지 크기 (밀리미터)","Sign size (millimetres)")}>
    {[0,600,900].map((mm,i)=><Button key={mm} aria-pressed={sizeMode===mm} selected={sizeMode===mm}
     disabled={i>0&&!catalog[i-1].length} onSelect={()=>trigger(group,"modularSetSize",mm)}>
     {mm===0?word("자동","Auto"):String(mm)}
    </Button>)}
   </div>
  </div>
   <div className={styles.modularRow} role="tablist" onKeyDown={navigateTabs} aria-label={word("표지 종류","Panel type")}>
    {[word("표지판","Sign"),word("보조표지","Supplement")].map((n,i)=><Tab key={i}
     selected={aux===!!i} disabled={i===1&&!canAttach} onSelect={()=>{setAux(!!i);setQuery("");}}>{n}</Tab>)}
   </div>
   <div className={styles.signSpeed}>
    {aux?<span>{action(word("없음","None"),!auxiliary,()=>select(mount,panel,0))}</span>:
     (auto||family(current?.name||"CSKRWarning")==="speed"||filter==="speed")?<><span>{word("도로 속도 따르기","Follow road speed")}</span>
      <Button className={styles.speedSwitch} role="switch" aria-label={word("도로 속도 따르기","Follow road speed")}
       aria-checked={auto} selected={auto} onSelect={()=>changeSpeed(!auto,led)}><span aria-hidden="true"/></Button></>:<span/>}
    {action(word("일반","Standard"),!useLed,()=>lighting(false),undefined,!canLight(false))}
    {action("LED",useLed,()=>lighting(true),undefined,!canLight(true))}
   </div>
   <div className={styles.favoriteSearch}><SearchField value={query} label={word("표지 검색","Search signs")} clearLabel={word("검색 지우기","Clear search")} onChange={setQuery}/></div>
   {!aux&&mount!==3&&<div className={styles.stackKeys}>
    <span>Shift</span>{word("+ 클릭 추가","+ Click to add")}<span>Ctrl</span>{word("+ 클릭 선택·해제","+ Click to toggle")}
   </div>}
   <div className={styles.quickBar}>
    {!term&&<>
     {!aux&&<Button disabled={!suggestion.length&&!fav.only} selected={!fav.only&&quick==="suggested"} aria-pressed={!fav.only&&quick==="suggested"}
      onSelect={()=>pickQuick("suggested")}>{word("추천","Suggested")}</Button>}
     <Button disabled={!history.length&&!fav.only} selected={!fav.only&&quick==="recent"} aria-pressed={!fav.only&&quick==="recent"}
      onSelect={()=>pickQuick("recent")}>{word("최근 선택","Recent")}</Button>
    </>}
    <FavoriteTab fav={fav}/>
    {!aux&&!term&&<Button className={styles.advicePin} selected={pinned} aria-pressed={pinned}
     aria-label={pinned?word("추천 고정 해제","Unpin suggestions"):word("추천 고정","Pin suggestions")}
     disabled={!pinned&&!suggestion.length} onSelect={()=>{
      if(!pinned)pickQuick("suggested");
      trigger(group,"modularPin",!pinned);
     }}>
     <svg viewBox="0 0 24 24" aria-hidden="true">
      <g transform={pinned?undefined:"rotate(38 12 12)"}>
       <path d="M7 3.5h10l-1.6 2v5l3.2 3.2v1.4H5.4v-1.4l3.2-3.2v-5Z"
        stroke="currentColor" strokeWidth="1.8" strokeLinejoin="round" fill={pinned?"currentColor":"none"}/>
       <path d="M12 15.1v6" stroke="currentColor" strokeWidth="2" strokeLinecap="round"/>
      </g>
     </svg>
    </Button>}
   </div>
   {!fav.only&&!term&&quickItems.length>0&&cards(quickItems,true)}
   {!aux&&<div className={styles.signFilters}>{categories.map(([key,n])=>action(n,key===filter,()=>setFilter(key)))}</div>}
   {cards(shown)}
   {!shown.length&&<div className={styles.hint}>{translate("RSIK.UI.NoResults",word("검색 결과 없음","No results"))}</div>}
  </>}
 </div>;
}
