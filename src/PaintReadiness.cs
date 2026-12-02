using System.Collections.Generic;
using Game.Common;
using Game.Tools;
using Unity.Entities;

namespace RoadStyleIntoKorea {
 internal static class PaintReadiness {
  static bool Pending(EntityManager manager,Entity paint,bool liveOnly){
   // HasComponent returns false for destroyed entities and checks the entity version.
   return manager.HasComponent<Created>(paint)&&(!liveOnly||!manager.HasComponent<Deleted>(paint)&&!manager.HasComponent<Temp>(paint));
  }
  // A hint is only an index to try first. Recheck current membership and flags every time.
  internal static bool Pending(EntityManager manager,List<Entity> paint,ref int hint,bool liveOnly,out int probes){
   int previous=hint;probes=0;
   if((uint)previous<(uint)paint.Count){
    probes++;
    if(Pending(manager,paint[previous],liveOnly))return true;
   }
   for(int i=paint.Count-1;i>=0;i--){
    if(i==previous)continue;
    if(Pending(manager,paint[i],liveOnly)){
     probes+=paint.Count-i-(previous>i&&previous<paint.Count?1:0);
     hint=i;return true;
    }
   }
   hint=-1;probes=paint.Count;return false;
  }
 }
}
