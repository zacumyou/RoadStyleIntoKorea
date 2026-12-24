using System;
using System.Collections.Generic;
using Game.Prefabs;
using Unity.Entities;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 string InspectRegisteredAssets(List<string> required){
  bool ko=StatusText.Korean;
  var lines=new List<string>();
  string Label(string korean,string english)=>ko?korean:english;
  string Reason(string name,bool lane){
   var e=assets.Get(name);
   if(e==Entity.Null)return Label("미등록","not registered");
   if(!Live(e))return Label("교체 중","replacing");
   if(lane?!EntityManager.HasComponent<NetLaneGeometryData>(e):!EntityManager.HasComponent<ObjectData>(e))
    return Label("유형 불일치","wrong type");
   return Label("재질 미준비","material unavailable");
  }
  string Count(string title,int total,int failed)=>title+"  "+(total-failed)+"/"+total;
  void Sample(List<string> errors){
   if(errors.Count>0)lines.Add(errors[0]+(errors.Count==1?"":ko?$" 외 {errors.Count-1}개":$" +{errors.Count-1}"));
  }
  lines.Add(Count(Label("복원 필수","Required for restore"),assets.RequiredCount,required.Count));
  if(required.Count>0){
   var n=required[0];required[0]+=" · "+Reason(n,n.EndsWith("NetLane",StringComparison.Ordinal)||n=="NA Car Stop Line");
   Sample(required);
  }
  int widths=0;
  var unavailable=new List<string>();var partial=new List<string>();
  for(int i=1;i<=PavingPolicy.StyleCount;i++){
   var names=PavingPolicy.BrushAssets(i);int count=0;string first=null;
   foreach(var name in names){
    if(BrickAtWidth(name)!=null){count++;widths++;}
    else if(first==null)first=name;
   }
   if(count==0)unavailable.Add(names[0]+" · "+Reason(names[0],true));
   else if(first!=null){partial.Add(first+" · "+Reason(first,true));}
  }
  lines.Add(Count(Label("보도블록","Paving"),PavingPolicy.StyleCount,unavailable.Count)+"  ·  "+
   Label("폭별 원본","Width variants")+"  "+widths+"/"+(PavingPolicy.StyleCount*PavingPolicy.Widths.Length));
  Sample(unavailable);
  if(partial.Count>0)lines.Add(Label("다른 폭으로 사용 가능","Other widths available")+" · "+partial[0]);
  var details=new List<string>();
  foreach(string name in new[]{SidewalkDetailAsset(9),SidewalkDetailAsset(10)}){
   if(BrickAtWidth(name)==null)details.Add(name+" · "+Reason(name,true));
  }
  lines.Add(Count(Label("점자블록·자전거도로","Tactile and bike lanes"),2,details.Count));
  Sample(details);
  int Inventory(string[] items,bool lane,out string first){
   int count=0;first=null;
   foreach(var name in items){
    var entity=assets.Get(name);
    if(Live(entity)&&(lane?EntityManager.HasComponent<NetLaneGeometryData>(entity):EntityManager.HasComponent<ObjectData>(entity)))continue;
    if(first==null)first=name+" · "+Reason(name,lane);
    count++;
   }
   return count;
  }
  int lanes=Inventory(PackInventory.RoadLanes,true,out var laneError);
  int decals=Inventory(PackInventory.Decals,false,out var decalError);
  lines.Add(Count(Label("도로 선·시설","Road lanes"),PackInventory.RoadLanes.Length,lanes)+"  ·  "+
   Count(Label("데칼","Decals"),PackInventory.Decals.Length,decals));
  if(laneError!=null)lines.Add(laneError);
  if(decalError!=null)lines.Add(decalError);
  var signs=new List<string>();int missing=MissingSignParts(out int total,signs);
  lines.Add(Count(Label("교통표지·갈매기표지","Signs and chevrons"),total,missing));
  if(signs.Count>0)lines.Add(signs[0]+" · "+Reason(signs[0],false));
  bool roadIssue=lanes+decals+unavailable.Count+details.Count>0;
  if(roadIssue||missing>0){
   var pack=new List<string>();
   if(roadIssue)pack.Add("163071");
   if(missing>0)pack.Add("172898");
   lines.Add(ko?"플레이셋에서 에셋 팩을 확인해 주세요. "+string.Join(" · ",pack):"Check these packs in your playset. "+string.Join(" · ",pack));
  }
  return string.Join("\n",lines);
 }
}}
