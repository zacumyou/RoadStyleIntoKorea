using System;
using System.Reflection;
using Unity.Entities;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  // TLIK visuals aren't in the node's SubObject buffer. Query the two existing
  // systems by source, without creating systems or touching their signal state.
  Func<Entity,Entity> nearSignal,farSignal;
  DateTime nextSignalProbe;

  Func<Entity,Entity> BindSignal(Assembly assembly,string name){
   var type=assembly.GetType("TrafficLightIntoKorea."+name);
   var method=type?.GetMethod("DisplayFor",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
     null,new[]{typeof(Entity)},null);
   if(method==null||method.ReturnType!=typeof(Entity))return null;
   var system=World.GetExistingSystemManaged(type);
   return system==null?null:(Func<Entity,Entity>)Delegate.CreateDelegate(typeof(Func<Entity,Entity>),system,method);
  }

  void SignalDisplays(Entity source,out Entity near,out Entity far){
   near=far=Entity.Null;
   try{
    if(nearSignal==null||farSignal==null){
     var now=DateTime.UtcNow;
     if(now>=nextSignalProbe){
      nextSignalProbe=now.AddSeconds(10);
      foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies()){
       if(assembly.GetName().Name!="TrafficLightIntoKorea")continue;
       nearSignal=BindSignal(assembly,"ApproachSignalSystem");
       farSignal=BindSignal(assembly,"FarSignalSystem");
       break;
      }
     }
    }
    if(nearSignal!=null)near=nearSignal(source);
    if(farSignal!=null)far=farSignal(source);
   }catch(Exception error){
    nearSignal=farSignal=null;
    nextSignalProbe=DateTime.UtcNow.AddSeconds(30);
    TestTrace.Event("TLIK_SOCKET","lookup failed="+error.GetType().Name);
   }
  }
 }
}
