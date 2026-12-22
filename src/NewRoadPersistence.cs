using Colossal.Serialization.Entities;
using Unity.Collections;
using Unity.Entities;
using System.Collections.Generic;

namespace RoadStyleIntoKorea {
 // Reader for 0.1.575 saves. Keep the component name and layout intact.
 public struct PendingRoadDefault:IComponentData,ISerializable {
  public int Format;
  public void Serialize<T>(T w) where T:IWriter {w.Write(Format);}
  public void Deserialize<T>(T r) where T:IReader {r.Read(out Format);}
 }
 public partial class StyleSystem:IDefaultSerializable {
  // One archetype match covers all built-in choices. The personal build
  // also checks its private component before entering this path.
  EntityQuery choiceOwners;
  void CreateChoiceQuery(){
   // This query is only a component presence test, including temporarily disabled owners.
   choiceOwners=GetEntityQuery(new EntityQueryDesc{Options=EntityQueryOptions.IncludeDisabledEntities|EntityQueryOptions.IncludePrefab,Any=new[]{
    ComponentType.ReadOnly<NodeSideRoadChoice>(),ComponentType.ReadOnly<RemovedPaintChoice>(),ComponentType.ReadOnly<CenterPathChoice>(),
    ComponentType.ReadOnly<DrawnLineChoice>(),ComponentType.ReadOnly<CenterChoice>(),ComponentType.ReadOnly<EdgeChoice>(),
    ComponentType.ReadOnly<CrosswalkChoice>(),ComponentType.ReadOnly<ApproachChoice>(),ComponentType.ReadOnly<UTurnChoice>(),
    ComponentType.ReadOnly<PavingChoice>(),ComponentType.ReadOnly<ManualDecalChoice>(),ComponentType.ReadOnly<CurbChoice>(),
    ComponentType.ReadOnly<GutterChoice>(),ComponentType.ReadOnly<SideRoadChoice>()
   }});
  }
  EntityQuery pendingRoadQuery;
  // Keep incoming references until the first road baseline. During normal
  // saves the same storage holds the validated snapshot for the writer.
  readonly List<Entity> pendingSnapshot=new List<Entity>();
  bool preparedPendingRoads;
  const int PendingVersion=1;
  void ReservePendingSnapshot(int count){
   if(count>pendingSnapshot.Capacity)pendingSnapshot.Capacity=System.Math.Max(count,pendingSnapshot.Capacity*2);
  }
  void ResetPendingRoadSave(){
   pendingSnapshot.Clear();editSnapshot.Clear();preparedPendingRoads=false;
  }
  public void SetDefaults(Context context){ResetPendingRoadSave();}
  public void Serialize<T>(T writer) where T:IWriter {
   writer.Write(editSnapshot.Any?2:PendingVersion);writer.Write(pendingSnapshot.Count);
   for(int i=0;i<pendingSnapshot.Count;i++)writer.Write(pendingSnapshot[i]);
   if(editSnapshot.Any)editSnapshot.Write(writer);
  }
  public void Deserialize<T>(T reader) where T:IReader {
   ResetPendingRoadSave();
   reader.Read(out int version);reader.Read(out int count);
   if((version!=PendingVersion&&version!=2)||count<0)throw new System.IO.InvalidDataException("Invalid pending road data");
   // Avoid a large up-front reservation from an untrusted count.
   ReservePendingSnapshot(System.Math.Min(count,16384));
   try{
    for(int i=0;i<count;i++){
     reader.Read(out Entity road);
     if(road!=Entity.Null)pendingSnapshot.Add(road);
    }
    if(version==2)editSnapshot.Read(reader);
   }catch{
    // Never admit a partially decoded set if the loader abandons this save.
    ResetPendingRoadSave();
    throw;
   }
  }
  void CreatePendingRoadQuery(){pendingRoadQuery=GetEntityQuery(ComponentType.ReadOnly<PendingRoadDefault>());}
  void SavePendingRoads(){
   // A save during loading must leave incoming, not-yet-consumed intent intact.
   if(!ready||!newRoadBaseline||cityLoading||loadRestorePending||S==null)return;
   pendingSnapshot.Clear();editSnapshot.Clear();preparedPendingRoads=true;
   if(S.Enabled&&!restoring&&!restoreRequested)CaptureEdits();
   if(!S.Enabled||!S.AutoStyleNewRoads||restoring||restoreRequested){
    if(autoActive)ClearAutoRoads();
    return;
   }
   if(autoDue.Count==0)return;
   ReservePendingSnapshot(autoDue.Count);
   foreach(var road in autoDue.Keys)
    if(StyleRoad(road)&&!HasRoadStyleChoice(road)&&!awaitingMap.ContainsKey(road))pendingSnapshot.Add(road);
  }
  void FinishPendingRoadSave(){
   // Do not erase an incoming snapshot on a save made during loading.
   if(preparedPendingRoads)ResetPendingRoadSave();
  }
  void LoadPendingRoads(float now){
   ResumeEdits();
   bool apply=S.Enabled&&S.AutoStyleNewRoads&&!restoring&&!restoreRequested;
   if(apply&&pendingSnapshot.Count!=0){
    ReserveAutoRoads(pendingSnapshot.Count);
    for(int i=0;i<pendingSnapshot.Count;i++)QueueAutoRoad(pendingSnapshot[i],now+.5f);
   }
   ResetPendingRoadSave();
   // Legacy saves may also contain per-road markers. QueueAutoRoad
   // deduplicates mixed data and rechecks edits before dispatch.
   if(pendingRoadQuery.IsEmptyIgnoreFilter)return;
   if(apply){
    using(var items=pendingRoadQuery.ToEntityArray(Allocator.Temp))
     foreach(var road in items)
      if(Live(road)&&EntityManager.GetComponentData<PendingRoadDefault>(road).Format==0)
       QueueAutoRoad(road,now+.5f);
   }
   EntityManager.RemoveComponent<PendingRoadDefault>(pendingRoadQuery);
  }
 }
}
