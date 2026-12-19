using System;
namespace RoadStyleIntoKorea { internal static class TestTrace {
 internal static bool Active=>false;
 internal static string LastPath=>null;
 internal static void Configure(bool enabled,string reason,bool fresh=false){}
 internal static void Start(string directory,string reason){}
 [System.Diagnostics.Conditional("RSIK_DIAGNOSTICS")]
 internal static void Count(string key,long amount=1){}
 [System.Diagnostics.Conditional("RSIK_DIAGNOSTICS")]
 internal static void State(string key,int value){}
 [System.Diagnostics.Conditional("RSIK_DIAGNOSTICS")]
 internal static void Event(string kind,string text){}
 [System.Diagnostics.Conditional("RSIK_DIAGNOSTICS")]
 internal static void Sample(string name,long ticks){}
 internal struct Scope:IDisposable {public void Dispose(){}}
 internal static Scope Measure(string name)=>default;
 internal static void Tick(int queue,int records,bool loading,float delta){}
 internal static void Stop(){}
 internal static void UnityLog(string message,string stack,UnityEngine.LogType type){}
} }
