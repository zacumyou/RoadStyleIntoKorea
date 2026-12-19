using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Runtime.Serialization.Json;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 // Portable instructions only: no generated entities or world-space guide geometry.
 public sealed class StylePreset {
  public string Id="",Name="",Road="";public int Mask=63,Lanes;public float Width;
  public EdgeChoice Edge;public CenterChoice Center;public CrosswalkChoice Crossing;
  public bool HasEdge,HasCenter,HasCrossing,HasApproach,HasUTurn;
  public ApproachChoice Approach;public UTurnChoice UTurn;
  public List<PavingChoice> Paving=new List<PavingChoice>();
  public List<CurbChoice> Curbs=new List<CurbChoice>();
  public List<GutterChoice> Gutters=new List<GutterChoice>();
  public List<CenterPathChoice> Paths=new List<CenterPathChoice>();
  public List<ManualDecalChoice> Manual=new List<ManualDecalChoice>();
 }
 public sealed class StylePresetLibrary {public int Version=1;public List<StylePreset> Items=new List<StylePreset>();}
 public sealed class StylePresetState {
  public StylePreset Current;public List<StylePreset> Saved;public bool Pick=true,Busy,Undo,Reverse;public int Selected,Done,Total,Skipped,Mask=63;public string Message="";
 }
 internal static class StylePresetJson {
  internal static string Write<T>(T value){using(var s=new MemoryStream()){new DataContractJsonSerializer(typeof(T)).WriteObject(s,value);return Encoding.UTF8.GetString(s.ToArray());}}
  internal static T Read<T>(string text){using(var s=new MemoryStream(Encoding.UTF8.GetBytes(text)))return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(s);}
  internal static void SaveFile(string path,StylePresetLibrary data){
   Directory.CreateDirectory(Path.GetDirectoryName(path));string temp=path+".tmp";
   File.WriteAllText(temp,Write(data),new UTF8Encoding(false));
   if(File.Exists(path))File.Replace(temp,path,path+".bak");else File.Move(temp,path);
  }
  internal static string Name(string value){value=(value??"").Trim();return value.Length>60?value.Substring(0,60):value;}
 }
 public partial class StyleSystem {
  internal readonly HashSet<Entity> PresetTargets=new HashSet<Entity>();
  internal bool PresetPick=true,PresetReverse;internal int PresetMask=63;
  StylePreset presetCurrent;StylePresetLibrary presetLibrary;bool presetLibraryFailed;
  string presetStateCache;string presetMessage="";int presetOutstanding,presetDone,presetTotal,presetSkipped,presetGeneration;
  sealed class PresetUndo {internal Entity Road,Prefab;internal StylePreset Before,After;internal int Mask;}
  readonly List<PresetUndo> presetUndo=new List<PresetUndo>();
  string PresetPath=>Path.Combine(UnityEngine.Application.persistentDataPath,"ModsSettings","RoadStyleIntoKorea","styles.json");
  internal bool PresetBusy=>presetOutstanding>0;
  void LoadPresets(){using(TestTrace.Measure("StylePresets.LoadPresets")){if(presetLibrary!=null)return;presetLibrary=new StylePresetLibrary();try{
   if(!File.Exists(PresetPath))return;
   if(new FileInfo(PresetPath).Length>4*1024*1024)throw new InvalidDataException();
   var data=StylePresetJson.Read<StylePresetLibrary>(File.ReadAllText(PresetPath));
   if(data==null||data.Version!=1||data.Items==null||data.Items.Count>100)throw new InvalidDataException();
   var ids=new HashSet<string>();foreach(var p in data.Items)if(!ValidPreset(p)||!ids.Add(p.Id))throw new InvalidDataException();presetLibrary=data;
  }catch(Exception traceError){TestTrace.Event("ERROR", "StylePresets.cs "+traceError);presetLibraryFailed=true;presetMessage="LibraryError";}}}
  internal static bool ValidPreset(StylePreset p){
   if(p==null||string.IsNullOrEmpty(p.Id)||string.IsNullOrWhiteSpace(p.Name)||p.Name.Length>60||string.IsNullOrEmpty(p.Road)||!Finite(p.Width)||p.Width<=0||p.Width>=1024||p.Lanes<0||p.Lanes>128||p.Mask<0||p.Mask>127||p.Paving==null||p.Curbs==null||p.Gutters==null||p.Paths==null||p.Manual==null||p.Paving.Count>=256||p.Curbs.Count>=256||p.Gutters.Count>=256||p.Paths.Count>=256||p.Manual.Count>=2048)return false;
   if(p.Edge.Left<0||p.Edge.Left>6||p.Edge.Right<0||p.Edge.Right>6||p.Center.Left<0||p.Center.Left>5||p.Center.Right<0||p.Center.Right>5||!CrossingCode(p.Crossing.Start)||!CrossingCode(p.Crossing.End))return false;
   if(p.HasUTurn&&(!Finite(p.UTurn.Position)||p.UTurn.Position<0||p.UTurn.Position>1||!Finite(p.UTurn.Length)||p.UTurn.Length<0||p.UTurn.Length>1000))return false;
   foreach(var c in p.Paving)if(!Range(c.Min,c.Max)||c.Style<0||c.Style>PavingPolicy.StyleCount||c.Kind<0||c.Kind>2)return false;
   foreach(var c in p.Curbs)if(!Range(c.Min,c.Max)||c.Kind<0||c.Kind>2)return false;
   foreach(var c in p.Gutters)if(!Range(c.Min,c.Max)||c.Style<1||c.Style>2||c.Kind<0||c.Kind>2)return false;
   foreach(var c in p.Paths)if(!Finite(c.Offset)||Math.Abs(c.Offset)>1024||c.Code<0||c.Code>5)return false;
   foreach(var c in p.Manual)if(c.Kind<1||c.Kind>ManualDecalChoice.ChevronGap||c.Kind==ManualDecalChoice.ChevronGap&&(c.Symbol!=0||Math.Abs(c.Offset)!=1)||c.Kind==ManualDecalChoice.Chevron&&c.Symbol>7||c.Kind==ManualDecalChoice.BridgeJoint&&c.Symbol!=0||c.Symbol<0||(c.Kind==ManualDecalChoice.Modular?!c.ValidStack()||!ModularSignSpec.Valid(c.Symbol)||!Finite(c.SignAlong)||Math.Abs(c.SignAlong)>1024:c.Symbol>38)||!Finite(c.T)||c.T<0||c.T>1||!Finite(c.Offset)||Math.Abs(c.Offset)>1024||!Finite(c.Height)||Math.Abs(c.Height)>1024||!Finite(c.Width)||c.Width<0||c.Width>128)return false;
   return true;
  }
  static bool Finite(float x)=>!float.IsNaN(x)&&!float.IsInfinity(x);
  static bool Range(float a,float b)=>Finite(a)&&Finite(b)&&a<b&&a>=-1024&&b<=1024;
  static bool CrossingCode(int c)=>c==0||CrosswalkStylePolicy.Assigned(c);
  bool SavePresets(StylePresetLibrary next){using(TestTrace.Measure("StylePresets.SavePresets")){if(presetLibraryFailed){presetMessage="LibraryError";return false;}try{
   StylePresetJson.SaveFile(PresetPath,next);
   presetLibrary=next;presetMessage="Saved";return true;
  }catch(Exception traceError){TestTrace.Event("ERROR", "StylePresets.cs "+traceError);presetMessage="SaveError";return false;}}}
  string PresetRoadName(Entity road){var ps=World.GetExistingSystemManaged<PrefabSystem>();return ps!=null&&ps.TryGetPrefab<PrefabBase>(Prefab(road),out var prefab)&&prefab!=null?prefab.name:assets.Name(Prefab(road));}
  float PresetWidth(Entity road){if(!EntityManager.HasComponent<Composition>(road))return 0;var c=EntityManager.GetComponentData<Composition>(road).m_Edge;return EntityManager.HasComponent<NetCompositionData>(c)?EntityManager.GetComponentData<NetCompositionData>(c).m_Width:0;}
  T PresetComponent<T>(Entity road) where T:unmanaged,IComponentData=>EntityManager.HasComponent<T>(road)?EntityManager.GetComponentData<T>(road):default;
  List<T> PresetBuffer<T>(Entity road) where T:unmanaged,IBufferElementData {var result=new List<T>();if(EntityManager.HasBuffer<T>(road))foreach(var c in EntityManager.GetBuffer<T>(road,true))result.Add(c);return result;}
  StylePreset ReadPreset(Entity road)=>new StylePreset{Road=PresetRoadName(road),Width=PresetWidth(road),Lanes=RoadLaneCount(road),
   HasEdge=EntityManager.HasComponent<EdgeChoice>(road),Edge=PresetComponent<EdgeChoice>(road),HasCenter=EntityManager.HasComponent<CenterChoice>(road),Center=PresetComponent<CenterChoice>(road),
   HasCrossing=EntityManager.HasComponent<CrosswalkChoice>(road),Crossing=PresetComponent<CrosswalkChoice>(road),HasApproach=EntityManager.HasComponent<ApproachChoice>(road),Approach=PresetComponent<ApproachChoice>(road),HasUTurn=EntityManager.HasComponent<UTurnChoice>(road),UTurn=PresetComponent<UTurnChoice>(road),
   Paving=PresetBuffer<PavingChoice>(road),Curbs=PresetBuffer<CurbChoice>(road),Gutters=PresetBuffer<GutterChoice>(road),Paths=PresetBuffer<CenterPathChoice>(road),Manual=PresetBuffer<ManualDecalChoice>(road)};
  internal void PickPreset(Entity road){using(TestTrace.Measure("StylePresets.PickPreset")){if(PresetBusy||!IsRoad(road))return;presetStateCache=null;EntityManager.CompleteAllTrackedJobs();PrepareToolTarget(road);presetCurrent=ReadPreset(road);
   // Resolve defaults now so changing settings later does not change a saved swatch.
   int edgeDefault=(int)(active&&S.EdgeLines?S.DefaultEdge:EdgeStyle.Original)+1;
   if(presetCurrent.Edge.Left==0)presetCurrent.Edge.Left=edgeDefault;
   if(presetCurrent.Edge.Right==0)presetCurrent.Edge.Right=edgeDefault;presetCurrent.HasEdge=true;
   if(records.TryGetValue(road,out var record)&&record.FullMarkings&&!presetCurrent.HasApproach){presetCurrent.HasApproach=true;presetCurrent.Approach=new ApproachChoice{Enabled=true};}
   foreach(var lane in NearbyCrossings(road))if(CrossingRoad(lane,out bool start)==road&&StyleCrossing(lane)){
    if(start){presetCurrent.Crossing.Start=CrossingSize(lane);presetCurrent.Crossing.ForceStartArrows=ForceCrosswalkArrows(lane);}
    else {presetCurrent.Crossing.End=CrossingSize(lane);presetCurrent.Crossing.ForceEndArrows=ForceCrosswalkArrows(lane);}presetCurrent.HasCrossing=true;
   }
   presetCurrent.Name="";presetCurrent.Mask=PresetMask;PresetPick=false;PresetTargets.Clear();presetMessage="Picked";PlayStyleSound(StyleSound.Select);
  }}
  internal void SelectPresetTarget(Entity road,bool remove){if(PresetBusy||!IsRoad(road))return;if(remove){if(PresetTargets.Remove(road))presetStateCache=null;}else if(PresetTargets.Count<256){if(PresetTargets.Add(road))presetStateCache=null;}else {presetMessage="SelectionLimit";presetStateCache=null;}}
  internal string PresetStateJson(){if(presetStateCache!=null)return presetStateCache;LoadPresets();return presetStateCache=StylePresetJson.Write(new StylePresetState{Current=presetCurrent,Saved=presetLibrary.Items,Pick=PresetPick,Reverse=PresetReverse,Mask=PresetMask,Busy=PresetBusy,Selected=PresetTargets.Count,Undo=presetUndo.Count>0,Done=presetDone,Total=presetTotal,Skipped=presetSkipped,Message=presetMessage});}
  // Clear only the tool's temporary sample. Queued applications capture their
  // own source; saved templates and undo data remain available.
  internal void ClearPresetSample(){presetStateCache=null;presetCurrent=null;PresetPick=true;PresetTargets.Clear();if(!PresetBusy)presetMessage="";}
  internal void ResetPresetSession(){presetStateCache=null;presetGeneration++;presetOutstanding=0;PresetTargets.Clear();presetUndo.Clear();PresetPick=true;presetCurrent=null;presetMessage="";presetDone=presetTotal=presetSkipped=0;}
  internal void PresetCommand(string command,string value){using(TestTrace.Measure("StylePresets.PresetCommand")){LoadPresets();if(PresetBusy)return;presetStateCache=null;
   switch(command){
    case "pick":PresetPick=true;break;
    case "select":if(presetCurrent!=null)PresetPick=false;break;
    case "clear":PresetTargets.Clear();break;
    case "reverse":PresetReverse=!PresetReverse;break;
    case "mask":if(int.TryParse(value,out int mask)&&mask>=0&&mask<=127)PresetMask=mask;break;
    case "load":{var p=presetLibrary.Items.Find(x=>x.Id==value);if(p!=null){presetCurrent=StylePresetJson.Read<StylePreset>(StylePresetJson.Write(p));PresetMask=p.Mask;PresetPick=false;presetMessage="Loaded";}break;}
    case "save":{var name=StylePresetJson.Name(value);if(presetCurrent==null||name.Length==0)return;if(presetLibrary.Items.Count>=100){presetMessage="LibraryLimit";return;}var p=StylePresetJson.Read<StylePreset>(StylePresetJson.Write(presetCurrent));p.Id=Guid.NewGuid().ToString("N");p.Name=name;p.Mask=PresetMask;var next=new StylePresetLibrary{Items=new List<StylePreset>(presetLibrary.Items)};if(!ValidPreset(p)){presetMessage="ApplyError";return;}next.Items.Add(p);SavePresets(next);break;}
    case "delete":{var next=new StylePresetLibrary{Items=presetLibrary.Items.FindAll(x=>x.Id!=value)};SavePresets(next);break;}
    case "rename":{int split=value.IndexOf('|');if(split<0)return;string id=value.Substring(0,split),name=StylePresetJson.Name(value.Substring(split+1));if(name.Length==0)return;var next=StylePresetJson.Read<StylePresetLibrary>(StylePresetJson.Write(presetLibrary));var p=next.Items.Find(x=>x.Id==id);if(p!=null){p.Name=name;SavePresets(next);}break;}
    case "apply":QueuePreset(false);break;
    case "undo":QueuePreset(true);break;
   }
  }}
  void SetPresetComponent<T>(Entity road,bool has,T value) where T:unmanaged,IComponentData {if(!has){EntityManager.RemoveComponent<T>(road);return;}if(!EntityManager.HasComponent<T>(road))EntityManager.AddComponent<T>(road);EntityManager.SetComponentData(road,value);}
  void SetPresetBuffer<T>(Entity road,List<T> values) where T:unmanaged,IBufferElementData {if(values.Count==0){EntityManager.RemoveComponent<T>(road);return;}if(!EntityManager.HasBuffer<T>(road))EntityManager.AddBuffer<T>(road);var b=EntityManager.GetBuffer<T>(road);b.Clear();foreach(var c in values)b.Add(c);}
  void QueuePreset(bool undo){using(TestTrace.Measure("StylePresets.QueuePreset")){if(!S.Enabled||restoring||!CachedAssetsReady()){presetMessage="NotReady";return;}if(!undo&&(presetCurrent==null||PresetTargets.Count==0||PresetMask==0))return;
   var jobs=new List<PresetUndo>();if(undo)jobs.AddRange(presetUndo);else foreach(var road in PresetTargets)if(IsRoad(road))jobs.Add(new PresetUndo{Road=road,Prefab=Prefab(road),Mask=PresetMask});
   if(jobs.Count==0)return;PlayStyleSound(undo?StyleSound.Cancel:StyleSound.Build);var source=presetCurrent;bool reverse=PresetReverse;int generation=presetGeneration;presetUndo.Clear();presetTotal=presetOutstanding=jobs.Count;presetDone=presetSkipped=0;presetMessage="Working";targetedActive=true;
   foreach(var job in jobs)localStyleCommands.Enqueue(()=>{if(generation!=presetGeneration)return;try{
    if(!IsRoad(job.Road)||Prefab(job.Road)!=job.Prefab){presetSkipped++;return;}
    if(undo){if(StylePresetJson.Write(ReadPreset(job.Road))!=StylePresetJson.Write(job.After)){presetSkipped++;return;}WritePreset(job.Road,job.Before,job.Mask,false,true);}
    else {job.Before=ReadPreset(job.Road);WritePreset(job.Road,source,job.Mask,reverse,false);job.After=ReadPreset(job.Road);presetUndo.Add(job);}
   }catch(Exception traceError){TestTrace.Event("ERROR", "StylePresets.cs "+traceError);presetSkipped++;presetMessage="ApplyError";
    if(!undo&&job.Before!=null&&IsRoad(job.Road))try{WritePreset(job.Road,job.Before,job.Mask,false,true);}catch(Exception rollbackTraceError){TestTrace.Event("ERROR", "StylePresets.cs "+rollbackTraceError);job.After=ReadPreset(job.Road);presetUndo.Add(job);}
   }finally{presetStateCache=null;presetDone++;presetOutstanding--;if(presetOutstanding==0&&presetMessage!="ApplyError")presetMessage=undo?"Undone":"Applied";}});
  }}
  void WritePreset(Entity road,StylePreset source,int mask,bool reverse,bool exact){using(TestTrace.Measure("StylePresets.WritePreset")){
   PrepareToolTarget(road);float width=PresetWidth(road);bool compatible=exact||!string.IsNullOrEmpty(source.Road)&&source.Road==PresetRoadName(road)&&source.Lanes==RoadLaneCount(road)&&math.abs(source.Width-width)<.05f;
   if((mask&1)!=0){var c=source.Edge;if(reverse)c=new EdgeChoice{Left=c.Right,Right=c.Left};SetPresetComponent(road,source.HasEdge,c);}
   if((mask&2)!=0){var c=source.Center;if(reverse)c=new CenterChoice{Left=c.Right,Right=c.Left};SetPresetComponent(road,source.HasCenter,c);var paths=new List<CenterPathChoice>();if(compatible)foreach(var p in source.Paths)paths.Add(new CenterPathChoice{Code=p.Code,Offset=reverse?-p.Offset:p.Offset});SetPresetBuffer(road,paths);}
   if((mask&4)!=0){var c=source.Crossing;if(reverse)c=new CrosswalkChoice{Start=c.End,End=c.Start,ForceStartArrows=c.ForceEndArrows,ForceEndArrows=c.ForceStartArrows};SetPresetComponent(road,source.HasCrossing,c);}
   if((mask&8)!=0){var paving=new List<PavingChoice>();if(exact)paving.AddRange(source.Paving);else foreach(var r in PavingRegions(road)){
    PavingChoice? best=null;float distance=float.MaxValue;foreach(var p in source.Paving){float min=reverse?-p.Max:p.Min,max=reverse?-p.Min:p.Max;float x=(min+max)*.5f,y=(r.Min+r.Max)*.5f;if(p.Kind!=r.Kind||math.sign(x)!=math.sign(y))continue;
     // Equal road types must preserve the selected footprint, not spread a
     // sidewalk swatch to every same-side empty region of a Road Builder road.
     if(compatible&&(math.abs(min-r.Min)>.05f||math.abs(max-r.Max)>.05f))continue;
     if(!compatible&&(max/source.Width<=r.Min/math.max(1,width)||min/source.Width>=r.Max/math.max(1,width)))continue;
     float d=math.abs(x/source.Width-y/math.max(1,width));if(d<distance){distance=d;best=p;}}
    if(best.HasValue)paving.Add(new PavingChoice{Section=r.Section,Kind=r.Kind,Min=r.Min,Max=r.Max,Style=best.Value.Style,Surface=best.Value.Surface,WorldLocked=best.Value.WorldLocked});
   }SetPresetBuffer(road,paving);pavingActive=true;}
   if((mask&16)!=0){var curbs=new List<CurbChoice>();var gutters=new List<GutterChoice>();if(exact||compatible){
    foreach(var c in source.Curbs)curbs.Add(new CurbChoice{Kind=c.Kind,Min=reverse&&!exact?-c.Max:c.Min,Max=reverse&&!exact?-c.Min:c.Max});
    foreach(var c in source.Gutters)gutters.Add(new GutterChoice{Kind=c.Kind,Style=c.Style,Min=reverse&&!exact?-c.Max:c.Min,Max=reverse&&!exact?-c.Min:c.Max});
   }else foreach(var r in PavingRegions(road)){
    float side=math.sign(r.Min+r.Max)*(reverse?-1:1);foreach(var c in source.Curbs)if(c.Kind==r.Kind&&math.sign(c.Min+c.Max)==side){CurbLimits(r,out float min,out float max);curbs.Add(new CurbChoice{Kind=r.Kind,Min=min,Max=max});break;}
    foreach(var c in source.Gutters)if(c.Kind==r.Kind&&math.sign(c.Min+c.Max)==side){GutterLimits(r,out float min,out float max);gutters.Add(new GutterChoice{Kind=r.Kind,Style=c.Style,Min=min,Max=max});break;}
   }SetPresetBuffer(road,curbs);SetPresetBuffer(road,gutters);EnqueueCurb(road);}
   if((mask&32)!=0){SetPresetComponent(road,source.HasApproach,source.Approach);var u=source.UTurn;if(reverse){u.Position=1-u.Position;u.Reverse=!u.Reverse;}SetPresetComponent(road,source.HasUTurn&&(exact||ManualUTurnAllowed(road)),u);ReleaseApproach(road);approachPending.Add(road);}
   if((mask&64)!=0){if(compatible){var manual=new List<ManualDecalChoice>();foreach(var value in source.Manual){var c=value;if(c.Kind==ManualDecalChoice.Modular)c.Symbol=ModularSignSpec.Normalize(c.Symbol);if(reverse){c.T=1-c.T;c.Offset=-c.Offset;c.SignAlong=-c.SignAlong;c.Reverse=!c.Reverse;}manual.Add(c);}SetPresetBuffer(road,manual);manualDirty.Add(road);}else presetSkipped++;}
   var ends=EntityManager.GetComponentData<Edge>(road);foreach(var owner in new[]{road,ends.m_Start,ends.m_End}){
    if((mask&1)!=0)EnqueueEdgeOnly(owner);if((mask&(2|32))!=0)EnqueueCenterOnly(owner);if((mask&4)!=0)EnqueueCrossOnly(owner);if((mask&(8|16))!=0)EnqueuePaving(owner);
   }
   if((mask&4)!=0){RefreshCrosswalkApproach(road);QueueBoundaryGuides(road);}
   if((mask&32)!=0&&records.TryGetValue(road,out var full)&&full.FullMarkings)EnqueueMarkings(road);
   crossingPlans.Clear();crossingSizes.Clear();crossingTrafficPlans.Clear();InvalidateToolPreview();
  }}
 }
}

