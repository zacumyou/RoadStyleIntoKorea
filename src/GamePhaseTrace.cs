using Game;
namespace RoadStyleIntoKorea {
 internal static class GamePhaseTrace {
#if RSIK_DIAGNOSTICS
  struct Stamp {internal long Time;internal int Frame,G0,G1,G2;}
  sealed class Track {internal readonly System.Collections.Generic.List<Stamp> Starts=new System.Collections.Generic.List<Stamp>(4);internal string Begin,End;}
  static readonly System.Collections.Generic.Dictionary<string,Track> tracks=new System.Collections.Generic.Dictionary<string,Track>();
  static readonly System.Collections.Generic.Dictionary<SystemUpdatePhase,string> names=new System.Collections.Generic.Dictionary<SystemUpdatePhase,string>();
  static UpdateSystem updates;static string session,lastPoint;static Stamp last;static bool hooked;
  static Stamp Now()=>new Stamp{Time=System.Diagnostics.Stopwatch.GetTimestamp(),Frame=UnityEngine.Time.frameCount,G0=System.GC.CollectionCount(0),G1=System.GC.CollectionCount(1),G2=System.GC.CollectionCount(2)};
  static string N(long ticks)=>(ticks*1000.0/System.Diagnostics.Stopwatch.Frequency).ToString("0.###",System.Globalization.CultureInfo.InvariantCulture);
  static string GC(Stamp a,Stamp b)=>(b.G0-a.G0)+","+(b.G1-a.G1)+","+(b.G2-a.G2);
  internal static void Point(string name,bool begin){
   if(!TestTrace.Active)return;
   if(session!=TestTrace.LastPath){session=TestTrace.LastPath;tracks.Clear();last=default;lastPoint=null;}
   if(!tracks.TryGetValue(name,out var track)){track=new Track{Begin=name+".begin",End=name+".end"};tracks.Add(name,track);}
   var stack=track.Starts;var now=Now();bool detail=HitchTrace.DetailActive;
   // Consecutive checkpoints locate time even outside the registered phase brackets.
   if(detail&&last.Time!=0&&(now.Time-last.Time)*1000.0/System.Diagnostics.Stopwatch.Frequency>=100)
    TestTrace.Event("HITCH_CHECKPOINT_GAP",HitchTrace.Context+" from="+lastPoint+" to="+name+(begin?".begin":".end")+" fromFrame="+last.Frame+" frame="+now.Frame+" wallMs="+N(now.Time-last.Time)+" gcDelta="+GC(last,now)+" scope=between-checkpoints-not-exclusive-system-time");
   if(begin)stack.Add(now);
   else if(stack.Count>0){var start=stack[stack.Count-1];stack.RemoveAt(stack.Count-1);long elapsed=now.Time-start.Time;
    if(detail&&(elapsed*1000.0/System.Diagnostics.Stopwatch.Frequency>=8||start.G0!=now.G0||start.G1!=now.G1||start.G2!=now.G2))
     TestTrace.Event("HITCH_GAME_PHASE",HitchTrace.Context+" phase="+name+" startFrame="+start.Frame+" frame="+now.Frame+" wallMs="+N(elapsed)+" gcDelta="+GC(start,now)+" timing=inclusive-main-thread-wall;not-GPU-or-GC-duration");
   }
   else if(detail)TestTrace.Event("HITCH_PHASE_UNPAIRED","phase="+name+" frame="+now.Frame);
   last=Now();lastPoint=begin?track.Begin:track.End;
  }
  internal static void Boundary(bool begin){if(updates!=null)if(names.TryGetValue(updates.currentPhase,out var name))Point(name,begin);}
  static void RenderBegin(UnityEngine.Rendering.ScriptableRenderContext context,UnityEngine.Camera[] cameras)=>Point("RenderPipelineFrame",true);
  static void RenderEnd(UnityEngine.Rendering.ScriptableRenderContext context,UnityEngine.Camera[] cameras)=>Point("RenderPipelineFrame",false);
  internal static void Register(UpdateSystem value){
   updates=value;
   foreach(SystemUpdatePhase phase in System.Enum.GetValues(typeof(SystemUpdatePhase))){
    if(phase==SystemUpdatePhase.Invalid||phase==SystemUpdatePhase.Serialize||phase==SystemUpdatePhase.Deserialize||phase==SystemUpdatePhase.PrefabReferences||phase==SystemUpdatePhase.LoadSimulation)continue;
    names[phase]=phase.ToString();
    value.UpdateBefore<HitchPhaseBeginSystem>(phase);value.UpdateAfter<HitchPhaseEndSystem>(phase);
   }
   if(!hooked){UnityEngine.Rendering.RenderPipelineManager.beginFrameRendering+=RenderBegin;UnityEngine.Rendering.RenderPipelineManager.endFrameRendering+=RenderEnd;hooked=true;}
   TestTrace.Event("HITCH_PHASE_SUPPORT","registered=phase-before-after,render-frame-callbacks window=15s-after-composition thresholdMs=8 checkpointGapMs=100; phase brackets may include other mods; nested durations overlap; no forced job completion");
  }
  internal static void Dispose(){
   if(hooked){UnityEngine.Rendering.RenderPipelineManager.beginFrameRendering-=RenderBegin;UnityEngine.Rendering.RenderPipelineManager.endFrameRendering-=RenderEnd;hooked=false;}
   updates=null;names.Clear();tracks.Clear();last=default;lastPoint=null;
  }
#else
  internal static void Register(UpdateSystem value){}
  internal static void Dispose(){}
#endif
 }
#if RSIK_DIAGNOSTICS
 public partial class HitchPhaseBeginSystem:GameSystemBase {protected override void OnUpdate()=>GamePhaseTrace.Boundary(true);}
 public partial class HitchPhaseEndSystem:GameSystemBase {protected override void OnUpdate()=>GamePhaseTrace.Boundary(false);}
#endif
}
