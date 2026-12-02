using Unity.Collections;
using Unity.Entities;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 void RemoveDrawnGroup(long group){
  using(var query=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<DrawnLineChoice>()))
  using(var owners=query.ToEntityArray(Allocator.Temp))foreach(var owner in owners){
   bool contains=false;foreach(var c in EntityManager.GetBuffer<DrawnLineChoice>(owner,true))if(c.Group==group){contains=true;break;}if(!contains)continue;
   DirtyRelatedFills(owner);var choices=EntityManager.GetBuffer<DrawnLineChoice>(owner);bool changed=false;
   for(int i=choices.Length-1;i>=0;i--)if(choices[i].Group==group){choices.RemoveAt(i);changed=true;}
   if(changed){RefreshFillOwner(owner);manualDirty.Add(owner);}
  }
 }
}}
