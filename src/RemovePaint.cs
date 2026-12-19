using System.Collections.Generic;
using Colossal.Serialization.Entities;
using Game.Common;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea { 
 // Runtime identity of one authored line, independent of its rendered dash pieces.
 struct PaintRemovalGroup:IComponentData {
  public Entity First;public Colossal.Mathematics.Bezier4x3 Curve;
 }
 struct IndividuallyRemovedPaint:IComponentData {}
 public partial class StyleSystem {
  readonly HashSet<Entity> removedPaint=new HashSet<Entity>();
  void GroupPaintRemoval(Record record,int first,Colossal.Mathematics.Bezier4x3 curve){
   if(record.Paint.Count-first<2)return;
   var group=new PaintRemovalGroup{First=record.Paint[first],Curve=curve};
   for(int i=first;i<record.Paint.Count;i++)EntityManager.AddComponentData(record.Paint[i],group);
  }
  float3 RemovalPosition(Entity owner,float3 world){
   if(EntityManager.HasComponent<Curve>(owner)){
    var arc=new Geometry.Arc(CurveOf(owner));float t=arc.Nearest(world);var p=Geometry.Position(arc.Curve,t);return new float3(t,math.dot(world-p,Geometry.Left(Geometry.Tangent(arc.Curve,t))),world.y-p.y);
   }
   return EntityManager.HasComponent<Node>(owner)?world-EntityManager.GetComponentData<Node>(owner).m_Position:world;
  }
  bool RemovalMatch(Entity owner,float3 a,float3 b)=>RemovalPolicy.Match(EntityManager.HasComponent<Curve>(owner),a,b);
  void ApplyPaintRemoval(Entity owner,Entity paint){
   if(!EntityManager.HasBuffer<RemovedPaintChoice>(owner))return;
   var choices=EntityManager.GetBuffer<RemovedPaintChoice>(owner,true);if(choices.Length==0)return;
   var prefab=Prefab(paint);ulong key=RemovedPaintChoice.Key(assets.Name(prefab));
   bool located=false;float3 local=default;
   foreach(var choice in choices){
    if(!choice.Matches(prefab,key))continue;
    if(!located){
     var point=EntityManager.HasComponent<Curve>(paint)?Geometry.Position(CurveOf(paint),.5f):DecalPose(paint).m_Position;
     local=RemovalPosition(owner,point);located=true;
    }
    if(!RemovalMatch(owner,choice.Position,local))continue;
    TrackRemovedPaint(paint);break;
   }
  }
  // PaintObject also recognizes pre-0.1.553 per-piece removals. If a
  // previously hidden pipe is rebuilt, hide the rest of that assembly too.
  void FinishSignVisibility(Entity road,Record record,int first){
   if(first>=record.Paint.Count||!EntityManager.HasBuffer<RemovedPaintChoice>(road))return;
   var sign=EntityManager.GetComponentData<SignPiece>(record.Paint[first]);
   bool hidden=false;
   foreach(var item in EntityManager.GetBuffer<RemovedPaintChoice>(road,true))
    if(item.NameKey==sign.RemovalKey&&item.Position.Equals(sign.Mount)){hidden=true;break;}
   for(int i=first;!hidden&&i<record.Paint.Count;i++)hidden=removedPaint.Contains(record.Paint[i]);
   if(hidden)for(int i=first;i<record.Paint.Count;i++)
    if(!removedPaint.Contains(record.Paint[i]))TrackRemovedPaint(record.Paint[i]);
  }
  internal void EnforceAllVisibility(){using(TestTrace.Measure("RemovePaint.EnforceAllVisibility")){if(saving||!ready)return;EnforceVisibility();EnforceRemovedPaint();CheckPaintRegistration();}}
  EntityQuery revealedRemovals;
  void TrackRemovedPaint(Entity paint){
   removedPaint.Add(paint);
   ProtectHidden(paint);
   EntityManager.AddComponent(paint,new ComponentTypeSet(ComponentType.ReadWrite<IndividuallyRemovedPaint>(),ComponentType.ReadWrite<Game.Tools.Hidden>(),ComponentType.ReadWrite<BatchesUpdated>()));
  }
  void EnforceRemovedPaint(){
   if(removedPaint.Count==0||revealedRemovals.IsEmptyIgnoreFilter)return;
   using(var list=revealedRemovals.ToEntityArray(Unity.Collections.Allocator.Temp)){
    int count=0;var selected=list;
    for(int i=0;i<list.Length;i++)if(removedPaint.Contains(list[i]))selected[count++]=list[i];
    if(count>0)EntityManager.AddComponent(list.GetSubArray(0,count),new ComponentTypeSet(ComponentType.ReadWrite<Game.Tools.Hidden>(),ComponentType.ReadWrite<BatchesUpdated>()));
   }
  }
  internal bool RemovePaintTool(Entity target,float3 hit,Game.Rendering.OverlayRenderSystem.Buffer draw,bool apply,bool reset){
   if(Live(target)&&EntityManager.HasComponent<SignPiece>(target))target=EntityManager.GetComponentData<SignPiece>(target).Owner;
   var owners=new HashSet<Entity>{target};
   if(IsRoad(target)){var edge=EntityManager.GetComponentData<Edge>(target);owners.Add(edge.m_Start);owners.Add(edge.m_End);}
   else if(SafeNode(target))foreach(var e in EntityManager.GetBuffer<ConnectedEdge>(target,true))owners.Add(e.m_Edge);
   Entity picked=Entity.Null,owner=Entity.Null;float best=float.MaxValue;Colossal.Mathematics.Bezier4x3 preview=default;float width=0;
   var visitedGroups=new HashSet<Entity>();
   foreach(var o in owners)foreach(var map in new[]{records,approachRecords,approachStopRecords,manualRecords,guideRecords})if(map.TryGetValue(o,out var record))foreach(var e in record.Paint){
    if(!Live(e)||(!reset&&removedPaint.Contains(e))||reset&&!removedPaint.Contains(e))continue;
    if(EntityManager.HasComponent<PaintRemovalGroup>(e)&&!visitedGroups.Add(EntityManager.GetComponentData<PaintRemovalGroup>(e).First))continue;
    var prefab=Prefab(e);var name=assets.Name(prefab);
    if(name.Contains("Gutter")||name.Contains("BrickPed"))continue;
    float d;float3 p;Colossal.Mathematics.Bezier4x3 curve;float w;
    if(EntityManager.HasComponent<Curve>(e)){
     curve=EntityManager.HasComponent<PaintRemovalGroup>(e)?EntityManager.GetComponentData<PaintRemovalGroup>(e).Curve:CurveOf(e);var arc=new Geometry.Arc(curve);p=Geometry.Position(CurveOf(e),.5f);var nearest=Geometry.Position(curve,arc.Nearest(hit));w=EntityManager.HasComponent<Game.Prefabs.NetLaneData>(prefab)?EntityManager.GetComponentData<Game.Prefabs.NetLaneData>(prefab).m_Width:.3f;
     d=math.distance(nearest.xz,hit.xz);if(d>math.max(.25f,w*.5f)||math.abs(nearest.y-hit.y)>1.5f)continue;
    }else if(EntityManager.HasComponent<Game.Objects.Transform>(e)){
     var tr=DecalPose(e);p=tr.m_Position;var f=math.mul(tr.m_Rotation,new float3(0,0,1));var delta=hit-p;float half=DecalHalfLength(prefab,2f);w=2.3f;
     if(math.abs(delta.y)>1.5f||math.abs(math.dot(delta,f))>half+.25f||math.abs(math.dot(delta,Geometry.Left(f)))>w*.5f)continue;
     d=math.length(delta.xz)*.1f;curve=Geometry.Line(p-f*half,p+f*half);
    }else continue;
    if(d>=best)continue;best=d;picked=e;owner=o;preview=curve;width=w;
   }
   EdgeBundle selectedBundle=null;BundleLine selectedLine=null;
   foreach(var o in owners)if(records.TryGetValue(o,out var bundled))foreach(var bundle in new[]{bundled.EdgeBundle,bundled.JoinBundle})if(bundle!=null)foreach(var line in bundle.Lines){
    bool removed=BundleRemoved(o,line);if(reset!=removed)continue;var arc=new Geometry.Arc(line.Curve);var near=Geometry.Position(line.Curve,arc.Nearest(hit));float distance=math.distance(near.xz,hit.xz);
    if(distance>=best||distance>math.max(.25f,line.Width*.5f)||math.abs(near.y-hit.y)>1.5f)continue;
    best=distance;selectedBundle=bundle;selectedLine=line;
   }
   if(selectedBundle!=null){draw.DrawCurve(reset?new UnityEngine.Color(.2f,.7f,1,.65f):new UnityEngine.Color(1,.25f,.3f,.65f),selectedLine.Curve,math.max(.2f,selectedLine.Width));if((apply||reset)&&S.Enabled)CommitBundleRemoval(selectedBundle,selectedLine,reset);return true;}
   if(picked==Entity.Null)return false;
   draw.DrawCurve(reset?new UnityEngine.Color(.2f,.7f,1,.65f):new UnityEngine.Color(1,.25f,.3f,.65f),preview,math.max(.2f,width));
   if((apply||reset)&&S.Enabled){var selectedOwner=owner;var selected=new HashSet<Entity>{picked};
    SignPiece sign=EntityManager.HasComponent<SignPiece>(picked)?EntityManager.GetComponentData<SignPiece>(picked):default;
    bool modular=sign.Kind==ManualDecalChoice.Modular&&sign.Owner==owner;
    if(modular&&manualRecords.TryGetValue(owner,out var assembly)){
     foreach(var piece in assembly.Paint)
      if(Live(piece)&&EntityManager.HasComponent<SignPiece>(piece)&&sign.SameSign(EntityManager.GetComponentData<SignPiece>(piece)))selected.Add(piece);
    }else if(EntityManager.HasComponent<PaintRemovalGroup>(picked)){
     var group=EntityManager.GetComponentData<PaintRemovalGroup>(picked).First;
     foreach(var map in new[]{records,approachRecords,approachStopRecords,manualRecords,guideRecords})if(map.TryGetValue(owner,out var record))foreach(var e in record.Paint)
      if(Live(e)&&EntityManager.HasComponent<PaintRemovalGroup>(e)&&EntityManager.GetComponentData<PaintRemovalGroup>(e).First==group)selected.Add(e);
    }
    localStyleCommands.Enqueue(()=>{
     if(!Live(selectedOwner))return;
     if(modular){
      foreach(var piece in selected)
       if(!Live(piece)||!EntityManager.HasComponent<SignPiece>(piece)||!sign.SameSign(EntityManager.GetComponentData<SignPiece>(piece)))return;
     }
     if(!EntityManager.HasBuffer<RemovedPaintChoice>(selectedOwner))EntityManager.AddBuffer<RemovedPaintChoice>(selectedOwner);
     if(modular){
      var entries=EntityManager.GetBuffer<RemovedPaintChoice>(selectedOwner);
      bool found=false;
      for(int i=entries.Length-1;i>=0;i--){
       if(entries[i].NameKey!=sign.RemovalKey||!entries[i].Position.Equals(sign.Mount))continue;
       found=true;if(reset)entries.RemoveAt(i);
      }
      if(!reset&&!found)entries.Add(new RemovedPaintChoice{Position=sign.Mount,NameKey=sign.RemovalKey});
     }
     foreach(var entity in selected){
     if(!Live(entity))continue;
     if(modular&&!reset){if(!removedPaint.Contains(entity))TrackRemovedPaint(entity);continue;}
     // Reset also removes any legacy per-piece matching entries.
     var prefab=Prefab(entity);var key=RemovedPaintChoice.Key(assets.Name(prefab));var position=RemovalPosition(selectedOwner,EntityManager.HasComponent<Curve>(entity)?Geometry.Position(CurveOf(entity),.5f):DecalPose(entity).m_Position);
     // Reacquire after each Hidden structural change; the previous buffer handle is invalid.
     var choices=EntityManager.GetBuffer<RemovedPaintChoice>(selectedOwner);int index=-1;for(int i=0;i<choices.Length;i++)if(choices[i].Matches(prefab,key)&&RemovalMatch(selectedOwner,choices[i].Position,position)){index=i;break;}
     if(reset){if(index>=0)choices.RemoveAt(index);removedPaint.Remove(entity);EntityManager.RemoveComponent<IndividuallyRemovedPaint>(entity);if(Live(entity)){UnprotectHidden(entity);EntityManager.RemoveComponent<Game.Tools.Hidden>(entity);DirtyBatch(entity);}}
     else{if(index<0)choices.Add(new RemovedPaintChoice{Prefab=prefab,NameKey=key,Position=position});if(Live(entity)){TrackRemovedPaint(entity);}}
     }
     Status=reset?"개별 표시 복원 / Marking restored":"하나씩 표시 제거 / Marking removed";
    });targetedActive=true;
   }
   return true;
  }
 }
}

