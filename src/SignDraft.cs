using System;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  struct PanelSlot {
   internal int Spec,Size;
   internal int Mode=>Size<0?ModularSizeMode:Size;
   internal int Resolve(int automatic)=>(Spec&~ModularSignSpec.Large)|
    (Mode==900?ModularSignSpec.Large:Mode==0?automatic:0);
  }
  sealed class SignDraft {
   internal readonly PanelSlot[] Slots=new PanelSlot[3];
   internal int Focus,Count=1;
   internal SignDraft(){Slots[0]=new PanelSlot{Spec=ModularSignSpec.AutoSpeed,Size=-1};}
   internal void Load(ManualDecalChoice c){
    Focus=0;Count=c.ThirdSign!=0?3:c.SecondSign!=0?2:1;
    for(int i=0;i<Count;i++){
     int spec=i==0?c.Symbol:i==1?c.SecondSign:c.ThirdSign;
     Slots[i]=new PanelSlot{Spec=spec,Size=ModularSignSpec.IsLarge(spec)?900:600};
    }
   }
   internal void Remove(int i){
    if(Count<=1)return;
    for(int j=i+1;j<Count;j++)Slots[j-1]=Slots[j];
    Count--;Focus=Math.Min(Count-1,Focus>i?Focus-1:Focus);
   }
  }
  readonly SignDraft placing=new SignDraft(),editingSign=new SignDraft();
  readonly SignPlan.Cache assemblies=new SignPlan.Cache();
  SignDraft Draft=>EditingSign?editingSign:placing;
  Entity signEditOwner;
  ManualDecalChoice originalSign;
  int automaticSize,editSpeed;
  internal bool EditingSign=>signEditOwner!=Entity.Null;
  internal bool ConfirmSignRequested,MirrorLamp;
  internal int CurrentSize=>Draft.Slots[Draft.Focus].Mode;
  internal int ModularSelection {
   get=>Draft.Slots[Draft.Focus].Resolve(automaticSize);
   set {
    var d=Draft;int mount=ModularSignSpec.Mount(value);
    if(d.Count>1&&mount==3||EditingSign&&mount==1)return;
    for(int i=0;i<d.Count;i++)
     d.Slots[i].Spec=ModularSignSpec.Normalize((d.Slots[i].Spec&~0x30000)|(value&0x30000));
    d.Slots[d.Focus].Spec=ModularSignSpec.Normalize(value&~ModularSignSpec.Large);
   }
  }
  internal void ResizeSign(int mm){
   if(mm!=0&&mm!=600&&mm!=900)return;
   var d=Draft;
   if(!EditingSign&&d.Count==1){SetModularSize(mm);d.Slots[0].Size=-1;}
   else d.Slots[d.Focus].Size=mm;
   ModularFailure="";
  }
  internal void PickPanel(int spec,int action){
   if(!ModularSignSpec.Valid(spec))return;
   ModularFailure="";
   int mount=ModularSignSpec.Mount(ModularSelection);
   if(action==0||mount==3){ModularSelection=spec;return;}
   var d=Draft;
   if(action==2){
    int mask=255|ModularSignSpec.LedFace;
    if(((d.Slots[d.Focus].Spec^spec)&mask)==0){d.Remove(d.Focus);return;}
    for(int i=d.Count-1;i>=0;i--){
     if(((d.Slots[i].Spec^spec)&mask)!=0)continue;
     d.Remove(i);return;
    }
   }
   if(d.Count==3){ModularFailure="limit";return;}
   // A new selection has its own automatic size and no borrowed supplement.
   d.Focus=d.Count++;
   d.Slots[d.Focus]=new PanelSlot{Spec=(mount<<16)|(spec&(255|ModularSignSpec.LedFace))};
  }
  internal void SignAction(int action){
   var d=Draft;ModularFailure="";
   if(action>=0&&action<d.Count)d.Focus=action;
   if(action==3)d.Remove(d.Focus);
   if(action==4||action==5){
    int next=d.Focus+(action==4?-1:1);if(next<0||next>=d.Count)return;
    var temp=d.Slots[next];d.Slots[next]=d.Slots[d.Focus];d.Slots[d.Focus]=temp;d.Focus=next;
   }
   if(action==6&&EditingSign)ConfirmSignRequested=true;
   if(action==7)EndSignEdit();
   if(action==8&&!EditingSign)ModularSelection=(ModularSelection&~0x30000)|(1<<16);
  }
  internal void SetSignEditMode(bool on){
   EndSignEdit();ModularReplaceMount=on&&ModularSignSpec.Mount(ModularSelection)!=1;
  }
  void EndSignEdit(){
   signEditOwner=Entity.Null;originalSign=default;ModularTarget=0;ConfirmSignRequested=false;ModularFailure="";
  }
  int pickedSlot;
  // Only inspect signs on the road under the cursor. Map a hit on a high face or
  // supplement back to its base before the ordinary placement distance test.
  internal float3 PickInstalledSign(Entity owner,Colossal.Mathematics.Line3.Segment ray,float3 hit){
   pickedSlot=0;
   if(!IsRoad(owner)||!EntityManager.HasBuffer<ManualDecalChoice>(owner))return hit;
   var delta=ray.b-ray.a;
   float length=math.length(delta);if(length<.001f)return hit;
   var dir=delta/length;float best=math.min(length,math.dot(hit-ray.a,dir)+.6f);
   float3 result=hit;
   foreach(var c in EntityManager.GetBuffer<ManualDecalChoice>(owner,true)){
    int mount=ModularSignSpec.Mount(c.Symbol);
    if(c.Kind!=ManualDecalChoice.Modular||mount==1)continue;
    ManualPose(owner,c,out var p,out var travel);
    var q=ChevronPolicy.Orientation(travel,default,false);
    var plan=c.Stacked?assemblies.Get(c):null;
    int count=plan==null?1:plan.Count;
    for(int j=0;j<count;j++){
     var g=plan==null?default:plan.Groups[j];
     double x=plan==null?(mount==2?LampOffset(c):0):g.X*.001*(LampOffset(c)<0?-1:1);
     double y=plan==null?(mount==3?ModularPanelSpacing.SolarFace(c.Symbol):PanelHeight(mount,c.SocketHeight)):g.Y*.001;
     double drop=plan==null?((c.Symbol&0xff00)==0?0:ModularPanelSpacing.Drop(c.Symbol)):g.Drop*.001;
     for(int k=0;k<(drop>0?2:1);k++){
      var center=p+math.rotate(q,new float3((float)x,(float)(y-k*drop),mount==2?.079f:.064f));
      float depth=math.dot(center-ray.a,dir);
      if(depth<=0||depth>=best)continue;
      var error=math.rotate(math.inverse(q),ray.a+dir*depth-center);
      var bounds=k==0?g.Face:g.Extra;
      if(plan==null?math.lengthsq(error)>.26f:
         math.abs(error.x)>bounds.Half*.001+.05||error.y>bounds.Top*.001+.05||error.y<-bounds.Bottom*.001-.05||math.abs(error.z)>.45f)continue;
      best=depth;result=p;pickedSlot=j;
     }
    }
   }
   return result;
  }
  void BeginSignEdit(Entity road,ManualDecalChoice old,int speed){
   editingSign.Load(old);editingSign.Focus=Math.Min(pickedSlot,editingSign.Count-1);pickedSlot=0;
   editSpeed=speed;originalSign=old;signEditOwner=road;
   ModularTarget=old.Symbol;ModularFailure="";
  }
  static readonly int[,] SpeedIds=BuildSpeedIds();
  static int[,] BuildSpeedIds(){
   var map=new int[2,256];
   var names=ModularSignCatalog.Names;
   for(int i=1;i<names.Length;i++){
    string name=names[i];
    bool led=name.StartsWith("CSKRLEDSpeed",StringComparison.Ordinal);
    if(!led&&!name.StartsWith("CSKRSpeedLimitPanel",StringComparison.Ordinal))continue;
    if(int.TryParse(name.Substring(led?"CSKRLEDSpeed".Length:"CSKRSpeedLimitPanel".Length),out int v)&&v>0&&v<256)map[led?1:0,v]=i;
   }
   return map;
  }
  int PanelAt(int index,int speed,ref bool valid){
   var d=Draft;if(index>=d.Count)return 0;
   int s=d.Slots[index].Resolve(automaticSize),id=s&255;
   if(id<250)return s;
   int type=id==251?1:0;
   int resolved=speed>0&&speed<256?SpeedIds[type,speed]:0;
   if(resolved==0){valid=false;resolved=SpeedIds[type,50];}
   return (s&~255)|resolved;
  }
  bool Assemble(ref ManualDecalChoice c,int speed){
   bool ok=true;
   c.Symbol=PanelAt(0,speed,ref ok);c.AutomaticSign=false;
   int mount=ModularSignSpec.Mount(c.Symbol);
   if(mount==0||mount==2)c.Direction=new float3(-13,PanelAt(1,speed,ref ok),PanelAt(2,speed,ref ok));
   else if(mount==3)c.Direction=default;
   return ok;
  }
  bool ReadyToInstall(ManualDecalChoice c){
   if(c.Stacked){
    var plan=assemblies.Get(c);
    for(int i=0;i<plan.Length;i++)if(!RoadSignReady(plan.Parts[i].Name))return false;
    return true;
   }
   bool ready=true;
   SignParts(c.Symbol,LampOffset(c),(name,offset)=>{if(!RoadSignReady(name))ready=false;},c.SocketHeight);
   return ready;
  }
  bool EditCurrent(Entity owner,ManualDecalChoice before,out int index){
   index=-1;
   if(!IsRoad(owner)||!EntityManager.HasBuffer<ManualDecalChoice>(owner))return false;
   var list=EntityManager.GetBuffer<ManualDecalChoice>(owner,true);
   for(int i=0;i<list.Length;i++){
    var c=list[i];
    if(c.Kind==ManualDecalChoice.Modular&&c.SignKey.Equals(before.SignKey)&&c.Height==before.Height&&
       c.Reverse==before.Reverse&&c.AutomaticSign==before.AutomaticSign){index=i;return true;}
   }
   return false;
  }
  internal void UpdateSignEdit(Game.Rendering.OverlayRenderSystem.Buffer overlay,bool confirm){
   if(!EditingSign)return;
   var road=signEditOwner;var before=originalSign;
   confirm|=ConfirmSignRequested;ConfirmSignRequested=false;
   if(!EditCurrent(road,before,out _)||!SignRoadUnchanged(road,modularShape)){
    EndSignEdit();ModularFailure="changed";return;
   }
   ManualPose(road,before,out var pos,out var forward);
   var c=before;bool valid=Assemble(ref c,editSpeed);
   DrawSignDraft(overlay,pos,forward,c,!valid,SocketRadius);
   if(!confirm)return;
   if(!valid){ModularFailure="speed";return;}
   // A no-op does not migrate a legacy assembly or take ownership of a bulk sign.
   if(before.Symbol==c.Symbol&&before.SecondSign==c.SecondSign&&before.ThirdSign==c.ThirdSign){EndSignEdit();return;}
   if(!ReadyToInstall(c)){ModularFailure="asset";return;}
   QueueSignEdit(road,modularShape,before,c);
   EndSignEdit();
  }
  void QueueSignEdit(Entity road,SignSurface expected,ManualDecalChoice before,ManualDecalChoice c){
   localStyleCommands.Enqueue(()=>{
    if(!SignRoadUnchanged(road,expected)||!EditCurrent(road,before,out int i)){ModularFailure="changed";return;}
    if(!ReadyToInstall(c)){ModularFailure="asset";return;}
    var list=EntityManager.GetBuffer<ManualDecalChoice>(road);
    list[i]=c;MarkUserWork(road);manualDirty.Add(road);targetedActive=true;
   });
  }
  // Preview only. Capacity is measured from the local support origin.
  internal int LowClearance(){
   if(ModularSignSpec.Mount(ModularSelection)!=2)return 0;
   var c=new ManualDecalChoice{Kind=ManualDecalChoice.Modular};
   if(!Assemble(ref c,SignAdvice.Speed))return 0;
   var mm=assemblies.Get(c).Clearance;
   return mm<4000?(int)Math.Round(mm):0;
  }
  internal (int,int,int,int,bool,bool) SignSnapshot(){
   var d=Draft;
   return (d.Focus,d.Slots[0].Resolve(automaticSize),d.Count>1?d.Slots[1].Resolve(automaticSize):0,
    d.Count>2?d.Slots[2].Resolve(automaticSize):0,MirrorLamp,EditingSign);
  }
 }
}
