#if RSIK_DIAGNOSTICS
using System.Collections.Generic;
using Unity.Entities;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  // The latest click on each owner labels local activity, including deferred rebuilds.
  // Static pedestrian decals have no ECS Owner: remember their owning record before retirement.
  sealed class CrossingWatch {
   internal int Click;
   internal float Until;
  }
  readonly Dictionary<Entity,CrossingWatch> crossingWatches=new Dictionary<Entity,CrossingWatch>();
  readonly Dictionary<Entity,Entity> crossingPaintOwners=new Dictionary<Entity,Entity>();
  int nextCrossingClick;
  float nextCrossingPrune;
  void WatchCrossing(Entity road,Entity node,Entity selected,bool start,bool reset){
   if(!TestTrace.Active)return;
   var watch=new CrossingWatch{Click=++nextCrossingClick,Until=UnityEngine.Time.realtimeSinceStartup+30};
   var owners=WalkHeightScope(road);
   owners.UnionWith(WalkHeightScope(node));
   foreach(var neighbor in new List<Entity>(owners))
    if(IsRoad(neighbor))owners.UnionWith(DirectRefreshNeighbors(neighbor));
   foreach(var owner in owners){
    crossingWatches[owner]=watch;
    RememberCrossingPaint(owner,records);
    RememberCrossingPaint(owner,approachStopRecords);
    RememberCrossingPaint(owner,approachRecords);
    RememberCrossingPaint(owner,manualRecords);
    RememberCrossingPaint(owner,guideRecords);
   }
   TestTrace.CrossingLine($"click={watch.Click} action=select road={road} node={node} originalLane={selected} start={start} reset={reset}");
  }
  void RememberCrossingPaint(Entity owner,Dictionary<Entity,Record> map){
   if(map.TryGetValue(owner,out var record))
    foreach(var paint in record.Paint)crossingPaintOwners[paint]=owner;
  }
  void PruneCrossingWatches(){
   if(crossingWatches.Count==0)return;
   float now=UnityEngine.Time.realtimeSinceStartup;
   if(now<nextCrossingPrune)return;
   nextCrossingPrune=now+2;
   foreach(var owner in new List<Entity>(crossingWatches.Keys)){
    var watch=crossingWatches[owner];
    if(now<watch.Until)continue;
    if(OwnerWorkPending(owner)){watch.Until=now+2;continue;}
    crossingWatches.Remove(owner);
   }
   if(crossingWatches.Count==0)crossingPaintOwners.Clear();
   else foreach(var paint in new List<Entity>(crossingPaintOwners.Keys))
    if(!crossingWatches.ContainsKey(crossingPaintOwners[paint]))crossingPaintOwners.Remove(paint);
  }
  void TraceCrossingEntity(string action,Entity owner,Entity entity,Entity prefab){
   if(crossingWatches.Count==0||!TestTrace.Active)return;
   if(owner==Entity.Null&&!crossingPaintOwners.TryGetValue(entity,out owner)){
    if(!EntityManager.HasComponent<Game.Common.Owner>(entity))return;
    owner=EntityManager.GetComponentData<Game.Common.Owner>(entity).m_Owner;
   }
   if(!crossingWatches.TryGetValue(owner,out var watch))return;
   if(action=="deleted")crossingPaintOwners.Remove(entity);
   else if(action=="created")crossingPaintOwners[entity]=owner;
   if(prefab==Entity.Null)prefab=Prefab(entity);
   assets.Names.TryGetValue(prefab,out var name);
   TestTrace.CrossingLine($"click={watch.Click} action={action} owner={owner} entity={entity} prefab={prefab} name={name}");
  }
 }
}
#endif
