using System;
using System.Collections.Generic;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 internal static class AutomaticSignPolicy {
  internal static bool Junction(CompositionFlags flags)=>(flags.m_General&(CompositionFlags.General.Intersection|CompositionFlags.General.Roundabout))!=0;
  // Same side test as LaneSystem on the approach's node composition.
  internal static List<string> Panels(CompositionFlags flags,bool invertedLane,bool entersNode,
    bool leavesNode,bool junction,bool roundabout,int speed,bool speedFallback,bool oneWayJunction=false){
   var names=new List<string>();
   bool left=((flags.m_General&CompositionFlags.General.Invert)!=0)!=invertedLane;
   var rules=left?flags.m_Left:flags.m_Right;
   if(entersNode&&junction){
    if((rules&CompositionFlags.Side.ForbidLeftTurn)!=0)names.Add("CSKRReg214");
    if((rules&CompositionFlags.Side.ForbidRightTurn)!=0)names.Add("CSKRReg213");
    if((rules&CompositionFlags.Side.ForbidStraight)!=0)names.Add("CSKRReg212");
    if((flags.m_General&CompositionFlags.General.AllWayStop)!=0)names.Add("CSKRReg227");
    else if(roundabout)names.Add("CSKRWarning109");
    else if((flags.m_General&CompositionFlags.General.TrafficLights)!=0)names.Add("CSKRWarning125");
   }
   if(entersNode!=leavesNode&&oneWayJunction)
    names.Add(entersNode?"CSKRReg211":"CSKRDir328");
   if(leavesNode&&speed>0&&(junction||speedFallback)&&names.Count==0)names.Add("CSKRSpeedLimitPanel"+speed);
   return names;
  }
 }
 public partial class StyleSystem {
  // A span boundary, a lane-count change and a motorway ramp may all
  // have a node. Look for a crossing approach, not just an intersection bit.
  bool OneWaySignJunction(Entity road,Entity node,float3 axis,bool highway,bool roundabout,CompositionFlags flags){
   if(roundabout)return true;
   if(!EntityManager.HasBuffer<ConnectedEdge>(node))return false;
   var links=EntityManager.GetBuffer<ConnectedEdge>(node,true);
   if(links.Length<3)return false;
   int arms=0;
   bool incoming=false,crossStreet=false;
   var along=math.normalizesafe(axis.xz);
   Entity first=Entity.Null;
   foreach(var link in links){
    var other=link.m_Edge;
    if(other==road||other==first||!IsRoad(other)||InvisibleStyleEdge(other)||!EntityManager.HasComponent<Curve>(other))continue;
    var ends=EntityManager.GetComponentData<Edge>(other);
    if(ends.m_Start==ends.m_End||(ends.m_Start!=node&&ends.m_End!=node))continue;
    bool atEnd=ends.m_End==node;
    var profile=AdviceProfile(other,atEnd);
    if(profile.Forward==0&&profile.Opposing==0)continue;
    var outward=math.normalizesafe(Geometry.Tangent(CurveOf(other),atEnd?1:0).xz);
    if(!math.all(math.isfinite(outward))||math.lengthsq(outward)<.5f)continue;
    if(arms==0)first=other;
    arms++;
    // A one-way exit with only outbound connections has no driver to warn.
    incoming|=profile.Opposing>0;
    // A flared one-way ramp is often oblique. A two-way cross street
    // or a controlled junction is stronger evidence on a highway template.
    bool ramp=highway&&(profile.Forward==0||profile.Opposing==0);
    crossStreet|=math.abs(math.dot(along,outward))<(ramp?.5f:.8f);
   }
   if(arms<2||!incoming)return false;
   var g=flags.m_General;
   bool controlled=(g&(CompositionFlags.General.AllWayStop|CompositionFlags.General.Crosswalk))!=0||
    (g&CompositionFlags.General.RemoveTrafficLights)==0&&
    ((g&CompositionFlags.General.TrafficLights)!=0||EntityManager.HasComponent<TrafficLights>(node));
   return crossStreet||controlled||(!highway&&(g&CompositionFlags.General.Intersection)!=0);
  }

  void ApplyTrafficSigns(Entity road,Entity onlyNode,bool speedFallback,bool upgrading=false){
   if(!S.AutoTrafficSigns||!StyleRoad(road)||!CachedAssetsReady()||!RoadSignReady("CSKRSignMountPost")||
     !RoadSignReady("CSKRSignMountRail")||!EntityManager.HasComponent<Composition>(road)||
     !EntityManager.HasComponent<EdgeGeometry>(road)||!EntityManager.HasComponent<Curve>(road))return;
   var shape=EntityManager.GetComponentData<EdgeGeometry>(road);
   var composition=EntityManager.GetComponentData<Composition>(road);
   bool highway=HighwayRoad(road);
   bool elevated=EntityManager.HasComponent<NetCompositionData>(composition.m_Edge)&&
    (EntityManager.GetComponentData<NetCompositionData>(composition.m_Edge).m_Flags.m_General&CompositionFlags.General.Elevated)!=0;
   var layout=BuildSignRoad(road,shape,highway||elevated);
   if(layout.Drives.Count==0||layout.Axis.Length<5)return;
   var ends=EntityManager.GetComponentData<Edge>(road);
   Geometry.Route leftRim=null,rightRim=null;
   var kept=new List<ManualDecalChoice>();var previous=new List<ManualDecalChoice>();
   if(EntityManager.HasBuffer<ManualDecalChoice>(road)){
    foreach(var c in EntityManager.GetBuffer<ManualDecalChoice>(road,true)){
     if(c.Kind==ManualDecalChoice.Modular&&c.AutomaticSign&&
        (onlyNode==Entity.Null||onlyNode==(c.T<.5f?ends.m_Start:ends.m_End)))previous.Add(c);
     else kept.Add(c);
    }
   }
   // Recheck after the debounce window. A manual edit or deletion takes priority.
   if(upgrading&&previous.Count==0)return;
   int retained=kept.Count;
   for(int i=0;i<2;i++){
    bool start=i==0;var node=start?ends.m_Start:ends.m_End;
    if(onlyNode!=Entity.Null&&node!=onlyNode)continue;
    var cp=start?composition.m_StartNode:composition.m_EndNode;
    if(!SafeNode(node)||!EntityManager.HasComponent<NetCompositionData>(cp))return;
    var flags=EntityManager.GetComponentData<NetCompositionData>(cp).m_Flags;
    bool junction=AutomaticSignPolicy.Junction(flags);
    bool enters=false,leaves=false,inverted=false,laneHighway=false;
    int speed=0;
    var axis=layout.Axis;
    var endpoint=start?axis.Curve.a:axis.Curve.d;
    var direction=Geometry.Tangent(axis.Curve,start?0:1);
    foreach(var drive in layout.Drives){
     drive.Arc.Nearest(endpoint,out _,out var travel);
     var lane=EntityManager.GetComponentData<Game.Net.CarLane>(drive.Entity);
     laneHighway|=(lane.m_Flags&CarLaneFlags.Highway)!=0;
     bool both=(lane.m_Flags&CarLaneFlags.Twoway)!=0;
     bool incoming=(math.dot(travel,direction)<0)==start;
     if(incoming||both){enters=true;inverted=(lane.m_Flags&CarLaneFlags.Invert)!=0;}
     if(!incoming||both){
      leaves=true;int limit=RoadSignPolicy.LaneKmh(lane.m_DefaultSpeedLimit);
      if(limit>0)speed=speed==0||speed==limit?limit:-1;
     }
    }
    if(leaves&&speed==0)speed=RoadKmh(road);
    bool roundabout=(flags.m_General&CompositionFlags.General.Roundabout)!=0||RoundaboutNode(node);
    bool oneWay=enters!=leaves&&OneWaySignJunction(road,node,direction,highway||laneHighway,roundabout,flags);
    var panels=AutomaticSignPolicy.Panels(flags,inverted,enters,leaves,junction,roundabout,speed,speedFallback,oneWay);
    int incomingSlot=0,outgoingSlot=0;
    foreach(var name in panels){
     int panel=Array.IndexOf(ModularSignCatalog.Names,name);
     if(panel<=0)continue;
     bool outgoing=name=="CSKRDir328"||name=="CSKRReg211"||name.StartsWith("CSKRSpeedLimitPanel",StringComparison.Ordinal);
     bool reverse=outgoing?!start:start;
     // Re-evaluate automatic panels against the new carriageway, independently of the tool.
     int size=upgrading?RoadSize(layout,reverse):SizeFlag(RoadSize(layout,reverse));
     bool saved=false;
     if(!upgrading)foreach(var prior in previous)if((prior.T<.5f)==start&&(prior.Symbol&255)==panel){
      size=prior.Symbol&ModularSignSpec.Large;saved=true;break;
     }
     if(!saved&&(upgrading||ModularSizeMode==0)&&!RoadSignReady(ModularSignSpec.Panels(size)[panel]))size^=ModularSignSpec.Large;
     if(!RoadSignReady(ModularSignSpec.Panels(size)[panel])){
      // Keep an already saved selection while its panel asset is unavailable.
      foreach(var old in previous)
       if((old.T<.5f)==start&&(old.Symbol&255)==panel){
        kept.Add(old);
        // A retained panel still owns a slot. Otherwise the next valid
        // restriction is tested at the same position and disappears.
        if(outgoing)outgoingSlot++;else incomingSlot++;
       }
      continue;
     }
     int slot=outgoing?outgoingSlot++:incomingSlot++;
     float3 point;
     if(highway||laneHighway||elevated||!(reverse?layout.LeftWalk:layout.RightWalk)){
      // Never fall back to an inner shoulder when the deck rim is unusable.
      var rim=reverse?(leftRim??(leftRim=ChevronRoute(shape,false))):(rightRim??(rightRim=ChevronRoute(shape,true)));
      if(!TrySignRim(layout,rim,start,reverse,slot,out point))continue;
     }else if(!TrySignVerge(layout,start,reverse,slot,out point))continue;
     var sign=layout.At(point,reverse,panel|size);
     sign.AutomaticSign=true;
     bool blocked=false;
     foreach(var c in kept){
      if(c.Kind!=ManualDecalChoice.Modular)continue;
      ManualPose(road,c,out var pos,out _);
      float clearance=(c.Symbol&255)==panel&&c.Reverse==reverse?6:1.6f;
      if(math.distancesq(pos,point)<clearance*clearance){blocked=true;break;}
     }
     if(!blocked)kept.Add(sign);
    }
   }
   if(previous.Count==kept.Count-retained){
    bool same=true;
    for(int i=0;i<previous.Count;i++){
     var a=previous[i];var b=kept[retained+i];
     if(a.Symbol!=b.Symbol||a.Reverse!=b.Reverse||a.T!=b.T||a.Offset!=b.Offset||a.Height!=b.Height||a.SignAlong!=b.SignAlong){same=false;break;}
    }
    if(same)return;
   }
   if(!EntityManager.HasBuffer<ManualDecalChoice>(road))EntityManager.AddBuffer<ManualDecalChoice>(road);
   var buffer=EntityManager.GetBuffer<ManualDecalChoice>(road);
   buffer.Clear();foreach(var c in kept)buffer.Add(c);
   if(!upgrading){MarkUserWork(road);manualDirty.Add(road);targetedActive=true;}
  }
  static bool TrySignRim(SignRoad layout,Geometry.Route rim,bool start,bool reverse,int slot,out float3 point){
   point=default;
   if(rim==null)return false;
   float distance=math.min(3,rim.Length*.25f)+slot*2.5f;
   if(distance>=rim.Length*.5f)return false;
   point=rim.At(start?distance:rim.Length-distance);
   if(!math.all(math.isfinite(point)))return false;
   var axis=layout.Axis;
   float t=axis.Nearest(point);
   if((t<.5f)!=start)return false;
   var travel=Geometry.Tangent(axis.Curve,t)*(reverse?-1:1);
   return math.dot(point-Geometry.Position(axis.Curve,t),Geometry.Left(travel))<0&&layout.ClearOfTraffic(point,false);
  }

  static bool TrySignVerge(SignRoad layout,bool start,bool reverse,int slot,out float3 point){
   point=default;
   float best=float.MaxValue;
   var axis=layout.Axis;
   var end=start?axis.Curve.a:axis.Curve.d;
   foreach(var path in layout.Paths){
    if(path.Center)continue;
    var arc=path.Arc;
    float distance=math.min(3,arc.Length*.5f)+slot*2.5f;
    if(distance>arc.Length-.3f)continue;
    var candidate=arc.At(start?distance:arc.Length-distance);
    float t=axis.Nearest(candidate);
    if((t<.5f)!=start)continue;
    var travel=Geometry.Tangent(axis.Curve,t)*(reverse?-1:1);
    float side=math.dot(candidate-Geometry.Position(axis.Curve,t),Geometry.Left(travel));
    if(side>=0||!layout.ClearOfTraffic(candidate,false))continue;
    float cost=math.distance(candidate,end)+(path.Outer?10:0);
    if(cost<best){best=cost;point=candidate;}
   }
   return best<float.MaxValue;
  }
 }
}
