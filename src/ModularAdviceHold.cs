using Unity.Entities;

namespace RoadStyleIntoKorea {
 // Only the panel list is held. Never use its previous speed or position for placement.
 internal sealed class ModularAdviceHold {
  const uint SwitchDelayMs=250;
  Entity current,candidate;
  bool currentReverse,candidateReverse,sampled;
  int since;
  internal string Text {get;private set;}="";
  internal bool Pinned {get;private set;}
  internal int Speed {get;private set;}

  internal void SetPinned(bool value){
   Pinned=value&&Text.Length!=0;
   candidate=Entity.Null;
  }

  // Use the current sample at the deadline. A timer could restore a stale
  // recommendation while the user is already moving over the picker.
  internal bool ShouldRefresh(Entity road,bool reverse,int speed,int now){
   sampled=true;
   Speed=speed;
   if(Pinned)return false;
   if(current!=Entity.Null&&(current!=road||currentReverse!=reverse)){
    if(candidate!=road||candidateReverse!=reverse){
     candidate=road;candidateReverse=reverse;since=now;
     return false;
    }
    if(unchecked((uint)(now-since))<SwitchDelayMs)return false;
   }
   candidate=Entity.Null;
   current=road;currentReverse=reverse;
   return true;
  }

  internal void Publish(string text){
   if(!Pinned&&!string.IsNullOrEmpty(text))Text=text;
  }

  // Every early return (UI focus, world miss, invalid socket) breaks dwell.
  internal void EndFrame(){
   if(!sampled)candidate=Entity.Null;
   sampled=false;
  }

  internal void ClearRoadSpeed(){Speed=0;}

  internal void Reset(){
   current=candidate=Entity.Null;
   sampled=Pinned=false;Speed=0;Text="";
  }
 }
}
