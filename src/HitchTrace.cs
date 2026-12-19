using System;
namespace RoadStyleIntoKorea {
 internal static class HitchTrace {
  [System.Diagnostics.Conditional("RSIK_DIAGNOSTICS")]
  internal static void Composition(string entity,int index,string before,string after){}
  internal static Span Update(int pending,int topology,bool loading)=>default;
  internal struct Span:IDisposable {public void Dispose(){}}
 }
}
