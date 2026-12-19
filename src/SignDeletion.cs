using System.Collections.Generic;
using Game.Common;
using Unity.Entities;

namespace RoadStyleIntoKorea {
 // Runtime-only linkage. An owner includes the ECS generation; a recycled index is not a match.
 struct SignPiece:IComponentData {
  internal Entity Owner;
  internal ulong StackKey;
  internal int Kind,Symbol,SlotCount;
  internal float T,Offset,SignAlong,SocketHeight;
  internal bool SameSign(SignPiece other)=>Kind==ManualDecalChoice.Modular&&other.Kind==Kind&&Owner==other.Owner&&Assembly.Equals(other.Assembly);
  // Reserved marker in the existing removal buffer. Use the mounting coordinates,
  // not the loose spatial tolerance for independent decals on a road.
  internal ulong RemovalKey {
   get {
    ulong key=((ulong)(uint)Symbol<<32)|Unity.Mathematics.math.asuint(SignAlong==0?0f:SignAlong);
    return StackKey==0?0xA500000000000000UL|key:0xA600000000000000UL|((key^unchecked(StackKey*1099511628211UL))&0x00ffffffffffffffUL);
   }
  }
  internal Unity.Mathematics.float3 Mount=>new Unity.Mathematics.float3(T,Offset,SocketHeight);
  internal (int,float,float,float,float,ulong) Assembly=>(Symbol,T,Offset,SignAlong,SocketHeight,StackKey);
 }
 public partial class StyleSystem {
  readonly Dictionary<Entity,SignPiece> signDeleteCandidates=new Dictionary<Entity,SignPiece>();
  sealed class ChevronDeletes {
   internal int Count;
   internal bool HasRun;
   internal readonly HashSet<float> Added=new HashSet<float>();
   internal readonly HashSet<int> Slots=new HashSet<int>();
   internal bool Complete=>Slots.Count==Count;
  }
  sealed class SignDeletes {
   internal readonly HashSet<(int,float,float,float,float,ulong)> Assemblies=new HashSet<(int,float,float,float,float,ulong)>();
   internal readonly Dictionary<float,ChevronDeletes> Chevrons=new Dictionary<float,ChevronDeletes>();
   internal readonly HashSet<Entity> Hits=new HashSet<Entity>();
  }
  void TagSignPiece(Entity e,Entity road,ManualDecalChoice choice,float? station=null,int slotCount=0){
   var tag=new SignPiece{Owner=road,Kind=choice.Kind,Symbol=choice.Symbol,T=station??choice.T,Offset=choice.Offset,SignAlong=choice.SignAlong,SocketHeight=choice.SocketHeight,StackKey=choice.StackKey,SlotCount=slotCount};
   if(EntityManager.HasComponent<SignPiece>(e))EntityManager.SetComponentData(e,tag);
   else EntityManager.AddComponentData(e,tag);
  }
  internal void CaptureSignDelete(Entity e){
   if(saving||!Live(e)||!EntityManager.HasComponent<SignPiece>(e)||!EntityManager.HasComponent<GeneratedPaint>(e))return;
   var tag=EntityManager.GetComponentData<SignPiece>(e);
   if(!IsRoad(tag.Owner)||!manualRecords.ContainsKey(tag.Owner))return;
   signDeleteCandidates[e]=tag;
  }
  internal void FinishSignDeletes(){
   if(signDeleteCandidates.Count==0)return;
   try{
    if(saving)return;
    var byOwner=new Dictionary<Entity,SignDeletes>();
    foreach(var pair in signDeleteCandidates){
     var item=pair.Value;var owner=item.Owner;
     if(!IsRoad(owner)||!EntityManager.HasBuffer<ManualDecalChoice>(owner))continue;
     if(EntityManager.Exists(pair.Key)&&!EntityManager.HasComponent<Deleted>(pair.Key))continue;
     if(!byOwner.TryGetValue(owner,out var set))byOwner[owner]=set=new SignDeletes();
     set.Hits.Add(pair.Key);
     if(item.Kind==ManualDecalChoice.Modular)set.Assemblies.Add(item.Assembly);
     else if(item.Kind==ManualDecalChoice.Chevron&&item.SlotCount>0){
      if(!set.Chevrons.TryGetValue(item.Offset,out var row))set.Chevrons[item.Offset]=row=new ChevronDeletes{Count=item.SlotCount};
      row.Added.Add(item.T);row.Slots.Add(ChevronPolicy.Slot(item.T,row.Count));
     }
    }
    if(byOwner.Count==0)return;
    BeginPaintRetirement();try{
     foreach(var pair in byOwner)CommitSignDeletes(pair.Key,pair.Value);
    }finally{EndPaintRetirement();}
   }finally{signDeleteCandidates.Clear();}
  }
  void CommitSignDeletes(Entity owner,SignDeletes set){
   if(!manualRecords.TryGetValue(owner,out var record))return;
   var choices=EntityManager.GetBuffer<ManualDecalChoice>(owner);
   if(set.Chevrons.Count>0)for(int i=0;i<choices.Length;i++){
    var c=choices[i];if(!set.Chevrons.TryGetValue(c.Offset,out var row))continue;
    if(c.Kind==ManualDecalChoice.Chevron)row.HasRun=true;
    if(c.Kind==ManualDecalChoice.ChevronGap){
     row.Added.Remove(c.T);row.Slots.Add(ChevronPolicy.Slot(c.T,row.Count));
    }
   }
   int n=0;
   for(int i=0;i<choices.Length;i++){
    var c=choices[i];if(c.Kind==ManualDecalChoice.Modular&&set.Assemblies.Contains(c.SignKey))continue;
    if((c.Kind==ManualDecalChoice.Chevron||c.Kind==ManualDecalChoice.ChevronGap)&&
       set.Chevrons.TryGetValue(c.Offset,out var row)&&row.HasRun&&row.Complete)continue;
    if(n!=i)choices[n]=c;n++;
   }
   if(n!=choices.Length)choices.ResizeUninitialized(n);
   if(record.Sockets!=null&&set.Assemblies.Count>0){
    ReleaseSockets(owner,record);
    record.Sockets.RemoveAll(a=>set.Assemblies.Contains(a.Choice.SignKey));
    if(record.Sockets.Count==0)record.Sockets=null;
    else IndexRetainedSockets(owner,record);
   }
   foreach(var pair in set.Chevrons){
    var row=pair.Value;if(!row.HasRun||row.Complete)continue;
    foreach(float station in row.Added)choices.Add(new ManualDecalChoice{Kind=ManualDecalChoice.ChevronGap,T=station,Offset=pair.Key,Width=1});
   }
   n=0;
   for(int i=0;i<record.Paint.Count;i++){
    var e=record.Paint[i];bool remove=set.Hits.Contains(e);
    if(!remove&&set.Assemblies.Count>0&&EntityManager.Exists(e)&&EntityManager.HasComponent<SignPiece>(e)){
     var p=EntityManager.GetComponentData<SignPiece>(e);
     remove=p.Owner==owner&&p.Kind==ManualDecalChoice.Modular&&set.Assemblies.Contains(p.Assembly);
    }
    if(remove){RetirePaint(e,owner);continue;}
    if(n!=i)record.Paint[n]=e;n++;
   }
   if(n<record.Paint.Count){record.Paint.RemoveRange(n,record.Paint.Count-n);record.RegistrationHint=-1;}
   TestTrace.Count("sign.bulldozedOwners");TestTrace.Count("sign.bulldozedAssemblies",set.Assemblies.Count);
  }
 }
}
