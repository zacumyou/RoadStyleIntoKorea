#if RSIK_DIAGNOSTICS
using System;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Collections.Generic;
namespace RoadStyleIntoKorea {
 // Main-thread allocation samples; GC counters are process-wide correlation,
 // never a claim that the measured scope caused a collection or its full pause.
 internal static class RuntimeCostTrace {
  sealed class Probe {internal string Name,Bytes,Unavailable,G0,G1,G2;}
  static readonly Dictionary<string,Probe> probes=new Dictionary<string,Probe>();
  static Probe GetProbe(string name){if(probes.TryGetValue(name,out var p))return p;p=new Probe{Name=name,Bytes=name+".allocatedBytes",Unavailable=name+".allocationUnavailable",G0=name+".gc0",G1=name+".gc1",G2=name+".gc2"};probes.Add(name,p);return p;}
  static Func<long> allocated=FindAllocated();static bool reported;
  static Func<long> FindAllocated(){try{var method=typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread",BindingFlags.Public|BindingFlags.Static);return method==null?null:(Func<long>)Delegate.CreateDelegate(typeof(Func<long>),method);}catch{return null;}}
  static long Bytes(){try{return allocated==null?-1:allocated();}catch{allocated=null;return -1;}}
  internal static Cost Measure(string name)=>new Cost(name);
  internal struct Cost:IDisposable {
   readonly string name;readonly Probe probe;readonly long start,bytes;readonly int g0,g1,g2;
   internal Cost(string name){
    this.name=TestTrace.Active?name:null;probe=this.name==null?null:GetProbe(name);start=0;bytes=-1;g0=g1=g2=0;if(this.name==null)return;
    bytes=Bytes();g0=GC.CollectionCount(0);g1=GC.CollectionCount(1);g2=GC.CollectionCount(2);start=Stopwatch.GetTimestamp();
    if(!reported){reported=true;TestTrace.Event("RUNTIME_COST_SUPPORT","threadAllocatedBytes="+(bytes>=0?"available":"unavailable")+" gcCounters=process-wide; inclusive scopes overlap; no forced GC");}
   }
   public void Dispose(){
    if(name==null)return;
    long ticks=Stopwatch.GetTimestamp()-start,end=Bytes(),delta=bytes>=0&&end>=bytes?end-bytes:-1;
    int d0=GC.CollectionCount(0)-g0,d1=GC.CollectionCount(1)-g1,d2=GC.CollectionCount(2)-g2;
    double ms=ticks*1000.0/Stopwatch.Frequency;
    if(delta>=0)TestTrace.Count(probe.Bytes,delta);else TestTrace.Count(probe.Unavailable);
    TestTrace.Count(probe.G0,d0);TestTrace.Count(probe.G1,d1);TestTrace.Count(probe.G2,d2);
    if(ms>=8||d0>0||d1>0||d2>0)TestTrace.Event("RUNTIME_COST",name+" ms="+ms.ToString("0.###",CultureInfo.InvariantCulture)+" allocatedBytes="+(delta>=0?delta.ToString(CultureInfo.InvariantCulture):"unavailable")+" gcDelta="+d0+","+d1+","+d2);
   }
  }
 }
}

#else
namespace RoadStyleIntoKorea { internal static class RuntimeCostTrace { internal struct Cost:System.IDisposable { public void Dispose(){} } internal static Cost Measure(string name)=>default; } }
#endif
