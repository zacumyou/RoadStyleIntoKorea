using System;
using System.Collections.Generic;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
using General=Game.Prefabs.CompositionFlags.General;
using Side=Game.Prefabs.CompositionFlags.Side;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  // Placement hints only. Bulk placement has its own conservative policy.
  const float AdviceRange=80f;
  struct SignProfile {
   internal int Forward,Opposing;
   internal float Left,Right,Width;
   internal bool Bus,Bicycle;
   internal General Features;
  }
  SignProfile AdviceProfile(Entity road,bool reverse){
   var result=new SignProfile{Left=float.MaxValue,Right=float.MinValue};
   if(!EntityManager.HasComponent<Composition>(road))return result;
   var cp=EntityManager.GetComponentData<Composition>(road).m_Edge;
   if(EntityManager.HasComponent<NetCompositionData>(cp)){
    var data=EntityManager.GetComponentData<NetCompositionData>(cp);
    result.Features=data.m_Flags.m_General;
    result.Width=data.m_Width;
   }
   if(!EntityManager.HasBuffer<NetCompositionLane>(cp))return result;
   const LaneFlags skip=LaneFlags.Master|LaneFlags.Secondary|LaneFlags.Parking|LaneFlags.Virtual;
   foreach(var lane in EntityManager.GetBuffer<NetCompositionLane>(cp,true)){
    var flags=lane.m_Flags;
    if((flags&skip)!=0)continue;
    bool both=(flags&LaneFlags.Twoway)!=0;
    bool toward=((flags&LaneFlags.Invert)!=0)==reverse;
    if((flags&LaneFlags.BicyclesOnly)!=0){if(toward||both)result.Bicycle=true;continue;}
    if((flags&LaneFlags.Road)==0||!MotorLanePrefab(lane.m_Lane))continue;
    if(!toward||both)result.Opposing++;
    if(!toward&&!both)continue;
    result.Forward++;
    if((flags&LaneFlags.PublicOnly)!=0&&(flags&LaneFlags.Track)==0)result.Bus=true;
    float x=lane.m_Position.x*(reverse?-1:1);
    result.Left=math.min(result.Left,x);
    result.Right=math.max(result.Right,x);
   }
   return result;
  }

  struct AdviceCurve {
   float2 previous;
   float heading,peak;
   int first;
   internal int Bend;
   internal int Grade;
   internal void Sample(float3 tangent){
    float horizontal=math.length(tangent.xz);
    if(horizontal<.001f)return;
    var dir=tangent.xz/horizontal;
    if(Grade==0&&math.abs(tangent.y)>=horizontal*.03f)Grade=tangent.y>0?116:117;
    if(math.any(previous!=0)&&Bend<113){
     float cross=previous.y*dir.x-previous.x*dir.y;
     heading+=math.degrees(math.atan2(cross,math.dot(previous,dir)));
     // Track the first meaningful turn and the return from its extremum.
     // End-to-end angles alone lose S curves with parallel entry and exit.
     if(first==0&&math.abs(heading)>=2f){
      first=heading>0?1:-1;
      Bend=first>0?111:112;
     }
     if(first!=0){
      peak=math.max(peak,first*heading);
      if(peak-first*heading>=2f)Bend=first>0?113:114;
     }
    }
    previous=dir;
   }
  }

  readonly List<(string Panel,int Score)> adviceOptions=new List<(string,int)>(12);
  readonly List<string> advicePanels=new List<string>(6);
  readonly HashSet<Entity> adviceRoads=new HashSet<Entity>();
  void Suggest(string panel,int score){
   int i=0;
   for(;i<adviceOptions.Count;i++){
    if(adviceOptions[i].Panel!=panel)continue;
    if(adviceOptions[i].Score>=score)return;
    adviceOptions.RemoveAt(i);break;
   }
   i=0;
   while(i<adviceOptions.Count&&adviceOptions[i].Score>=score)i++;
   adviceOptions.Insert(i,(panel,score));
  }

  void SuggestTransition(SignProfile before,SignProfile after,int penalty){
   var entering=after.Features&~before.Features;
   if((entering&General.Tunnel)!=0)Suggest("CSKRWarning138",96-penalty);
   else if((entering&General.Elevated)!=0)Suggest("CSKRWarning138Sub2",84-penalty);
   if((entering&General.WideMedian)!=0)Suggest("CSKRWarning123",88-penalty);
   if((before.Features&~after.Features&General.WideMedian)!=0)Suggest("CSKRWarning124",88-penalty);
   if(before.Forward>0&&after.Forward>0&&before.Opposing==0&&after.Opposing>0)Suggest("CSKRWarning115",89-penalty);
   if(before.Forward>after.Forward&&after.Forward>0){
    float right=before.Right-after.Right,left=after.Left-before.Left;
    if(right>left+.75f)Suggest("CSKRWarning119",95-penalty);
    else if(left>right+.75f)Suggest("CSKRWarning120",95-penalty);
    else Suggest("CSKRWarning118",93-penalty);
   }else if(after.Width>0&&before.Width-after.Width>=2f&&after.Width<before.Width*.88f)
    Suggest("CSKRWarning118",78-penalty);
  }

  bool SuggestControls(Entity road,Entity node,bool reverse,bool inverted,int penalty){
   var flags=default(CompositionFlags);
   if(EntityManager.HasComponent<Composition>(road)){
    var c=EntityManager.GetComponentData<Composition>(road);
    var cp=reverse?c.m_StartNode:c.m_EndNode;
    if(EntityManager.HasComponent<NetCompositionData>(cp))flags=EntityManager.GetComponentData<NetCompositionData>(cp).m_Flags;
   }
   var g=flags.m_General;
   if((g&General.Roundabout)!=0||RoundaboutNode(node)){
    Suggest("CSKRWarning109",102-penalty);
    Suggest("CSKRDir304",80-penalty);
    return false;
   }
   var side=((g&General.Invert)!=0)!=inverted?flags.m_Left:flags.m_Right;
   if((side&Side.ForbidLeftTurn)!=0)Suggest("CSKRReg214",99-penalty);
   if((side&Side.ForbidRightTurn)!=0)Suggest("CSKRReg213",99-penalty);
   if((side&Side.ForbidStraight)!=0)Suggest("CSKRReg212",99-penalty);
   if((g&General.AllWayStop)!=0)Suggest("CSKRReg227",100-penalty);
   bool signal=EntityManager.HasComponent<TrafficLights>(node);
   if((g&General.LevelCrossing)!=0||signal&&(EntityManager.GetComponentData<TrafficLights>(node).m_Flags&TrafficLightFlags.LevelCrossing)!=0)
    Suggest("CSKRWarning110",101-penalty);
   else if((g&General.RemoveTrafficLights)==0&&(signal||(g&General.TrafficLights)!=0))Suggest("CSKRWarning125",95-penalty);
   if((side&Side.RemoveCrosswalk)==0&&((g&General.Crosswalk)!=0||(side&Side.AddCrosswalk)!=0)){
    Suggest("CSKRWarning132",83-penalty);
    Suggest("CSKRDir322",55-penalty);
   }
   return true;
  }

  // Branch directions point away from the junction. Do not follow a branch
  // at an intersection: a right turn into a side street isn't a road bend.
  Entity AdviceExit(Entity road,Entity node,float3 approach,int penalty,out bool reverse,out SignProfile profile){
   reverse=false;profile=default;
   if(!EntityManager.HasBuffer<ConnectedEdge>(node))return Entity.Null;
   int count=0;
   Entity next=Entity.Null;
   float2 forward=math.normalizesafe(approach.xz);
   float2 one=default,two=default;
   bool mergeOne=false,mergeTwo=false;
   foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true)){
    var other=link.m_Edge;
    if(other==road||!IsRoad(other)||InvisibleStyleEdge(other)||!EntityManager.HasComponent<Curve>(other))continue;
    var ends=EntityManager.GetComponentData<Edge>(other);
    if(ends.m_Start!=node&&ends.m_End!=node||ends.m_Start==ends.m_End)continue;
    if(++count>=3){Suggest("CSKRWarning101",90-penalty);return Entity.Null;}
    reverse=ends.m_End==node;
    var dir=math.normalizesafe(Geometry.Tangent(CurveOf(other),reverse?1:0).xz)*(reverse?-1:1);
    var angle=new float2(math.dot(forward,dir),forward.y*dir.x-forward.x*dir.y);
    profile=AdviceProfile(other,reverse);
    bool incoming=profile.Opposing>0&&profile.Forward==0;
    if(count==1){one=angle;mergeOne=incoming;next=other;}
    else {two=angle;mergeTwo=incoming;}
   }
   if(count==1)return profile.Forward==0&&profile.Opposing>0?Entity.Null:next;
   if(count!=2)return Entity.Null;
   bool useOne=one.x>=two.x;
   var main=useOne?one:two;
   var branch=useOne?two:one;
   bool joins=useOne?mergeTwo:mergeOne;
   string panel;
   if(main.x>.72f&&joins&&branch.x<-.15f)panel=branch.y>0?"CSKRWarning107":"CSKRWarning108";
   else if(main.x>.84f&&branch.x<.65f)panel=branch.y>0?"CSKRWarning104":"CSKRWarning105";
   else if(branch.x>.24f&&one.y*two.y<0)panel="CSKRWarning103";
   else panel="CSKRWarning102";
   Suggest(panel,90-penalty);
   return Entity.Null;
  }

  Entity adviceLane,adviceRoad;
  int adviceTick,adviceRevision,adviceSpeed,adviceSize;
  float adviceDistance;
  bool adviceReverse;
  string adviceText;
  string RecommendSigns(Entity road,Geometry.Arc axis,float t,bool reverse,Entity lane,int speed){
   int now=Environment.TickCount;
   float distance=axis.Distance(t);
   int selection=ModularSelection;
   int size=selection&ModularSignSpec.Large;
   int panel=selection&255;
   bool led=(selection&ModularSignSpec.LedFace)!=0||panel==ModularSignSpec.AutoLed||
    (panel<ModularSignCatalog.Names.Length&&ModularSignCatalog.Names[panel].StartsWith("CSKRLED"));
   int variant=size|(led?ModularSignSpec.LedFace:0);
   if(adviceText!=null&&variant==adviceSize&&road==adviceRoad&&lane==adviceLane&&speed==adviceSpeed&&reverse==adviceReverse&&
      toolRevision==adviceRevision&&math.abs(distance-adviceDistance)<1f&&unchecked((uint)(now-adviceTick))<200)return adviceText;
   adviceOptions.Clear();advicePanels.Clear();adviceRoads.Clear();
   var shape=new AdviceCurve();
   var profile=AdviceProfile(road,reverse);
   var flags=EntityManager.GetComponentData<Game.Net.CarLane>(lane).m_Flags;
   if((flags&CarLaneFlags.Stop)!=0)Suggest("CSKRReg227",94);
   else if((flags&CarLaneFlags.Yield)!=0)Suggest("CSKRReg228",90);
   if(profile.Forward>0&&profile.Opposing==0)Suggest("CSKRDir328",70);
   if(profile.Bus||(flags&CarLaneFlags.PublicOnly)!=0)Suggest("CSKRDir330",72);
   if(profile.Bicycle)Suggest("CSKRDir318",68);
   if((flags&CarLaneFlags.Highway)!=0)Suggest("CSKRDir301",65);
   if((profile.Features&General.Tunnel)!=0)Suggest("CSKRWarning138",75);
   else if((profile.Features&General.Elevated)!=0)Suggest("CSKRWarning138Sub2",68);

   float travelled=0;
   var current=road;bool backwards=reverse;
   for(int hop=0;hop<4&&adviceRoads.Add(current);hop++){
    float start=hop==0?distance:backwards?axis.Length:0;
    float remaining=backwards?start:axis.Length-start;
    float scan=math.min(remaining,AdviceRange-travelled);
    int steps=math.max(1,(int)math.ceil(scan/5f));
    int direction=backwards?-1:1;
    for(int i=0;i<=steps;i++){
     float sample=axis.T(start+direction*scan*i/steps);
     shape.Sample(Geometry.Tangent(axis.Curve,sample)*direction);
    }
    if(EntityManager.HasBuffer<ManualDecalChoice>(current)){
     foreach(var choice in EntityManager.GetBuffer<ManualDecalChoice>(current,true)){
      if(choice.Kind!=8)continue;
      float ahead=(axis.Distance(math.saturate(choice.T))-start)*direction;
      if(ahead>=0&&ahead<=scan){Suggest("CSKRWarning129",94-(int)((travelled+ahead)/5));break;}
     }
    }
    if(remaining>scan)break;
    travelled+=scan;
    int penalty=(int)(travelled/5);
    var ends=EntityManager.GetComponentData<Edge>(current);
    var node=backwards?ends.m_Start:ends.m_End;
    if(!Live(node))break;
    if(!SuggestControls(current,node,backwards,hop==0?(flags&CarLaneFlags.Invert)!=0:backwards,penalty))break;
    var next=AdviceExit(current,node,Geometry.Tangent(axis.Curve,backwards?0:1)*direction,penalty,out bool nextReverse,out var after);
    if(next==Entity.Null||adviceRoads.Contains(next))break;
    SuggestTransition(profile,after,penalty);
    if(travelled>=AdviceRange||hop==3)break;
    current=next;profile=after;backwards=nextReverse;
    axis=new Geometry.Arc(CurveOf(current));
    if(axis.Length<.1f||!math.isfinite(axis.Length))break;
   }
   if(shape.Bend!=0)Suggest("CSKRWarning"+shape.Bend,103);
   if(shape.Grade!=0)Suggest("CSKRWarning"+shape.Grade,76);
   foreach(var option in adviceOptions){
    var name=led?ModularSignCatalog.LedName(option.Panel):option.Panel;
    if(RoadSignReady(size==0?name:name+"Size900"))advicePanels.Add(option.Panel);
    if(advicePanels.Count==5)break;
   }
   // The UI also reads the exact speed from this token in auto and LED modes.
   advicePanels.Add("CSKRSpeedLimitPanel"+speed);
   adviceText=string.Join("|",advicePanels);
   adviceSize=variant;adviceRoad=road;adviceLane=lane;adviceSpeed=speed;adviceReverse=reverse;
   adviceDistance=distance;adviceTick=now;adviceRevision=toolRevision;
   return adviceText;
  }
 }
}
