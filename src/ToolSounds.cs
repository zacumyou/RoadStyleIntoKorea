using Game.Prefabs;
using Unity.Entities;
using Unity.Jobs;
using UnityEngine;
namespace RoadStyleIntoKorea {
 internal enum StyleSound { Start, Point, Build, Place, Remove, Cancel, Select }
 public partial class StyleSystem {
  EntityQuery toolSounds;bool toolSoundsCreated,soundScope,soundQueued,soundFailed;
  int lastSoundFrame=-1;float lastSoundTime=-1;
  internal struct SoundSnapshot {internal int Commands;internal bool Started,Editing,LinePending;}
  int SoundCommandCount=>localStyleCommands.Count+guideCommands.Count+dragStyleCommands.Count;
  internal SoundSnapshot BeginToolSound(){
   soundScope=true;soundQueued=false;
   return new SoundSnapshot{Commands=SoundCommandCount,Started=lineStarted||guideStarted,Editing=lineDragIndex>=0,LinePending=lineMutationPending};
  }
  void NoteToolSoundWork(){if(soundScope)soundQueued=true;}
  internal void EndToolSound(SoundSnapshot before,bool completed,bool reset,bool remove,bool dragStarted,bool dragCancelled,bool place){
   bool accepted=soundQueued||SoundCommandCount>before.Commands;soundScope=false;soundQueued=false;
   if(!completed)return;
   // Free-line safety and capacity checks run in the queued mutation. That
   // transaction supplies its cue only after accepting the actual geometry.
   if(!before.LinePending&&lineMutationPending)return;
   if(accepted)PlayStyleSound(remove?StyleSound.Remove:place?StyleSound.Place:StyleSound.Build);
   else if(reset&&(before.Started||before.Editing||dragCancelled))PlayStyleSound(StyleSound.Cancel);
   else if(!before.Started&&(lineStarted||guideStarted)||dragStarted)PlayStyleSound(StyleSound.Start);
   else if(!before.Editing&&lineDragIndex>=0)PlayStyleSound(StyleSound.Point);
  }
  internal void PlayStyleSound(StyleSound kind){
   // One cue per accepted user gesture, never per generated lane or load job.
   // Use the game's audio manager so the user's UI audio volume/mute is honored.
   int frame=UnityEngine.Time.frameCount;float now=UnityEngine.Time.realtimeSinceStartup;
   if(soundFailed||lastSoundFrame==frame||now-lastSoundTime<.06f||!Application.isFocused)return;
   try{
    if(!toolSoundsCreated){toolSounds=GetEntityQuery(ComponentType.ReadOnly<ToolUXSoundSettingsData>());toolSoundsCreated=true;}
    if(toolSounds.CalculateEntityCount()!=1)return;
    var audio=World.GetExistingSystemManaged<Game.Audio.AudioManager>();if(audio==null)return;
    var data=toolSounds.GetSingleton<ToolUXSoundSettingsData>();
    Entity clip=kind==StyleSound.Start?data.m_NetStartSound:kind==StyleSound.Point?data.m_NetNodeSound:
     kind==StyleSound.Remove?data.m_PropPlantBulldozeSound:kind==StyleSound.Cancel?data.m_NetCancelSound:
     kind==StyleSound.Select?data.m_SelectEntitySound:kind==StyleSound.Place?data.m_PlacePropSound:data.m_NetBuildSound;
    if(clip==Entity.Null||!EntityManager.Exists(clip))return;
    audio.PlayUISound(clip);lastSoundFrame=frame;lastSoundTime=now;
   }catch(System.Exception error){soundFailed=true;TestTrace.Event("SOUND_UNAVAILABLE",error.GetType().Name+": "+error.Message);}
  }
 }
 public partial class EdgeStyleTool {
  protected override JobHandle OnUpdate(JobHandle deps){
   var system=World.GetExistingSystemManaged<StyleSystem>();if(system?.FillInputLocked==true)return deps;var input=Game.Input.InputManager.instance;
   var mouse=UnityEngine.InputSystem.Mouse.current;
   var keyboard=UnityEngine.InputSystem.Keyboard.current;
   bool reset=mouse!=null&&mouse.rightButton.wasPressedThisFrame||keyboard!=null&&keyboard.escapeKey.wasPressedThisFrame;
   bool gesture=mouse!=null&&(mouse.leftButton.wasPressedThisFrame||mouse.leftButton.wasReleasedThisFrame||reset);
   if(system==null||!gesture||!Application.isFocused||!input.controlOverWorld||input.hasInputFieldFocus||input.overlayActive||system.MenuSearchFocused||system.SignSearchFocused)
    return UpdateWithoutSound(deps);
   var before=system.BeginToolSound();bool oldDrag=dragging||presetDragging,completed=false;
   try{var result=UpdateWithoutSound(deps);completed=true;return result;}
   finally{system.EndToolSound(before,completed,reset,IsRemovePaintMode?!reset:reset||(prefab as EdgeToolPrefab)?.RemoveAll==true,!oldDrag&&(dragging||presetDragging),oldDrag&&!dragging&&!presetDragging,ManualDecalKind>0);}
  }
 }
}
