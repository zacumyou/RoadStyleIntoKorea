using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  readonly Dictionary<long,HashSet<Entity>> fillGroupMembers=new Dictionary<long,HashSet<Entity>>();
  readonly Dictionary<Entity,List<long>> ownerFillGroups=new Dictionary<Entity,List<long>>();
  bool fillGroupIndexReady;

  void ResetFillGroupIndex(){
   fillGroupMembers.Clear();
   ownerFillGroups.Clear();
   fillGroupIndexReady=false;
  }

  void ForgetFillOwner(Entity owner){
   if(!ownerFillGroups.TryGetValue(owner,out var groups))return;
   foreach(var group in groups){
    var members=fillGroupMembers[group];
    members.Remove(owner);
    if(members.Count==0)fillGroupMembers.Remove(group);
   }
   ownerFillGroups.Remove(owner);
  }

  bool IsLiveFillOwner(Entity owner)=>Live(owner)&&EntityManager.HasBuffer<DrawnLineChoice>(owner)&&
   !EntityManager.HasComponent<Unity.Entities.Disabled>(owner)&&!EntityManager.HasComponent<Unity.Entities.Prefab>(owner);

  void RefreshFillOwner(Entity owner){
   ForgetFillOwner(owner);
   if(!IsLiveFillOwner(owner))return;
   List<long> groups=null;
   foreach(var choice in EntityManager.GetBuffer<DrawnLineChoice>(owner,true)){
    long group=choice.FillGroup;
    if(group==0)continue;
    if(!fillGroupMembers.TryGetValue(group,out var members)){
     members=new HashSet<Entity>();
     fillGroupMembers.Add(group,members);
    }
    if(!members.Add(owner))continue;
    if(groups==null){groups=new List<long>();ownerFillGroups.Add(owner,groups);}
    groups.Add(group);
   }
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
   if(ownerFillGroups.TryGetValue(owner,out var known))groups.UnionWith(known);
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
