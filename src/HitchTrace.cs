using System;
namespace RoadStyleIntoKorea {
 internal static class HitchTrace {
#if RSIK_DIAGNOSTICS
  static long previousExit,changeAt,nextSample,sequence;
  static int g0,g1,g2,previousFrame;
  static string session,owner="none";
  static double Ms(long ticks)=>ticks*1000.0/System.Diagnostics.Stopwatch.Frequency;
  static string N(double n)=>n.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture);
  static void Session(){if(session==TestTrace.LastPath)return;session=TestTrace.LastPath;previousExit=changeAt=nextSample=sequence=0;owner="none";}
  [System.Diagnostics.Conditional("RSIK_DIAGNOSTICS")]
  internal static void Composition(string entity,int index,string before,string after){
   if(!TestTrace.Active)return;Session();changeAt=System.Diagnostics.Stopwatch.GetTimestamp();nextSample=0;sequence++;owner=entity;
   TestTrace.Event("HITCH_CHANGE","id="+sequence+" frame="+UnityEngine.Time.frameCount+" owner="+entity+" composition="+index+" old="+before+" new="+after+" observed=composition-detection-not-input-time");
  }
  internal static bool DetailActive {get {if(!TestTrace.Active)return false;Session();return changeAt!=0&&Ms(System.Diagnostics.Stopwatch.GetTimestamp()-changeAt)<=15000;}}
  internal static string Context=>"id="+sequence+" owner="+owner;
  internal static Span Update(int pending,int topology,bool loading)=>new Span(pending,topology,loading);
  internal struct Span:IDisposable {
   readonly long start;readonly int begin0,begin1,begin2,frame;
   readonly bool active;
   internal Span(int pending,int topology,bool loading){
    active=TestTrace.Active;start=0;begin0=begin1=begin2=frame=0;if(!active)return;Session();
    start=System.Diagnostics.Stopwatch.GetTimestamp();frame=UnityEngine.Time.frameCount;
    begin0=GC.CollectionCount(0);begin1=GC.CollectionCount(1);begin2=GC.CollectionCount(2);
    if(previousExit!=0&&Ms(start-previousExit)>=100)
     TestTrace.Event("HITCH_GAP","id="+sequence+" owner="+owner+" frame="+frame+" previousFrame="+previousFrame+" outsideStyleUpdateMs="+N(Ms(start-previousExit))+" changeAgeMs="+(changeAt==0?"none":N(Ms(start-changeAt)))+" gcDelta="+(begin0-g0)+","+(begin1-g1)+","+(begin2-g2)+" pending="+pending+" topology="+topology+" loading="+loading+" includes=other-systems-render-wait-other-RSIK;not-GC-duration");
   }
   public void Dispose(){
    if(!active)return;
    long end=System.Diagnostics.Stopwatch.GetTimestamp();int e0=GC.CollectionCount(0),e1=GC.CollectionCount(1),e2=GC.CollectionCount(2);
    double ms=Ms(end-start);bool window=changeAt!=0&&Ms(end-changeAt)<=15000;
    if(ms>=33||(window&&(end>=nextSample||e0!=begin0||e1!=begin1||e2!=begin2))){
     TestTrace.Event("HITCH_STYLE","id="+sequence+" owner="+owner+" frame="+frame+" insideStyleUpdateMs="+N(ms)+" changeAgeMs="+(changeAt==0?"none":N(Ms(end-changeAt)))+" gcDelta="+(e0-begin0)+","+(e1-begin1)+","+(e2-begin2)+" processGcCounters=correlation-only");
     nextSample=end+System.Diagnostics.Stopwatch.Frequency/4;
    }
    previousExit=System.Diagnostics.Stopwatch.GetTimestamp();previousFrame=frame;g0=e0;g1=e1;g2=e2;
   }
  }
#else
  [System.Diagnostics.Conditional("RSIK_DIAGNOSTICS")]
  internal static void Composition(string entity,int index,string before,string after){}
  internal static Span Update(int pending,int topology,bool loading)=>default;
  internal struct Span:IDisposable {public void Dispose(){}}
#endif
 }
}
