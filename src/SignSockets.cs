using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
using SubObject=Game.Objects.SubObject;
using Transform=Game.Objects.Transform;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  // Socket origin is on the front surface of the 114.3 mm reference pole.
  const float SocketRadius=.05715f;
  const float SocketReach=2.5f;
  const float SocketMatch=1.25f;
  struct SocketAnchor {
   internal ManualDecalChoice Choice;
   internal Entity Host,Piece;
   internal float3 Position;
   internal float2 Span;
   internal bool Overridden;
  }

  internal struct SocketPick {
   internal Entity Road,Host;
   internal float3 Base,Travel;
   internal bool Wall;
   internal float Height,PointerHeight,Distance,Miss;
  }

  bool TrafficSignal(Entity obj)=>EntityManager.HasComponent<Game.Objects.TrafficLight>(obj)||
   EntityManager.HasComponent<TrafficLightData>(Prefab(obj));

  // A native signal can be hidden while either or both TLIK poles are visible.
  // Resolve the displays before filtering visibility, with no per-hover lists.
  struct SocketSupports {
   internal Entity Source,Near,Far;
   int index;
   public SocketSupports GetEnumerator()=>this;
   public Entity Current=>index==1?Source:index==2?Near:Far;
   public bool MoveNext(){
    while(++index<=3)if(Current!=Entity.Null)return true;
    return false;
   }
  }
  bool OwnedDisplay(Entity obj,Entity owner)=>Live(obj)&&EntityManager.HasComponent<Game.Common.Owner>(obj)&&
   EntityManager.GetComponentData<Game.Common.Owner>(obj).m_Owner==owner;
  SocketSupports Supports(Entity owner,Entity source){
   var result=new SocketSupports{Source=source};
   if(Live(source)&&TrafficSignal(source)){
    SignalDisplays(source,out var near,out var far);
    if(OwnedDisplay(near,owner))result.Near=near;
    if(OwnedDisplay(far,owner))result.Far=far;
   }
   return result;
  }

  float SocketFront(Entity host){
   if(host==Entity.Null||!TrafficSignal(host))return SocketRadius;
   // Both the imported prefab names and the mesh names occur in TLIK.
   var name=assets.Name(Prefab(host));
   return name.StartsWith("CSKR",System.StringComparison.Ordinal)&&
    (name.StartsWith("CSKRTL",System.StringComparison.Ordinal)||name.Contains("TrafficLightCar")) ? .096f : SocketRadius;
  }

  bool SocketPosition(Entity obj,out float3 position){
   position=default;
   if(!Live(obj)||EntityManager.HasComponent<Game.Tools.Hidden>(obj)||
      EntityManager.HasComponent<GeneratedPaint>(obj)||!EntityManager.HasComponent<Transform>(obj))return false;
   if(TrafficSignal(obj)){
    var prefab=Prefab(obj);
    if(assets.Name(prefab).EndsWith("HeadOnly",System.StringComparison.Ordinal))return false;
    if(EntityManager.HasComponent<ObjectGeometryData>(prefab)){
     var bounds=EntityManager.GetComponentData<ObjectGeometryData>(prefab).m_Bounds;
     if(bounds.min.y>.35f||math.any(bounds.min.xz>.05f)||math.any(bounds.max.xz<-.05f))return false;
    }
    if(SocketTop(obj)<1.5f)return false;
   }else if(!EntityManager.HasComponent<Game.Objects.StreetLight>(obj)&&
      !EntityManager.HasComponent<StreetLightData>(Prefab(obj)))return false;
   position=EntityManager.GetComponentData<Transform>(obj).m_Position;
   return math.all(math.isfinite(position));
  }

  float SocketTop(Entity obj){
   var prefab=Prefab(obj);
   if(EntityManager.HasComponent<ObjectGeometryData>(prefab)){
    float top=EntityManager.GetComponentData<ObjectGeometryData>(prefab).m_Bounds.max.y;
    if(math.isfinite(top)&&top>.3f)return math.min(64,top);
   }
   // Some custom lights have only child meshes. Rotate their local Y extents
   // into the prefab frame, without scanning individual mesh vertices.
   float highest=0;
   if(EntityManager.HasBuffer<SubMesh>(prefab))foreach(var part in EntityManager.GetBuffer<SubMesh>(prefab,true)){
    if(!EntityManager.HasComponent<MeshData>(part.m_SubMesh))continue;
    var box=EntityManager.GetComponentData<MeshData>(part.m_SubMesh).m_Bounds;
    var up=math.rotate(math.inverse(part.m_Rotation),new float3(0,1,0));
    float y=part.m_Position.y+math.dot(up,math.select(box.min,box.max,up>=0));
    if(math.isfinite(y))highest=math.max(highest,y);
   }
   return math.min(64,highest);
  }

  // The nearest point on the upright pole to the pointer ray is independent
  // of where that ray eventually hits the road or terrain behind the pole.
  internal static bool PoleHit(Line3.Segment ray,float3 origin,float top,float tolerance,
    out float height,out float distance,out float miss){
   height=distance=miss=0;
   float3 span=ray.b-ray.a;
   float flat=math.lengthsq(span.xz);
   if(!(top>.3f)||!math.all(math.isfinite(span))||!math.all(math.isfinite(origin))||
      flat<.000001f||flat<math.lengthsq(span)*.0001f)return false;
   float t=math.dot(origin.xz-ray.a.xz,span.xz)/flat;
   if(t<0||t>1)return false;
   var p=ray.a+span*t;
   height=p.y-origin.y;
   miss=math.distance(p.xz,origin.xz);
   distance=t*math.length(span);
   return miss<=tolerance&&height>=-.08f&&height<=top+.08f;
  }

  internal float VisibleSocketDistance(Entity hit,Line3.Segment ray,float visible){
   // A broad lamp head can register a static hit in front of its own pole.
   if(SocketPosition(hit,out var p)&&PoleHit(ray,p,SocketTop(hit),.35f,out _,out float d,out _))
    return math.max(visible,d);
   return visible;
  }

  const float SocketClearance=.02f;
  const float SocketEditBand=.08f;
  // The socket straps can extend below the shorter auxiliary panels.
  internal static float2 SocketSpan(int spec,float height){
   int aux=(spec>>8)&255;
   float bottom=ModularPanelSpacing.Bottom(spec);
   float upper=ModularPanelSpacing.Top(spec);
   float lower=aux==0?bottom:ModularPanelSpacing.Drop(spec)+math.max(.13f,ModularPanelSpacing.Extra(spec));
   return new float2(height-lower,height+upper);
  }
  internal static bool SocketOverlap(float2 a,float2 b)=>
   math.max(a.x-b.y,b.x-a.y)<SocketClearance-.00001f;

  internal static float FitSocketHeight(int spec,float requested,float top){
   float min=.02f-SocketSpan(spec,0).x;
   float max=top-.13f;
   return max<min?0:math.clamp(requested,min,max);
  }

  // Resolve at hover and again at commit. Only a hit on the main-panel centre
  // edits an existing sign. A near miss must not remove a neighbouring sign.
  bool SocketSlot(Entity road,Entity host,float3 pos,float pointer,float desired,int spec,bool reset,
    out ManualDecalChoice old,out float height){
   old=default;
   float top=SocketTop(host);
   height=top>0?FitSocketHeight(spec,desired,top):desired;
   if(!EntityManager.HasBuffer<ManualDecalChoice>(road))return !reset&&height>0;
   var entries=EntityManager.GetBuffer<ManualDecalChoice>(road,true);
   float nearest=float.MaxValue;
   int selected=-1;
   for(int i=0;i<entries.Length;i++){
    var c=entries[i];
    if(c.Kind!=ManualDecalChoice.Modular||ModularSignSpec.Mount(c.Symbol)!=1)continue;
    float h=top>0?FitSocketHeight(c.Symbol,c.SocketHeight,top):c.SocketHeight;
    if(h<=0)continue;
    float d=math.abs(pointer-h);
    var span=SocketSpan(c.Symbol,h);
    if(reset?(pointer<span.x-SocketClearance*.5f||pointer>span.y+SocketClearance*.5f):d>SocketEditBand)continue;
    if(d>=nearest||!OnSocket(road,c,host,pos))continue;
    nearest=d;old=c;selected=i;
    height=reset||top<=0?h:FitSocketHeight(spec,h,top);
   }
   if(reset)return selected>=0;
   if(height<=0)return false;
   return SocketSpace(road,host,pos,top,SocketSpan(spec,height),selected);
  }

  bool SocketSpace(Entity road,Entity host,float3 pos,float top,float2 candidate,int selected=-1){
   if(!EntityManager.HasBuffer<ManualDecalChoice>(road))return true;
   var entries=EntityManager.GetBuffer<ManualDecalChoice>(road,true);
   for(int i=0;i<entries.Length;i++){
    if(i==selected)continue;
    var c=entries[i];
    if(c.Kind!=ManualDecalChoice.Modular||ModularSignSpec.Mount(c.Symbol)!=1)continue;
    float h=top>0?FitSocketHeight(c.Symbol,c.SocketHeight,top):c.SocketHeight;
    if(h>0&&SocketOverlap(candidate,SocketSpan(c.Symbol,h))&&OnSocket(road,c,host,pos))return false;
   }
   return true;
  }

  bool OnSocket(Entity road,ManualDecalChoice c,Entity host,float3 pos){
   if(c.Kind!=ManualDecalChoice.Modular||ModularSignSpec.Mount(c.Symbol)!=1)return false;
   ManualPose(road,c,out var saved,out _);
   return math.distancesq(saved.xz,pos.xz)<SocketMatch*SocketMatch&&SocketHost(road,saved,SocketMatch,out _)==host;
  }

  void ConsiderSocketOwner(Entity owner,Line3.Segment ray,float tolerance,ref SocketPick pick){
   if(!Live(owner)||!EntityManager.HasBuffer<SubObject>(owner))return;
   bool node=EntityManager.HasComponent<Node>(owner);
   if(!node&&!IsRoad(owner))return;
   foreach(var entry in EntityManager.GetBuffer<SubObject>(owner,true))
   foreach(var obj in Supports(owner,entry.m_SubObject)){
    if(!SocketPosition(obj,out var p))continue;
    float top=SocketTop(obj);
    if(!PoleHit(ray,p,top,tolerance,out float height,out float distance,out float miss))continue;
    // Prefer a direct hit over a near miss, then the closest visible pole.
    if(pick.Host!=Entity.Null){
     bool direct=miss<=.1f,previous=pick.Miss<=.1f;
     if(!direct&&previous)continue;
     if(direct==previous&&(direct?distance>=pick.Distance:miss>=pick.Miss))continue;
    }
    var road=node?SignNodeRoad(owner,p):owner;
    if(!IsRoad(road)||InvisibleStyleEdge(road)||!EntityManager.HasComponent<EdgeGeometry>(road))continue;
    float pointerHeight=height;
    // The ray can cross from a wide to a narrow road. Do not reject a pole
    // using the previous hover size. SocketSlot rechecks the final interval.
    int probe=CurrentSize==0?ModularSelection&~ModularSignSpec.Large:ModularSelection;
    height=FitSocketHeight(probe,height,top);
    if(height<=0)continue;
    pick=new SocketPick{Road=road,Host=obj,Base=p,Height=height,PointerHeight=pointerHeight,Distance=distance,Miss=miss};
   }
  }

  internal bool NetworkPole(Entity target,out Entity road,out float3 foot){
   road=Entity.Null;foot=default;
   if(!SocketPosition(target,out var p)||!EntityManager.HasComponent<Game.Common.Owner>(target))return false;
   var owner=EntityManager.GetComponentData<Game.Common.Owner>(target).m_Owner;
   road=IsRoad(owner)?owner:EntityManager.HasComponent<Node>(owner)?SignNodeRoad(owner,p):Entity.Null;
   if(road==Entity.Null||SocketHost(road,p,SocketMatch,out foot)!=target)return false;
   return true;
  }

  // Limit picking to the actual network's subobjects. Do not create, tag or
  // hide the streetlight itself. A host may be regenerated on load or upgrade.
  Entity SocketHost(Entity road,float3 hit,float radius,out float3 position)=>
   SocketHost(road,hit,radius,out position,false,out _);

  // At a corner the cursor and the pole can be closest to different approaches.
  // Choose the road at the pole, as for Ctrl picking and saved attachments.
  internal Entity SocketApproach(Entity road,float3 hit){
   if(!IsRoad(road))return road;
   SocketHost(road,hit,SocketReach,out _,true,out var approach);
   return approach;
  }

  Entity SocketHost(Entity road,float3 hit,float radius,out float3 position,bool adjacent,out Entity approach){
   Entity selected=road;
   Entity best=Entity.Null;
   float3 result=hit;
   float distance=radius*radius;
   void Search(Entity owner){
    if(!Live(owner)||!EntityManager.HasBuffer<SubObject>(owner))return;
    foreach(var entry in EntityManager.GetBuffer<SubObject>(owner,true))
    foreach(var obj in Supports(owner,entry.m_SubObject)){
     if(!SocketPosition(obj,out var p))continue;
     var d=math.distancesq(hit.xz,p.xz);
     if(d>=distance||math.abs(p.y-hit.y)>1.5f)continue;
     // A node can be reached from several approaches. Assign its lights to
     // the same road regardless of which raycast hit led here.
     var candidate=owner==road?road:SignNodeRoad(owner,p);
     if(candidate==Entity.Null||(!adjacent&&candidate!=road))continue;
     selected=candidate;
     distance=d;best=obj;result=p;
    }
   }
   Search(road);
   if(EntityManager.HasComponent<Edge>(road)){
    var edge=EntityManager.GetComponentData<Edge>(road);
    Search(edge.m_Start);
    if(edge.m_End!=edge.m_Start)Search(edge.m_End);
   }
   approach=selected;position=result;
   return best;
  }

  bool SocketChanged(Entity road,List<SocketAnchor> sockets){
   for(int i=0;i<sockets.Count;i++){
    var anchor=sockets[i];
    ManualPose(road,anchor.Choice,out var saved,out _);
    var host=SocketHost(road,saved,SocketMatch,out var now);
    if(host!=anchor.Host||host!=Entity.Null&&math.distancesq(now,anchor.Position)>.0001f){
     TestTrace.Event("SOCKET_HOST",$"road={road} old={anchor.Host} new={host} oldLive={Live(anchor.Host)} oldHidden={anchor.Host!=Entity.Null&&Live(anchor.Host)&&EntityManager.HasComponent<Game.Tools.Hidden>(anchor.Host)}");
     return true;
    }
    bool overridden=host!=Entity.Null&&EntityManager.HasComponent<Game.Common.Overridden>(host);
    if(overridden&&anchor.Piece!=Entity.Null)QueuePaintRegistration(host);
    if(overridden!=anchor.Overridden){
     anchor.Overridden=overridden;sockets[i]=anchor;
     TestTrace.Event("SOCKET_VISIBILITY",$"road={road} host={host} overridden={overridden}");
    }
   }
   return false;
  }
 }
}
