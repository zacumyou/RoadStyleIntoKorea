using System;
using System.Collections.Generic;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  internal int ModularTarget;
  // Process-local preference. The city only stores the resolved panel on each sign.
  internal static int ModularSizeMode {get;private set;}
  internal static void SetModularSize(int mm){
   if(mm==0||mm==600||mm==900)ModularSizeMode=mm;
  }
  static int SizeFlag(int automatic)=>ModularSizeMode==0?automatic:ModularSizeMode==900?ModularSignSpec.Large:0;
  static int RoadSize(SignRoad layout,bool reverse)=>layout.LaneCount(reverse)>=3?ModularSignSpec.Large:0;
  internal bool ModularReplaceMount;
  internal readonly ModularAdviceHold SignAdvice=new ModularAdviceHold();
  internal string ModularFailure="";
  Entity modularRoad;
  SignRoad modularLayout;
  SignSurface modularShape;
  int modularRevision;
  internal string ModularIcons(){
   var icons=new Dictionary<string,string>();var ps=World.GetExistingSystemManaged<PrefabSystem>();
   if(ps!=null)foreach(var names in new[]{ModularSignCatalog.Names,ModularSignCatalog.LargeNames,ModularSignCatalog.LedNames,ModularSignCatalog.LargeLedNames})foreach(var id in names){
    if(id.Length==0||icons.ContainsKey(id))continue;
    var e=assets.Get(id);if(e==Entity.Null||!ps.TryGetPrefab<PrefabBase>(e,out var prefab))continue;
    var ui=prefab.GetComponent<UIObject>();icons[id]=ui?.m_Icon??"";
   }
   return Newtonsoft.Json.JsonConvert.SerializeObject(icons);
  }
  // Snapshot only the four edge curves used by BuildSignRoad, the traffic axis and
  // the composition. Avoid boxed EdgeGeometry comparisons on every hover frame.
  bool SignRoadUnchanged(Entity road,SignSurface expected){
   if(!IsRoad(road)||!EntityManager.HasComponent<EdgeGeometry>(road)||!EntityManager.HasComponent<Curve>(road)||InvisibleStyleEdge(road))return false;
   return expected.Matches(this,road,EntityManager.GetComponentData<EdgeGeometry>(road));
  }
  readonly struct SignSurface {
   readonly EdgeGeometry shape;
   readonly Entity composition;
   readonly Colossal.Mathematics.Bezier4x3 axis;
   static Entity CompositionOf(StyleSystem s,Entity road)=>s.EntityManager.HasComponent<Composition>(road)?
    s.EntityManager.GetComponentData<Composition>(road).m_Edge:Entity.Null;
   internal SignSurface(StyleSystem s,Entity road,EdgeGeometry geometry){
    shape=geometry;composition=CompositionOf(s,road);axis=s.modularLayout.Axis.Curve;
   }
   internal bool Matches(StyleSystem s,Entity road,EdgeGeometry current)=>
    Geometry.ExactCurve(shape.m_Start.m_Left,current.m_Start.m_Left)&&Geometry.ExactCurve(shape.m_Start.m_Right,current.m_Start.m_Right)&&
    Geometry.ExactCurve(shape.m_End.m_Left,current.m_End.m_Left)&&Geometry.ExactCurve(shape.m_End.m_Right,current.m_End.m_Right)&&
    composition==CompositionOf(s,road)&&Geometry.ExactCurve(axis,s.CurveOf(road));
  }
  // Explicit inspection only. Never block unrelated road styles or city restoration.
  internal int MissingSignParts(out int total,List<string> examples=null){
   var names=new HashSet<string>(StringComparer.Ordinal);
   names.UnionWith(ModularSignCatalog.Names);names.UnionWith(ModularSignCatalog.LargeNames);
   names.UnionWith(ModularSignCatalog.LedNames);names.UnionWith(ModularSignCatalog.LargeLedNames);
   names.Remove("");
   SignPlan.AddMounts(names);
   for(int mount=0;mount<4;mount++)foreach(int size in new[]{0,ModularSignSpec.Large})
    SignParts(ModularSignSpec.Pack(mount,Array.IndexOf(ModularSignCatalog.Names,"CSKRSpeedLimitPanel50"),0)|size,
     2.05f,(name,offset)=>names.Add(name));
   names.UnionWith(PackInventory.ExtraSigns);
   foreach(var name in ChevronAssets)if(!string.IsNullOrEmpty(name))names.Add(name);
   total=names.Count;int missing=0;
   foreach(var name in names)if(!RoadSignReady(name)){missing++;if(examples!=null&&examples.Count<2)examples.Add(name);}
   return missing;
  }
  bool ModularTool(Entity road,float3 hit,Game.Rendering.OverlayRenderSystem.Buffer overlay,bool apply,bool reset,bool freeSign,SocketPick socket=default){
   if(EditingSign)return true;
   ModularTarget=0;
   if(!IsRoad(road)||!EntityManager.HasComponent<EdgeGeometry>(road)||!EntityManager.HasComponent<Curve>(road)||InvisibleStyleEdge(road))return false;
   var shape=EntityManager.GetComponentData<EdgeGeometry>(road);
   if(modularRoad!=road||modularRevision!=toolRevision||!modularShape.Matches(this,road,shape)){
    modularLayout=BuildSignRoad(road,shape);
    modularRoad=road;modularShape=new SignSurface(this,road,shape);modularRevision=toolRevision;
   }
   var modularCenter=modularLayout.Axis;
   if(modularLayout.Drives.Count==0)return false;
   bool attaching=ModularSignSpec.Mount(ModularSelection)==1;
   Entity host=Entity.Null;
   float3 pos=hit;
   if(attaching){
    host=SocketHost(road,hit,SocketReach,out pos);
    if(host==Entity.Null||socket.Host!=Entity.Null&&(host!=socket.Host||road!=socket.Road)){
     if(apply)ModularFailure="host";
     return false;
    }
    if(ModularFailure=="host")ModularFailure="";
   }
   // Keep streetlight attachments separate from freestanding supports.
   ManualDecalChoice old=default;
   bool custom=attaching&&freeSign&&socket.Host!=Entity.Null;
   float pointer=custom?socket.PointerHeight:1.8f;
   float desired=pointer;
   bool blocked=false;
   float socketHeight=1.8f;
   if(!attaching&&EntityManager.HasBuffer<ManualDecalChoice>(road)){
    float editDistance=freeSign&&!reset&&!ModularReplaceMount?.0225f:2.25f;
    foreach(var c in EntityManager.GetBuffer<ManualDecalChoice>(road,true)){
     if(c.Kind!=ManualDecalChoice.Modular||ModularSignSpec.Mount(c.Symbol)==1)continue;
     ManualPose(road,c,out var p,out _);
     float d=math.distancesq(p,hit);
     if(d>=editDistance)continue;
     editDistance=d;old=c;pos=p;
    }
   }
   if(!attaching&&old.Kind==0){
    if(ModularReplaceMount||reset)return false;
    if(!freeSign&&!modularLayout.Snap(hit,out pos))return false;
   }
   float t=modularCenter.Nearest(pos);
   var forward=Geometry.Tangent(modularCenter.Curve,t);
   float nearest=float.MaxValue;float3 traffic=forward;Entity lane=Entity.Null;
   foreach(var drive in modularLayout.Drives){
    if(!Live(drive.Entity)||!EntityManager.HasComponent<Game.Net.CarLane>(drive.Entity))continue;
    drive.Arc.Nearest(pos,out var p,out var facing);float d=math.distancesq(p,pos)+.01f*math.distancesq(p,hit);
    if(d<nearest){nearest=d;traffic=facing;lane=drive.Entity;}
   }
   if(lane==Entity.Null)return false;
   bool reverse=old.Kind!=0?old.Reverse:math.dot(traffic,forward)<0;
   automaticSize=RoadSize(modularLayout,reverse);
   if(attaching&&(reset||Draft.Count==1)){
    // Resolve size before testing the actual panel interval on the host.
    blocked=!SocketSlot(road,host,pos,pointer,desired,ModularSelection,reset,out old,out socketHeight);
    if(reset&&blocked)return false;
   }
   int speed=lane==Entity.Null?0:RoadSignPolicy.LaneKmh(EntityManager.GetComponentData<Game.Net.CarLane>(lane).m_DefaultSpeedLimit);
   if(speed<=0)speed=RoadKmh(road);
   if(SignAdvice.ShouldRefresh(road,reverse,speed,Environment.TickCount))
    SignAdvice.Publish(RecommendSigns(road,modularCenter,t,reverse,lane,speed));
   if(attaching&&!reset&&Draft.Count>1)
    return PlaceSockets(road,host,pos,reverse,desired,speed,overlay,apply);
   var choice=modularLayout.At(pos,reverse,ModularSelection);
   if(old.Kind!=0)choice=old;
   MirrorLamp=LampOffset(choice)<0;
   // An ordinary placement click must never silently discard the other panels.
   if(ModularReplaceMount||!reset&&old.SecondSign!=0){
    if(old.Kind==0||reset)return false;
    ManualPose(road,old,out var anchor,out var axis);
    DrawSignDraft(overlay,anchor,axis,old,false,SocketRadius);
    overlay.DrawCircle(Color.yellow,anchor+new float3(0,.12f,0),1.15f);
    if(apply){ModularReplaceMount=true;BeginSignEdit(road,old,speed);}
    return true;
   }
   bool validSpeed=reset||Assemble(ref choice,speed);
   if(attaching){
    if(reset)choice=old;
    choice.SocketHeight=socketHeight;
   }
   ModularTarget=old.Symbol;
   ManualPose(road,choice,out var ghostPosition,out var ghostForward);
   if(attaching)ghostPosition=pos;
   DrawSignDraft(overlay,ghostPosition,ghostForward,choice,blocked||!validSpeed,SocketFront(host));
   overlay.DrawCircle(blocked?Color.red:old.Kind!=0?Color.yellow:Color.cyan,ghostPosition+new float3(0,.12f,0),1.15f);
   if(blocked)return false;
   if(!apply&&!reset)return true;
   if(!reset){
    if(!validSpeed){ModularFailure="speed";return false;}
    if(old.Kind==ManualDecalChoice.Modular&&old.Symbol==choice.Symbol&&old.SecondSign==choice.SecondSign&&
       old.ThirdSign==choice.ThirdSign&&math.abs(old.SocketHeight-choice.SocketHeight)<.001f){ModularFailure="";return true;}
    if(!ReadyToInstall(choice)){ModularFailure="asset";return false;}
   }
   ModularFailure="";
   QueueSign(road,modularShape,old,choice,reset,attaching,host,pos,pointer,desired,socketHeight);
   return true;
  }
  void QueueSign(Entity road,SignSurface shape,ManualDecalChoice old,ManualDecalChoice choice,bool reset,
   bool attaching,Entity host,float3 pos,float pointer,float desired,float socketHeight){
   localStyleCommands.Enqueue(()=>{
    if(!SignRoadUnchanged(road,shape)||old.Kind!=0&&!EditCurrent(road,old,out _)){
     ModularFailure="changed";return;
    }
    if(!reset&&!ReadyToInstall(choice)){ModularFailure="asset";return;}
    if(attaching){
     if(SocketHost(road,pos,SocketMatch,out var baseNow)!=host||math.distancesq(pos,baseNow)>.0001f){
      ModularFailure="changed";return;
     }
     if(!SocketSlot(road,host,pos,pointer,desired,choice.Symbol,reset,out var current,out float checkedHeight)||
        !current.SignKey.Equals(old.SignKey)||math.abs(checkedHeight-socketHeight)>.001f){ModularFailure="changed";return;}
    }
    if(!EntityManager.HasBuffer<ManualDecalChoice>(road)){if(reset)return;EntityManager.AddBuffer<ManualDecalChoice>(road);}
    var list=EntityManager.GetBuffer<ManualDecalChoice>(road);
    if(attaching){
     if(old.Kind!=0)for(int i=list.Length-1;i>=0;i--){
      if(list[i].Kind==old.Kind&&list[i].SignKey.Equals(old.SignKey)){list.RemoveAt(i);break;}
     }
    }else{
     for(int i=list.Length-1;i>=0;i--)if(list[i].Kind==choice.Kind&&ModularSignSpec.Mount(list[i].Symbol)!=1&&
       math.abs(list[i].T-choice.T)<.0001f&&math.abs(list[i].Offset-choice.Offset)<.01f&&
       math.abs(list[i].SignAlong-choice.SignAlong)<.01f){
        if(old.Kind==0)return;
        if(list[i].SignKey.Equals(old.SignKey))list.RemoveAt(i);
       }
    }
    if(!reset)list.Add(choice);
    if(attaching)TestTrace.Event("SOCKET_APPLY",$"road={road} host={host} prefab={Prefab(host)} remove={reset} height={socketHeight} spec={choice.Symbol}");
    MarkUserWork(road);manualDirty.Add(road);targetedActive=true;
   });
  }
  // A batch occupies one continuous vertical interval. Persist ordinary sockets
  // so that each height can still be picked, changed and removed independently.
  struct SocketBatch {
   internal ManualDecalChoice First,Second,Third;
   internal int Count;
   internal float2 Span;
   internal ManualDecalChoice At(int i)=>i==0?First:i==1?Second:Third;
  }
  SocketBatch LayoutSockets(ManualDecalChoice anchor,float top,float desired,int speed,out bool fits,out bool valid){
   valid=true;
   var batch=new SocketBatch{Count=Draft.Count};
   float bottom=0,upper=0;
   for(int i=0;i<batch.Count;i++){
    var c=anchor;
    c.Symbol=PanelAt(i,speed,ref valid);
    var span=SocketSpan(c.Symbol,0);
    if(i==0)bottom=span.x;
    float offset=i==0?0:upper+SocketClearance-span.x;
    upper=offset+span.y;
    c.Direction.y=offset;
    if(i==0)batch.First=c;else if(i==1)batch.Second=c;else batch.Third=c;
   }
   float min=SocketClearance-bottom,max=top-upper;
   float h=math.clamp(desired,min,math.max(min,max));
   batch.First.SocketHeight=h;
   if(batch.Count>1)batch.Second.SocketHeight=h+batch.Second.Direction.y;
   if(batch.Count>2)batch.Third.SocketHeight=h+batch.Third.Direction.y;
   batch.Span=new float2(h+bottom,h+upper);
   fits=max>=min;
   return batch;
  }
  bool PlaceSockets(Entity road,Entity host,float3 pos,bool reverse,float desired,int speed,
    Game.Rendering.OverlayRenderSystem.Buffer overlay,bool apply){
   float top=SocketTop(host);
   var anchor=modularLayout.At(pos,reverse,ModularSelection);
   var batch=LayoutSockets(anchor,top,desired,speed,out bool fits,out bool valid);
   fits=fits&&SocketSpace(road,host,pos,top,batch.Span);
   ManualPose(road,batch.First,out _,out var travel);
   float radius=SocketFront(host);
   for(int i=0;i<batch.Count;i++)
    DrawSignDraft(overlay,pos,travel,batch.At(i),!fits||!valid,radius,i==0);
   overlay.DrawCircle(fits&&valid?Color.cyan:Color.red,pos+new float3(0,.12f,0),1.15f);
   if(!apply)return fits&&valid;
   if(!valid||!fits){ModularFailure=valid?"space":"speed";return false;}
   for(int i=0;i<batch.Count;i++)
    if(!ReadyToInstall(batch.At(i))){ModularFailure="asset";return false;}
   ModularFailure="";
   QueueSockets(road,host,pos,batch);
   return true;
  }
  void QueueSockets(Entity road,Entity host,float3 pos,SocketBatch batch){
   var expected=modularShape;
   localStyleCommands.Enqueue(()=>{
    if(!SignRoadUnchanged(road,expected)||SocketHost(road,pos,SocketMatch,out var current)!=host||
       math.distancesq(pos,current)>.0001f){ModularFailure="changed";return;}
    float top=SocketTop(host);
    if(batch.Span.y>top+.00001f||!SocketSpace(road,host,pos,top,batch.Span)){
     ModularFailure="space";return;
    }
    for(int i=0;i<batch.Count;i++)
     if(!ReadyToInstall(batch.At(i))){ModularFailure="asset";return;}
    if(!EntityManager.HasBuffer<ManualDecalChoice>(road))EntityManager.AddBuffer<ManualDecalChoice>(road);
    var list=EntityManager.GetBuffer<ManualDecalChoice>(road);
    for(int i=0;i<batch.Count;i++)list.Add(batch.At(i));
    TestTrace.Event("SOCKET_APPLY",$"road={road} host={host} prefab={Prefab(host)} signs={batch.Count} height={batch.First.SocketHeight}");
    MarkUserWork(road);manualDirty.Add(road);targetedActive=true;
   });
  }
  // Local X points across the sign, Y up, Z toward approaching traffic.
  // The imported lamp extends toward Unity +X. Only the pole turns on the opposite verge.
  static float LampOffset(ManualDecalChoice choice)=>(choice.Reverse?-choice.Offset:choice.Offset)>.01f?-2.05f:2.05f;
  static float PanelHeight(int mount,float socketHeight)=>mount==1?socketHeight:mount==2?4.9f:mount==3?2.22f:1.8f;
  static void SignParts(int spec,float lampOffset,Action<string,float3> part,float socketHeight=1.8f,float radius=SocketRadius){
   spec=ModularSignSpec.Normalize(spec);
   int mount=ModularSignSpec.Mount(spec),aux=(spec>>8)&255;
   float height=mount==3?ModularPanelSpacing.SolarFace(spec):PanelHeight(mount,socketHeight);
   var face=new float3(mount==2?lampOffset:0,height,mount==2?.079f:mount==1?radius+.045f:.064f);
   if(mount==1)part("CSKRSignMountSocket",new float3(0,height,radius));
   else part(mount==2?"CSKRSignMountLamp":"CSKRSignMountPost",float3.zero);
   if(mount==0||mount==3)part("CSKRSignMountRail",face);
   part(ModularSignSpec.Face(spec),face);
   if(mount==3){
    part("CSKRSignMountSolarPanel",new float3(0,2.516f,.03815f));
    part("CSKRSignMountSolarBox",new float3(0,ModularPanelSpacing.SolarBox(spec),.03815f));
    var diamond=new float3(0,ModularPanelSpacing.SolarDiamond(spec),.064f);
    part("CSKRSignMountRail",diamond);part(ModularSignSpec.IsLarge(spec)?"CSKRSolarDiamondPanelSize900":"CSKRSolarDiamondPanel",diamond);
   }
   if(aux>0){
    var pos=face-new float3(0,ModularPanelSpacing.Drop(spec),0);
    if(mount==1)part("CSKRSignMountSocket",new float3(0,pos.y,radius));
    else if(mount==2)part("CSKRSignMountRail",pos);
    part(ModularSignSpec.Supplement(spec),pos);
   }
  }
  readonly Entity[] assemblyPrefabs=new Entity[24];
  void PaintModular(Entity road,Record record,ManualDecalChoice choice){
   if(!ModularSignSpec.Valid(choice.Symbol)||(choice.Symbol&255)>=ModularSignCatalog.Names.Length)return;
   if(choice.Stacked){
    if(!choice.ValidStack())return;
    var plan=assemblies.Get(choice);
    // Resolve the whole set once before spawning anything. Never keep the
    // results as a readiness cache across calls.
    for(int i=0;i<plan.Length;i++){
     var prefab=assets.Get(plan.Parts[i].Name);
     if(prefab==Entity.Null||!EntityManager.HasComponent<ObjectData>(prefab))return;
     assemblyPrefabs[i]=prefab;
    }
    ManualPose(road,choice,out var p,out var travel);
    var q=ChevronPolicy.Orientation(travel,default,false);
    bool mirror=plan.Lamp&&LampOffset(choice)<0;
    int start=record.Paint.Count;
    for(int i=0;i<plan.Length;i++){
     var part=plan.Parts[i];var local=part.Offset;
     if(mirror)local.x=-local.x;
     var facing=mirror&&i==0?math.mul(q,quaternion.RotateY(math.PI)):q;
     PaintObject(road,record,assemblyPrefabs[i],new Game.Objects.Transform(p+math.rotate(q,local),facing));
     TagSignPiece(record.Paint[record.Paint.Count-1],road,choice);
    }
    FinishSignVisibility(road,record,start);return;
   }
   int extra=(choice.Symbol>>8)&255;
   if(!RoadSignReady(ModularSignSpec.Face(choice.Symbol))||extra!=0&&!RoadSignReady(ModularSignSpec.Supplement(choice.Symbol))||
      ModularSignSpec.Mount(choice.Symbol)==3&&!RoadSignReady(ModularSignSpec.IsLarge(choice.Symbol)?"CSKRSolarDiamondPanelSize900":"CSKRSolarDiamondPanel"))return;
   ManualPose(road,choice,out var position,out var forward);
   Entity socketOwner=Entity.Null;
   float renderHeight=choice.SocketHeight,radius=SocketRadius;
   if(ModularSignSpec.Mount(choice.Symbol)==1){
    var host=SocketHost(road,position,SocketMatch,out var actual);
    if(record.Sockets==null)record.Sockets=new List<SocketAnchor>();
    if(host!=Entity.Null){
     float top=SocketTop(host);
     if(top>0)renderHeight=FitSocketHeight(choice.Symbol,renderHeight,top);
    }
    var span=SocketSpan(choice.Symbol,renderHeight);
    foreach(var anchor in record.Sockets)
     if(host!=Entity.Null&&anchor.Host==host&&SocketOverlap(span,anchor.Span))return;
    record.Sockets.Add(new SocketAnchor{Choice=choice,Host=host,Position=actual,Span=span});
    if(host==Entity.Null||renderHeight<=0)return;
    position=actual;radius=SocketFront(host);
    // Game.Objects.OverrideSystem ignores collisions within one ownership tree.
    // Use the real edge/node (including TLIK displays), without changing its SubObject buffer.
    socketOwner=EntityManager.HasComponent<Game.Common.Owner>(host)?
     EntityManager.GetComponentData<Game.Common.Owner>(host).m_Owner:host;
    if(socketOwner==Entity.Null||!Live(socketOwner))socketOwner=host;
   }
   int first=record.Paint.Count;
   var rotation=ChevronPolicy.Orientation(forward,default,false);
   SignParts(choice.Symbol,LampOffset(choice),(name,offset)=>{
    var prefab=assets.Get(name);if(prefab!=Entity.Null&&EntityManager.HasComponent<ObjectData>(prefab)){
     var orientation=name=="CSKRSignMountLamp"&&LampOffset(choice)<0?math.mul(rotation,quaternion.RotateY(math.PI)):rotation;
     PaintObject(road,record,prefab,new Game.Objects.Transform(position+math.rotate(rotation,offset),orientation));
     var piece=record.Paint[record.Paint.Count-1];
     if(socketOwner!=Entity.Null)EntityManager.AddComponentData(piece,new Game.Common.Owner(socketOwner));
     TagSignPiece(piece,road,choice);
    }
   },renderHeight,radius);
   FinishSignVisibility(road,record,first);
   if(socketOwner!=Entity.Null&&record.Paint.Count>first)WatchSocket(road,record,record.Paint[first]);
  }
 }
}
