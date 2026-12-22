using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  readonly Dictionary<long,HashSet<Entity>> fillGroupMembers=new Dictionary<long,HashSet<Entity>>();
  // Most owners belong to a single fill. Keep that ID inline.
  struct OwnerGroups {
   internal long First;
   internal List<long> Extra;
   internal void Add(long id){
    if(First==0){First=id;return;}
    if(Extra==null)Extra=new List<long>(2);
    Extra.Add(id);
   }
   internal bool Overlaps(HashSet<long> ids){
    if(ids.Contains(First))return true;
    if(Extra!=null)foreach(var id in Extra)if(ids.Contains(id))return true;
    return false;
   }
  }
  readonly Dictionary<Entity,OwnerGroups> ownerFillGroups=new Dictionary<Entity,OwnerGroups>();
  bool fillGroupIndexReady;

  void ResetFillGroupIndex(){
   shoulderRuns.Clear();
   fillGroupMembers.Clear();
   ownerFillGroups.Clear();
   fillGroupIndexReady=false;
  }

  void ForgetFillOwner(Entity owner){
   if(!ownerFillGroups.TryGetValue(owner,out var groups))return;
   UnlinkFill(owner,groups.First);
   if(groups.Extra!=null)foreach(var id in groups.Extra)UnlinkFill(owner,id);
   ownerFillGroups.Remove(owner);
  }
  void UnlinkFill(Entity owner,long group){
   DropShoulderRun(group);
   var members=fillGroupMembers[group];
   members.Remove(owner);
   if(members.Count==0)fillGroupMembers.Remove(group);
  }

  bool IsLiveFillOwner(Entity owner)=>Live(owner)&&EntityManager.HasBuffer<DrawnLineChoice>(owner)&&
   !EntityManager.HasComponent<Unity.Entities.Disabled>(owner)&&!EntityManager.HasComponent<Unity.Entities.Prefab>(owner);

  void RefreshFillOwner(Entity owner){
   if(!IsLiveFillOwner(owner)){ForgetFillOwner(owner);return;}
   var buffer=EntityManager.GetBuffer<DrawnLineChoice>(owner,true);
   if(buffer.Length==1){RefreshSingleFill(owner,buffer[0].FillGroup);return;}
   ForgetFillOwner(owner);
   OwnerGroups groups=default;
   foreach(var choice in buffer)LinkFill(owner,choice.FillGroup,ref groups);
   if(groups.First!=0)ownerFillGroups.Add(owner,groups);
  }
  void LinkFill(Entity owner,long group,ref OwnerGroups groups){
   if(group==0)return;
   if(!fillGroupMembers.TryGetValue(group,out var members)){
    members=new HashSet<Entity>();fillGroupMembers.Add(group,members);
   }
   if(members.Add(owner))groups.Add(group);
  }
  void RefreshSingleFill(Entity owner,long group){
   if(ownerFillGroups.TryGetValue(owner,out var old)){
    if(old.Extra==null&&old.First==group)return;
    ForgetFillOwner(owner);
   }
   if(group==0)return;
   OwnerGroups groups=default;LinkFill(owner,group,ref groups);
   ownerFillGroups.Add(owner,groups);
  }
  // StoreMapped has already copied this single line. Do not fetch its ECS buffer again.
  void RefreshMappedFill(Entity owner,List<DrawnLineChoice> lines){
   if(lines==null||lines.Count==0){ForgetFillOwner(owner);return;}
   if(lines.Count!=1){RefreshFillOwner(owner);return;}
   if(!Live(owner)||EntityManager.HasComponent<Unity.Entities.Disabled>(owner)||
      EntityManager.HasComponent<Unity.Entities.Prefab>(owner)){ForgetFillOwner(owner);return;}
   RefreshSingleFill(owner,lines[0].FillGroup);
  }

  // The normal load pass already visits these buffers. If deletion beats that pass,
  // finish the index from the live world before using it for the first time.
  void EnsureFillGroupIndex(){
   if(fillGroupIndexReady)return;
   ResetFillGroupIndex();
   using(var query=EntityManager.CreateEntityQuery(new EntityQueryDesc{
    All=new[]{ComponentType.ReadOnly<DrawnLineChoice>()},
    None=new[]{ComponentType.ReadOnly<Game.Common.Deleted>(),ComponentType.ReadOnly<Game.Tools.Temp>()}}))
   using(var owners=query.ToEntityArray(Allocator.Temp))foreach(var owner in owners)RefreshFillOwner(owner);
   fillGroupIndexReady=true;
  }

  List<Entity> OrderedFillOwners(HashSet<long> groups){
   EnsureFillGroupIndex();
   var owners=new List<Entity>();
   var seen=groups.Count>1?new HashSet<Entity>():null;
   foreach(var group in groups){
    if(!fillGroupMembers.TryGetValue(group,out var members))continue;
    foreach(var owner in members)if((seen==null||seen.Add(owner))&&IsLiveFillOwner(owner))owners.Add(owner);
   }
   if(owners.Count<2)return owners;

   // Fill tracing uses encounter order to resolve ties. Reproduce the original
   // query's chunk order and within-chunk slot without reading other owners.
   var slots=new Dictionary<Entity,EntityStorageInfo>(owners.Count);
   var ranks=new Dictionary<ArchetypeChunk,int>();
   foreach(var owner in owners){
    var slot=EntityManager.GetStorageInfo(owner);
    slots.Add(owner,slot);ranks[slot.Chunk]=0;
   }
   if(ranks.Count>1){
    int remaining=ranks.Count;
    using(var query=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<DrawnLineChoice>()))
    using(var chunks=query.ToArchetypeChunkArray(Allocator.Temp)){
     for(int i=0;i<chunks.Length&&remaining>0;i++)if(ranks.ContainsKey(chunks[i])){ranks[chunks[i]]=i;remaining--;}
    }
   }
   owners.Sort((left,right)=>{
    var a=slots[left];var b=slots[right];
    return a.Chunk==b.Chunk?a.IndexInChunk.CompareTo(b.IndexInChunk):ranks[a.Chunk].CompareTo(ranks[b.Chunk]);
   });
   return owners;
  }

  void CollectDeletedFillGroups(Entity owner,HashSet<long> groups){
   if(ownerFillGroups.TryGetValue(owner,out var known)){groups.Add(known.First);if(known.Extra!=null)groups.UnionWith(known.Extra);}
   CollectFillGroups(owner,groups);
   ForgetFillOwner(owner);
  }

  void RemoveDrawnChoices(Entity owner){
   DirtyRelatedFills(owner);
   EntityManager.RemoveComponent<DrawnLineChoice>(owner);
   ForgetFillOwner(owner);
  }
 }
}
