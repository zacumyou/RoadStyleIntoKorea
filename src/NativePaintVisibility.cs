using System;
using System.Linq;
using System.Reflection;
using Game.Net;
using Game.Tools;
using Unity.Entities;
namespace RoadStyleIntoKorea {
 // Runtime ownership only. Never serialize this exclusion into a city.
 internal struct StyleHidden : IComponentData {}
 internal sealed class NativePaintVisibility : IDisposable {
  readonly Game.GameSystemBase system;
  readonly FieldInfo field;
  readonly EntityQuery original, filtered;
  bool disposed;
  NativePaintVisibility(Game.GameSystemBase system,FieldInfo field,EntityQuery original,EntityQuery filtered){this.system=system;this.field=field;this.original=original;this.filtered=filtered;}
  internal static NativePaintVisibility InstallObjects(World world,EntityManager em){
   try{
    var system=world.GetOrCreateSystemManaged<Game.Objects.SubObjectHiddenSystem>();
    var field=typeof(Game.Objects.SubObjectHiddenSystem).GetField("m_HiddenQuery",BindingFlags.Instance|BindingFlags.NonPublic);
    if(field==null||field.FieldType!=typeof(EntityQuery))throw new InvalidOperationException("SubObjectHiddenSystem query unavailable");
    var original=(EntityQuery)field.GetValue(system);var d=original.GetEntityQueryDescs();
    bool Has(ComponentType[] types,ComponentType value)=>types.Any(t=>t.TypeIndex==value.TypeIndex);
    if(d.Length!=2||d[0].All.Length!=2||!Has(d[0].All,ComponentType.ReadOnly<Hidden>())||!Has(d[0].All,ComponentType.ReadOnly<Game.Objects.SubObject>())||d[0].Any.Length!=0||d[0].None.Length!=1||!Has(d[0].None,ComponentType.ReadOnly<Game.Common.Deleted>())||
       d[1].All.Length!=3||!Has(d[1].All,ComponentType.ReadOnly<Hidden>())||!Has(d[1].All,ComponentType.ReadOnly<Game.Objects.Object>())||!Has(d[1].All,ComponentType.ReadOnly<Game.Common.Owner>())||d[1].Any.Length!=0||d[1].None.Length!=4||
       !Has(d[1].None,ComponentType.ReadOnly<Game.Common.Deleted>())||!Has(d[1].None,ComponentType.ReadOnly<Game.Buildings.Building>())||!Has(d[1].None,ComponentType.ReadOnly<Game.Vehicles.Vehicle>())||!Has(d[1].None,ComponentType.ReadOnly<Game.Creatures.Creature>()))throw new InvalidOperationException("Unexpected object hidden query shape");
    // Keep hidden parents and their child propagation unchanged. ProtectHidden
    // only marks leaf objects; ordinary objects retain native reveal semantics.
    var leaf=d[1];d[1]=new EntityQueryDesc{All=leaf.All,Any=leaf.Any,None=leaf.None.Concat(new[]{ComponentType.ReadOnly<StyleHidden>()}).ToArray(),Options=leaf.Options};
    em.CompleteAllTrackedJobs();var filtered=em.CreateEntityQuery(d);
    try{field.SetValue(system,filtered);}catch{filtered.Dispose();throw;}
    TestTrace.Event("VISIBILITY_OBJECT_FILTER","installed: owned leaf decals excluded from native reveal");
    return new NativePaintVisibility(system,field,original,filtered);
   }catch(Exception e){TestTrace.Event("VISIBILITY_OBJECT_FILTER","fallback: "+e.Message);return null;}
  }
  internal static NativePaintVisibility Install(World world,EntityManager em){
   try{
    var system=world.GetOrCreateSystemManaged<LaneHiddenSystem>();
    var field=typeof(LaneHiddenSystem).GetField("m_HiddenQuery",BindingFlags.Instance|BindingFlags.NonPublic);
    if(field==null||field.FieldType!=typeof(EntityQuery))throw new InvalidOperationException("LaneHiddenSystem query unavailable");
    var original=(EntityQuery)field.GetValue(system);var descriptions=original.GetEntityQueryDescs();
    // Fail closed if the installed game or another mod uses different semantics.
    if(descriptions.Length!=1)throw new InvalidOperationException("Unexpected hidden query count");
    var d=descriptions[0];
    if(d.All.Length!=1||d.All[0].TypeIndex!=ComponentType.ReadOnly<Hidden>().TypeIndex||d.Any.Length!=2||
       !d.Any.Any(t=>t.TypeIndex==ComponentType.ReadOnly<Lane>().TypeIndex)||!d.Any.Any(t=>t.TypeIndex==ComponentType.ReadOnly<SubLane>().TypeIndex)||d.None.Length!=0)
     throw new InvalidOperationException("Unexpected hidden query shape");
    var replacement=new EntityQueryDesc{All=d.All,Any=d.Any,None=new[]{ComponentType.ReadOnly<StyleHidden>()},Options=d.Options};
    em.CompleteAllTrackedJobs();
    var filtered=em.CreateEntityQuery(replacement);
    try{field.SetValue(system,filtered);}catch{filtered.Dispose();throw;}
    TestTrace.Event("VISIBILITY_FILTER","installed: owned hidden lanes excluded from native reveal");
    return new NativePaintVisibility(system,field,original,filtered);
   }catch(Exception e){TestTrace.Event("VISIBILITY_FILTER","fallback: "+e.Message);return null;}
  }
  public void Dispose(){
   if(disposed)return;disposed=true;
   // Do not overwrite a later query replacement by another mod.
   if(((EntityQuery)field.GetValue(system)).Equals(filtered))field.SetValue(system,original);
   filtered.Dispose();
  }
 }
 public partial class StyleSystem {
  NativePaintVisibility nativePaintVisibility,nativeObjectVisibility;
  internal void RestoreNativeVisibility(){EntityManager.CompleteAllTrackedJobs();nativePaintVisibility?.Dispose();nativePaintVisibility=null;nativeObjectVisibility?.Dispose();nativeObjectVisibility=null;}
  bool CanProtectHidden(Entity e)=>(EntityManager.HasComponent<Lane>(e)||EntityManager.HasComponent<Game.Objects.Object>(e)&&EntityManager.HasComponent<Game.Common.Owner>(e)&&!EntityManager.HasBuffer<Game.Objects.SubObject>(e)&&!EntityManager.HasComponent<Game.Buildings.Building>(e)&&!EntityManager.HasComponent<Game.Vehicles.Vehicle>(e)&&!EntityManager.HasComponent<Game.Creatures.Creature>(e))&&!EntityManager.HasComponent<StyleHidden>(e);
  void ProtectHidden(Entity e){if(CanProtectHidden(e))EntityManager.AddComponent<StyleHidden>(e);}
  void UnprotectHidden(Entity e){if(EntityManager.Exists(e)&&EntityManager.HasComponent<StyleHidden>(e))EntityManager.RemoveComponent<StyleHidden>(e);}
  protected override void OnDestroy(){RestoreNativeVisibility();base.OnDestroy();}
 }
}
