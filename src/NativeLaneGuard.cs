using Game;
using Game.Tools;
using Game.Prefabs;
using Unity.Entities;
namespace RoadStyleIntoKorea {
 internal static class NativeLaneGuard {
  internal static NetLanePrefab Selected(ToolSystem tools)=>
   tools?.activeTool is NetToolSystem net ? net.GetPrefab() as NetLanePrefab : null;
 }
 public partial class StyleSystem {
  NetLanePrefab lastNativeLane;
  bool NativeLaneBusy(){
   var lane=NativeLaneGuard.Selected(World.GetExistingSystemManaged<ToolSystem>());
   if(!ReferenceEquals(lastNativeLane,lane)){
    lastNativeLane=lane;
    TestTrace.Event("NETLANE_TOOL","frame="+UnityEngine.Time.frameCount+" native="+(lane==null?"exit":lane.name)+" pending="+pending.Count+" topology="+topologyDirty.Count);
   }
   return lane!=null;
  }
 }
#if RSIK_DIAGNOSTICS
 // Observe native commits only. No changes to foreign Temp entities or barrier queues.
 public partial class NativeLaneTraceSystem:GameSystemBase {
  EntityQuery query;
  protected override void OnCreate(){
   base.OnCreate();
   query=GetEntityQuery(ComponentType.ReadOnly<Temp>(),ComponentType.ReadOnly<Game.Net.Edge>(),ComponentType.ReadOnly<Game.Tools.EditorContainer>());
   RequireForUpdate(query);
  }
  protected override void OnUpdate(){
   var lane=NativeLaneGuard.Selected(World.GetExistingSystemManaged<ToolSystem>());
   if(lane==null)return;
   using(var rows=query.ToEntityArray(Unity.Collections.Allocator.Temp)){
    var text=new System.Text.StringBuilder().Append("frame=").Append(UnityEngine.Time.frameCount).Append(" asset=").Append(lane.name).Append(" count=").Append(rows.Length);
    for(int i=0;i<rows.Length&&i<8;i++){
     var e=rows[i];var t=EntityManager.GetComponentData<Temp>(e);
     text.Append(" edge=").Append(e).Append(" original=").Append(t.m_Original).Append(" flags=").Append(t.m_Flags)
      .Append(" prefab=").Append(EntityManager.GetComponentData<Game.Tools.EditorContainer>(e).m_Prefab)
      .Append(" rsik=").Append(EntityManager.HasBuffer<ParallelLaneMember>(e));
    }
    TestTrace.Event("NETLANE_APPLY",text.ToString());
   }
  }
 }
#endif
}
