namespace RoadStyleIntoKorea {
 // State only: no ECS mutation or forced system updates from loading callbacks.
 internal sealed class CityLoadGate {
  internal bool Held {get;private set;}
  internal bool Deserialized {get;private set;}
  internal bool Started {get;private set;}
  internal bool Attempted {get;private set;}
  internal float BeganAt {get;private set;}
  internal float DeserializedAt {get;private set;}
  int settledFrames;
  internal void Reset(){Held=Deserialized=Started=Attempted=false;settledFrames=0;BeganAt=DeserializedAt=0;}
  internal void Begin(float now){Reset();Held=true;BeganAt=now;}
  internal void Loaded(float now){if(Held){Deserialized=true;DeserializedAt=now;}}
  internal bool UseLoadingLimits(bool cityLoading,bool engineLoading)=>Held&&Started&&cityLoading&&engineLoading;
  internal bool AwaitingNative=>Held&&Deserialized&&!Attempted;
  internal bool CanStart(bool nativeReady)=>AwaitingNative&&nativeReady;
  internal void Start(){if(!Held||!Deserialized||Attempted)return;Attempted=Started=true;}
  internal string Check(float now,bool settled){
   if(!Held)return null;
   if(Started&&settled){if(++settledFrames>=2)return "settled";}else settledFrames=0;
   if(now-BeganAt>=180)return "timeout";
   if(Deserialized&&!Started&&now-DeserializedAt>=120)return "native-not-ready";
   return null;
  }
  internal void Release(){Held=false;settledFrames=0;}
 }
}
