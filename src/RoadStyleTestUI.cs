using System;
using System.Collections.Generic;
using System.Diagnostics;
using Colossal.UI.Binding;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Game.SceneFlow;
namespace RoadStyleIntoKorea {
 public partial class RoadMenuUI {
  string testDom="{}";readonly List<object> inputTimes=new List<object>();
  TriggerBinding<T> Tracked<T>(string group,string name,Action<T> handler)=>new TriggerBinding<T>(group,name,v=>TraceInput(name,()=>handler(v)));
  TriggerBinding<T,U> Tracked<T,U>(string group,string name,Action<T,U> handler)=>new TriggerBinding<T,U>(group,name,(v,w)=>TraceInput(name,()=>handler(v,w)));
  void TraceInput(string name,Action handler){
   var system=World.GetExistingSystemManaged<StyleSystem>();
   // Navigation stays usable during a background rebuild. Keep the write guard for fill and preset edits.
   if(system?.FillMenuLocked==true)return;
   if(system?.FillInputLocked==true&&(name.StartsWith("fill",StringComparison.Ordinal)||name=="lineFill"||name=="presetCommand"))return;
   MeasureHandler(name,()=>{if(system==null)handler();else system.RunMenuAction(handler);});
  }
  void MeasureHandler(string name,Action handler){var watch=Stopwatch.StartNew();try{handler();}finally{if(inputTimes.Count>=128)inputTimes.RemoveAt(0);inputTimes.Add(new{name,handlerMs=watch.Elapsed.TotalMilliseconds,utc=DateTime.UtcNow});}}
  public string TestUI(JObject a){
   string op=(string)a["op"]??"state";
   if(op=="state")return JsonConvert.SerializeObject(new{opened,selected=selected.value,dom=JToken.Parse(testDom),handlers=inputTimes});
   if(op=="menu"){TraceInput("command",()=>Command("menu"));return "{\"requested\":true}";}
   if(op!="probe"&&op!="click"&&op!="input")throw new ArgumentException("Unknown UI operation");
   int index=(int?)a["button"]??-1;
   int input=(int?)a["input"]??0;string value=(string)a["value"]??"";
   if(op=="input"&&(input<0||input>9||value.Length>100))throw new ArgumentException("Invalid input");
   if(op=="click"&&(index<0||index>=200))throw new ArgumentException("Invalid observed button");
   var view=GameManager.instance?.userInterface?.view?.View;if(view==null)throw new Exception("UI view unavailable");
   // Fixed DOM operations scoped to this mod, never arbitrary client JavaScript.
   string script=@"(function(){var root=document.querySelector('[data-rsik-menu]');var bs=Array.prototype.slice.call(document.querySelectorAll('[data-rsik-root] button,button[data-rsik-top]')).slice(0,200);var begin=performance.now();var clicked=-1;INDEX_ACTION
function report(){engine.trigger('RoadStyleIntoKorea.testDom',JSON.stringify({at:Date.now(),clicked:clicked,frameAckMs:performance.now()-begin,width:innerWidth,height:innerHeight,inputs:Array.prototype.slice.call(document.querySelectorAll('[data-rsik-root] input')).map(function(e,i){return {index:i,label:e.getAttribute('aria-label'),value:e.value};}),panel:root?{x:root.getBoundingClientRect().left,y:root.getBoundingClientRect().top,w:root.getBoundingClientRect().width,h:root.getBoundingClientRect().height}:null,buttons:bs.map(function(b,i){var r=b.getBoundingClientRect();return {index:i,text:b.getAttribute('aria-label')||b.textContent,x:r.left,y:r.top,w:r.width,h:r.height,disabled:b.disabled,tool:b.parentElement&&b.parentElement.getAttribute('data-rsik-tool')};})}));}requestAnimationFrame(function(){requestAnimationFrame(report);});}());";
   if(op=="input")script=script.Replace("INDEX_ACTION","var el=document.querySelectorAll('[data-rsik-root] input')["+input+"];if(el){var setter=Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set;setter.call(el,"+JsonConvert.SerializeObject(value)+");el.dispatchEvent(new Event('input',{bubbles:true}));el.dispatchEvent(new Event('change',{bubbles:true}));}");
   script=script.Replace("INDEX_ACTION",op=="click"?"var b=bs["+index+"];if(b){clicked="+index+";['mousedown','mouseup','click'].forEach(function(t){b.dispatchEvent(new MouseEvent(t,{bubbles:true,cancelable:true,button:0}));});}":"");
   view.ExecuteScript(script);return "{\"requested\":true}";
  }
 }
}
