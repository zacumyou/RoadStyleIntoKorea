using System;
using System.Reflection;
using Game.Common;
using Game.Net;
using Unity.Entities;
namespace RoadStyleIntoKorea {
 // Optional adapter: TLIK owns selection, visual creation and persistence.
 internal static class TrafficLightCompatibility {
  const BindingFlags Static=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
  const BindingFlags Instance=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
  static Type systemType;static FieldInfo active,settings;static MethodInfo request,selected;static PropertyInfo busy,enabled;
  static DateTime nextProbe;
  static bool Resolve(){
   if(systemType!=null)return request!=null&&selected!=null&&active!=null&&busy!=null&&settings!=null&&enabled!=null;
   if(DateTime.UtcNow<nextProbe)return false;nextProbe=DateTime.UtcNow.AddSeconds(1);
   foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies()){
    if(assembly.GetName().Name!="TrafficLightIntoKorea")continue;
    var type=assembly.GetType("TrafficLightIntoKorea.KoreanJunctionSystem");if(type==null)continue;
    active=type.GetField("Active",Static);busy=type.GetProperty("BulkUnavailable",Instance);
    request=type.GetMethod("RequestSelect",Instance,null,new[]{typeof(Entity),typeof(bool)},null);
    selected=type.GetMethod("Selected",Static,null,new[]{typeof(EntityManager),typeof(Entity)},null);
    settings=assembly.GetType("TrafficLightIntoKorea.Mod")?.GetField("Settings",Static);
    enabled=assembly.GetType("TrafficLightIntoKorea.Settings")?.GetProperty("Enabled",Instance);
    systemType=type;break;
   }
   return systemType!=null&&request!=null&&selected!=null&&active!=null&&busy!=null&&settings!=null&&enabled!=null;
  }
  internal static bool Available {get{try{return Resolve()&&settings.GetValue(null)!=null;}catch{return false;}}}
  internal static void Apply(World world,Entity node){
   try{
    if(!Available)return;
    var em=world.EntityManager;
    if(node==Entity.Null||!em.Exists(node)||em.HasComponent<Deleted>(node)||em.HasComponent<Game.Tools.Temp>(node)||!em.HasComponent<Node>(node)||!em.HasComponent<TrafficLights>(node))return;
    // Style existing active signals only; never turn a disabled junction back on.
    if(em.GetComponentData<TrafficLights>(node).m_Flags!=0)return;
    var system=active.GetValue(null) as ComponentSystemBase;var options=settings.GetValue(null);
    if(system==null||system.World!=world||options==null||!(bool)enabled.GetValue(options))return;
    if((bool)selected.Invoke(null,new object[]{em,node}))return;
    if((bool)busy.GetValue(system)){TestTrace.Event("TLIK_COMPAT","skipped=busy node="+node);return;}
    request.Invoke(system,new object[]{node,true});
    TestTrace.Event("TLIK_COMPAT","queued node="+node+" assembly="+systemType.Assembly.GetName().Version);
   }catch(Exception error){TestTrace.Event("TLIK_COMPAT","failed node="+node+" error="+(error.InnerException??error).Message);}
  }
 }
}
