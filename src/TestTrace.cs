#if RSIK_DIAGNOSTICS
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
namespace RoadStyleIntoKorea {
 internal static class TestTrace {
  sealed class Metric {internal long Count,Ticks,Max,Over2,Over8;}
  sealed class Session {
   internal StreamWriter CrossingWriter,RetireWriter;
   internal bool RetireWriterFailed;
   internal bool CrossingWriterFailed;
   internal readonly BlockingCollection<string> Lines=new BlockingCollection<string>(20000);
   internal readonly Dictionary<string,Metric> Metrics=new Dictionary<string,Metric>();
   internal readonly Dictionary<string,long> Counters=new Dictionary<string,long>();
   internal readonly Dictionary<string,int> Gauges=new Dictionary<string,int>();
   internal readonly Dictionary<string,int> EventCounts=new Dictionary<string,int>();
   internal long EventWindow;internal long Suppressed;
   internal long Frames,Slow33,Slow100;internal double FrameTotal,FrameMax;
   internal Thread Thread;internal long Dropped;internal double Next;internal volatile bool Failed;
   internal void Put(string line){try{if(!Lines.TryAdd(line))Interlocked.Increment(ref Dropped);}catch(InvalidOperationException){Interlocked.Increment(ref Dropped);}}
  }
  static volatile Session current;static bool requested;
  internal static string LastPath;
  // Main-thread mutation records must survive a native process crash before the async log flush.
  internal static void CrossingLine(string message){
   var session=current;if(session==null||session.CrossingWriterFailed)return;
   try{
    if(session.CrossingWriter==null){
     var file=Path.ChangeExtension(LastPath,"crosswalk.log");
     session.CrossingWriter=new StreamWriter(new FileStream(file,FileMode.Append,FileAccess.Write,FileShare.ReadWrite),new UTF8Encoding(false)){AutoFlush=true};
    }
    session.CrossingWriter.WriteLine(DateTime.UtcNow.ToString("O")+" "+message);
   }catch(Exception error){
    session.CrossingWriterFailed=true;Event("ERROR","Crosswalk diagnostic writer: "+error.Message);
   }
  }
  // Synchronous batch journal: a native crash can prevent the general trace queue draining.
  internal static bool RetirementActive=>current!=null&&!current.RetireWriterFailed;
  internal static void RetirementJournal(StringBuilder entries){
   var s=current;if(s==null||s.RetireWriterFailed)return;
   try{
    var path=Path.ChangeExtension(LastPath,"paint-retire.log");
    if(s.RetireWriter!=null&&s.RetireWriter.BaseStream.Position>=8L*1024*1024){
     s.RetireWriter.Dispose();s.RetireWriter=null;
     var previous=path+".previous";if(File.Exists(previous))File.Delete(previous);File.Move(path,previous);
    }
    if(s.RetireWriter==null)s.RetireWriter=new StreamWriter(new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.ReadWrite),new UTF8Encoding(false));
    s.RetireWriter.WriteLine(DateTime.UtcNow.ToString("O")+" PAINT_RETIRE_BEGIN");
    s.RetireWriter.Write(entries.ToString());s.RetireWriter.Flush();
   }catch(Exception error){s.RetireWriterFailed=true;Event("ERROR","Paint retirement journal: "+error.Message);}
  }
  static string N(double n)=>n.ToString("0.###",CultureInfo.InvariantCulture);
  internal static bool Active=>current!=null&&!current.Failed;
  internal static void Configure(bool enabled,string reason,bool fresh=false){
   if(fresh)Stop();
   if(!fresh&&enabled==requested)return;
   requested=enabled;if(!enabled){Stop();return;}
   Start(Path.Combine(UnityEngine.Application.persistentDataPath,"Logs","RoadStyleIntoKorea","performance"),reason);
  }
  internal static void Start(string directory,string reason){
   Stop();
   try{
    Directory.CreateDirectory(directory);
    LastPath=Path.Combine(directory,"test-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff")+".log");
    var writer=new StreamWriter(new FileStream(LastPath,FileMode.CreateNew,FileAccess.Write,FileShare.ReadWrite),new UTF8Encoding(false),65536);
    var session=new Session();current=session;
    session.Thread=new Thread(()=>{
     long bytes=0;var flush=Stopwatch.StartNew();
     try{using(writer){
      while(!session.Lines.IsCompleted){
       if(session.Lines.TryTake(out var line,500)){writer.WriteLine(line);
        if(line.IndexOf(" [NETLANE_",System.StringComparison.Ordinal)>=0||line.IndexOf(" [PARALLEL_BEGIN]",System.StringComparison.Ordinal)>=0||line.IndexOf(" [PARALLEL_REMOVE_BEGIN]",System.StringComparison.Ordinal)>=0||line.IndexOf(" [PARALLEL_REJECT]",System.StringComparison.Ordinal)>=0)writer.Flush();
        bytes+=Encoding.UTF8.GetByteCount(line)+2;}
       if(flush.ElapsedMilliseconds>=2000){writer.Flush();flush.Restart();}
       if(bytes>=256L*1024*1024){writer.WriteLine("LIMIT 256 MiB reached; capture stopped. Restart game for a new capture.");session.Failed=true;break;}
      }
      writer.WriteLine("END dropped="+Interlocked.Read(ref session.Dropped));writer.Flush();
     }}catch(Exception error){session.Failed=true;UnityEngine.Debug.LogWarning("RSIK test log write failed: "+error.Message);}finally{session.Failed=true;}
    }){IsBackground=true,Name="RSIK test log writer"};session.Thread.Start();
    Event("SESSION","version="+typeof(TestTrace).Assembly.GetName().Version+" reason="+reason+" UTC; comparisonSchema=1; Latency=wall-clock-not-render; Staged.Execute=accumulated-inclusive-main-thread; detailLimit=128/kind/2s; metric=count,totalMs,maxMs,over2ms,over8ms; inclusive timings overlap; bounded queue=20000 fileLimitMiB=256");
   }catch(Exception e){current=null;UnityEngine.Debug.LogWarning("RSIK test log could not open: "+e.Message);}
  }
  internal static void Count(string key,long amount=1){var s=current;if(s==null||s.Failed||amount<=0)return;lock(s.Counters){s.Counters.TryGetValue(key,out long n);s.Counters[key]=n+amount;}}
  internal static void State(string key,int value){var s=current;if(s==null||s.Failed)return;lock(s.Gauges)s.Gauges[key]=value;}
  internal static void Event(string kind,string text){var s=current;if(s==null||s.Failed)return;
   // Keep every aggregate; bound detailed events per kind per two-second window.
   if(kind!="METRIC"&&kind!="STATE"&&kind!="COUNTER"&&kind!="GAUGE"&&kind!="FRAME_INTERVAL")lock(s.EventCounts){
    long window=Stopwatch.GetTimestamp()/(Stopwatch.Frequency*2);if(window!=s.EventWindow){s.EventWindow=window;s.EventCounts.Clear();}
    s.EventCounts.TryGetValue(kind,out int n);s.EventCounts[kind]=n+1;
    if(n>=128){Interlocked.Increment(ref s.Suppressed);return;}
   }
   if(text.Length>8192)text=text.Substring(0,8192)+" [truncated]";
   s.Put(DateTime.UtcNow.ToString("O")+" ["+kind+"] "+text.Replace("\r"," ").Replace("\n"," | "));}
  internal struct Scope:IDisposable {
   Session session;string name;long start;
   internal Scope(string name){session=current;this.name=name;start=session==null?0:Stopwatch.GetTimestamp();}
   public void Dispose(){if(session==null||session.Failed)return;long ticks=Stopwatch.GetTimestamp()-start;
    lock(session.Metrics){if(!session.Metrics.TryGetValue(name,out var m)){m=new Metric();session.Metrics.Add(name,m);}m.Count++;m.Ticks+=ticks;m.Max=Math.Max(m.Max,ticks);double ms=ticks*1000.0/Stopwatch.Frequency;if(ms>2)m.Over2++;if(ms>8){m.Over8++;Event("SLOW_SCOPE",name+" ms="+N(ms));}}
   }
  }
  internal static Scope Measure(string name)=>new Scope(name);
  // Also accepts accumulated execution and wall-clock latency samples. Their
  // names distinguish these from per-call scopes; never sum them as CPU time.
  internal static void Sample(string name,long ticks){var s=current;if(s==null||s.Failed)return;ticks=Math.Max(0,ticks);
   lock(s.Metrics){if(!s.Metrics.TryGetValue(name,out var m)){m=new Metric();s.Metrics.Add(name,m);}m.Count++;m.Ticks+=ticks;m.Max=Math.Max(m.Max,ticks);double ms=ticks*1000.0/Stopwatch.Frequency;if(ms>2)m.Over2++;if(ms>8)m.Over8++;}
  }
  static void Metrics(Session s){
   lock(s.Counters){foreach(var c in s.Counters)Event("COUNTER",c.Key+"="+c.Value);s.Counters.Clear();}
   lock(s.Gauges){foreach(var g in s.Gauges)Event("GAUGE",g.Key+"="+g.Value);s.Gauges.Clear();}
   if(s.Frames>0){Event("FRAME_INTERVAL","count="+s.Frames+" avgMs="+N(s.FrameTotal/s.Frames)+" maxMs="+N(s.FrameMax)+" over33ms="+s.Slow33+" over100ms="+s.Slow100);s.Frames=s.Slow33=s.Slow100=0;s.FrameTotal=s.FrameMax=0;}
   lock(s.Metrics){foreach(var pair in s.Metrics){var m=pair.Value;Event("METRIC",pair.Key+","+m.Count+","+N(m.Ticks*1000.0/Stopwatch.Frequency)+","+N(m.Max*1000.0/Stopwatch.Frequency)+","+m.Over2+","+m.Over8);}s.Metrics.Clear();}}
  internal static void Tick(int queue,int records,bool loading,float delta){var s=current;if(s==null||s.Failed)return;
   double frameMs=delta*1000.0;s.Frames++;s.FrameTotal+=frameMs;s.FrameMax=Math.Max(s.FrameMax,frameMs);if(frameMs>33)s.Slow33++;if(frameMs>100)s.Slow100++;
   double now=Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency;if(now<s.Next)return;s.Next=now+2;
   Metrics(s);Event("STATE","queue="+queue+" records="+records+" loading="+loading+" lastFrameMs="+N(delta*1000)+" managedBytes="+GC.GetTotalMemory(false)+" gc="+GC.CollectionCount(0)+","+GC.CollectionCount(1)+","+GC.CollectionCount(2)+" logQueue="+s.Lines.Count+" dropped="+Interlocked.Read(ref s.Dropped)+" detailSuppressed="+Interlocked.Read(ref s.Suppressed));
  }
  internal static void Stop(){var s=current;if(s==null)return;Metrics(s);Event("STOP","capture finished");current=null;try{s.RetireWriter?.Dispose();s.CrossingWriter?.Dispose();}catch(IOException){}s.Lines.CompleteAdding();s.Thread.Join(2000);}
  internal static void UnityLog(string message,string stack,UnityEngine.LogType type){if(!Active)return;if((message??"").IndexOf("RoadStyleIntoKorea",StringComparison.OrdinalIgnoreCase)<0&&(message??"").IndexOf("RSIK",StringComparison.OrdinalIgnoreCase)<0&&(stack??"").IndexOf("RoadStyleIntoKorea",StringComparison.Ordinal)<0)return;Event("UNITY_"+type,message+" "+stack);}
 }
}

#else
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
#endif
