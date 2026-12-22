using System.Collections.Generic;
using Game.Common;
using Game.Tools;
using Unity.Entities;
using UnityEngine;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 FillRegion fillContext;internal bool FillContextOpen=>fillContext!=null;
 internal string FillContextState="";float contextX,contextY;long highlightedFill;
 readonly List<Entity> fillHighlighted=new List<Entity>();
 int FillPalette(FillRegion region)=>DrawnLinePolicy.FillPaletteIndex(region.Edges[0].Decal,region.Edges[0].Style);
 void PublishFillContext(){FillContextState=fillContext==null?"":Newtonsoft.Json.JsonConvert.SerializeObject(new{x=contextX,y=contextY,color=FillPalette(fillContext)});}
 void OpenFillContext(FillRegion region,bool sound=true){fillContext=region;var mouse=UnityEngine.InputSystem.Mouse.current;var p=mouse==null?Vector2.zero:mouse.position.ReadValue();contextX=p.x/Mathf.Max(1,Screen.width);contextY=1-p.y/Mathf.Max(1,Screen.height);PublishFillContext();if(sound)PlayStyleSound(StyleSound.Select);}
 internal void CloseFillContext(){fillContext=null;PublishFillContext();HighlightFill(null);}
 internal void FillContextCommand(string command){
  if(command=="close"){CloseFillContext();PlayStyleSound(StyleSound.Cancel);return;}
  var region=fillContext;if(region==null||FillInputLocked||!FillRegionCurrent(region))return;
  if(command!="next"&&command!="previous"&&command!="delete")return;
  int decal=(FillPalette(region)+(command=="previous"?2:1))%3+1;fillCommandPending=true;
  EnqueueFillCommand(()=>{fillCommandPending=false;if(fillContext!=region||!FillRegionCurrent(region))return;
   if(command=="delete"){CloseFillContext();WriteFill(region,0,region.Edges[0].Spacing,region.Edges[0].Mirror,region.Edges[0].Angle,region.Edges[0].StrokeWidth);return;}
   var e=region.Edges[0];if(!PersistFill(region,e.Mode,e.Spacing,e.Mirror,e.Angle,e.StrokeWidth,out _,decal))return;
   HighlightFill(null);DirtyFillRegion(region);PublishFillContext();PlayStyleSound(StyleSound.Select);
  });
 }
 internal void ClearFillHover(){hoverFork=null;FillRayMiss=true;if(!FillContextOpen&&!FillEditing)HighlightFill(null);}
 void HighlightFill(FillRegion region){
  long group=region==null?0:region.Edges[0].Fill;
  if(group==highlightedFill){bool valid=group==0||fillHighlighted.Count>0;foreach(var entity in fillHighlighted)if(!Live(entity)){valid=false;break;}if(valid)return;}
  foreach(var e in fillHighlighted)if(EntityManager.Exists(e)){EntityManager.RemoveComponent<Highlighted>(e);if(Live(e)&&!EntityManager.HasComponent<BatchesUpdated>(e))EntityManager.AddComponent<BatchesUpdated>(e);}
  fillHighlighted.Clear();highlightedFill=group;if(group==0)return;
  void Mark(Entity e){if(!Live(e)||EntityManager.HasComponent<Highlighted>(e))return;EntityManager.AddComponent<Highlighted>(e);if(!EntityManager.HasComponent<BatchesUpdated>(e))EntityManager.AddComponent<BatchesUpdated>(e);fillHighlighted.Add(e);}
  foreach(var record in manualRecords.Values)foreach(var visual in record.Fills)if(visual.Group==group){foreach(var area in visual.Areas)Mark(area.Entity);foreach(var line in visual.Lines.Paint)Mark(line);}
 }
}}
