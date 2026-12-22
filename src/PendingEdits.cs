using System.Collections.Generic;
using Colossal.Serialization.Entities;
using Unity.Entities;

namespace RoadStyleIntoKorea {public partial class StyleSystem {
 // A save captures remaining user intent, never delegates, transient lanes or render jobs.
 // Entity references go through the game writer so loading can remap every slot.
 sealed class EditSnapshot {
  internal readonly List<DragStyleCommand> Drag=new List<DragStyleCommand>();
  internal readonly List<Entity> Category=new List<Entity>(),Defaults=new List<Entity>();
  internal readonly List<KeyValuePair<Entity,int>> Nodes=new List<KeyValuePair<Entity,int>>(),Guides=new List<KeyValuePair<Entity,int>>();
  internal int Kind,Style,Scope,Center,Edge,Crossing,Paving;
  internal bool Requested;
  internal bool Any=>Requested||Drag.Count+Category.Count+Defaults.Count+Nodes.Count+Guides.Count>0;
  internal static void Reserve<TItem>(List<TItem> list,int n){
   if(list.Capacity<n)list.Capacity=n;
  }
  internal void Clear(){
   Requested=false;Drag.Clear();Category.Clear();Defaults.Clear();Nodes.Clear();Guides.Clear();
  }
  static void WriteIds<T>(T w,List<Entity> ids) where T:IWriter {
   w.Write(ids.Count);for(int i=0;i<ids.Count;i++)w.Write(ids[i]);
  }
  static int Count<T>(T r,int limit=4194304) where T:IReader {
   r.Read(out int n);
   if(n<0||n>limit)throw new System.IO.InvalidDataException("Invalid edit count");
   return n;
  }
  static void ReadIds<T>(T r,List<Entity> ids,int limit=4194304) where T:IReader {
   int count=Count(r,limit);Reserve(ids,System.Math.Min(count,16384));
   for(int i=0;i<count;i++){r.Read(out Entity id);ids.Add(id);}
  }
  internal void Write<T>(T w) where T:IWriter {
   w.Write(Drag.Count);
   foreach(var c in Drag){
    w.Write(c.Mode|(c.SuppressRoadSigns?4:0)|(c.Pointed?8:0)|(c.Next<<4));
    if(c.Mode==2)WriteIds(w,c.RemovalRoads);
    else if(c.Mode==3){w.Write(c.Node);WriteIds(w,c.Approaches);}
    else {w.Write(c.Road);if(c.Mode==1)w.Write(c.Brushes);}
   }
   w.Write(Kind);w.Write(Style);WriteIds(w,Category);
   w.Write(Scope|(Requested?4:0));w.Write(Center);w.Write(Edge);w.Write(Crossing);w.Write(Paving);WriteIds(w,Defaults);
   w.Write(Nodes.Count);foreach(var p in Nodes){w.Write(p.Key);w.Write(p.Value);}
   w.Write(Guides.Count);foreach(var p in Guides){w.Write(p.Key);w.Write(p.Value);}
  }
  internal void Read<T>(T r) where T:IReader {
   int count=Count(r);Reserve(Drag,System.Math.Min(count,16384));
   for(int i=0;i<count;i++){
    r.Read(out int code);
    var c=new DragStyleCommand{Mode=code&3,SuppressRoadSigns=(code&4)!=0,Pointed=(code&8)!=0,Next=code>>4};
    if(c.Mode==2){
     c.RemovalRoads=new List<Entity>(4);ReadIds(r,c.RemovalRoads,4);
    }else if(c.Mode==3){
     r.Read(out c.Node);c.Approaches=new List<Entity>();ReadIds(r,c.Approaches,256);
    }else {
     r.Read(out c.Road);
     if(c.Mode==1){
      r.Read(out c.Brushes);
      if((c.Brushes&255)>5||(c.Brushes>>8)<0||(c.Brushes>>8)>5)
       throw new System.IO.InvalidDataException("Invalid road brushes");
     }
    }
    if(c.Next<0||c.Next>(c.Mode==3?c.Approaches.Count*2:c.Mode==1?3:0))
     throw new System.IO.InvalidDataException("Invalid edit cursor");
    Drag.Add(c);
   }
   r.Read(out Kind);r.Read(out Style);ReadIds(r,Category);
   r.Read(out Scope);r.Read(out Center);r.Read(out Edge);r.Read(out Crossing);r.Read(out Paving);ReadIds(r,Defaults);
   Requested=(Scope&4)!=0;Scope&=~4;
   if(Kind<0||Kind>3||Scope<0||Scope>2||(Requested&&Defaults.Count>0))throw new System.IO.InvalidDataException("Invalid edit options");
   count=Count(r);
   if(Requested&&count!=0)throw new System.IO.InvalidDataException("Conflicting replacement phases");
   Reserve(Nodes,System.Math.Min(count,16384));
   for(int i=0;i<count;i++){r.Read(out Entity id);r.Read(out int flags);Nodes.Add(new KeyValuePair<Entity,int>(id,flags));}
   count=Count(r);
   for(int i=0;i<count;i++){
    r.Read(out Entity id);r.Read(out int kind);
    if(kind!=1&&kind!=3)throw new System.IO.InvalidDataException("Invalid guide edit");
    Guides.Add(new KeyValuePair<Entity,int>(id,kind));
   }
  }
 }
 readonly EditSnapshot editSnapshot=new EditSnapshot();
 void CaptureEdits(){
  var s=editSnapshot;
  EditSnapshot.Reserve(s.Drag,dragStyleCommands.Count);
  EditSnapshot.Reserve(s.Category,bulkRoads.Count);
  for(int i=0;i<dragStyleCommands.Count;i++){
   var c=dragStyleCommands.At(i);
   if(c.Mode!=2&&!Live(c.Mode==3?c.Node:c.Road))continue;
   // Preserve the position of a completed endpoint even when a different approach was deleted.
   var ids=c.Mode==2?c.RemovalRoads:c.Approaches;
   if(ids!=null){
    List<Entity> valid=null;
    for(int j=0;j<ids.Count;j++)if(!Live(ids[j])){
     if(valid==null)valid=new List<Entity>(ids);
     valid[j]=Entity.Null;
    }
    if(valid!=null){if(c.Mode==2)c.RemovalRoads=valid;else c.Approaches=valid;}
   }
   s.Drag.Add(c);
  }
  for(int i=0;i<guideCommands.Count;i++){
   var c=guideCommands.At(i);
   if(c.FromDrag&&Live(c.Node))s.Guides.Add(new KeyValuePair<Entity,int>(c.Node,c.Kind));
  }
  s.Kind=(int)bulkCategory;s.Style=bulkStyle;
  for(int i=0;i<bulkRoads.Count;i++)if(Live(bulkRoads.At(i)))s.Category.Add(bulkRoads.At(i));
  s.Requested=applyRequested&&!defaultsReplacing;s.Scope=defaultsScope;s.Center=(int)replacementCenter;s.Edge=(int)replacementEdge;s.Crossing=replacementCrosswalk;s.Paving=replacementPaving;
  if(!defaultsReplacing)return;
  EditSnapshot.Reserve(s.Defaults,defaultsRoads.Count);EditSnapshot.Reserve(s.Nodes,defaultsNodeOrder.Count);
  // defaultsBatch has committed choices already. Only the unstarted suffix and deferred nodes need replay.
  for(int i=0;i<defaultsRoads.Count;i++)if(Live(defaultsRoads.At(i)))s.Defaults.Add(defaultsRoads.At(i));
  for(int i=0;i<defaultsNodeOrder.Count;i++){
   var node=defaultsNodeOrder.At(i);
   if(Live(node)&&defaultsNodes.TryGetValue(node,out int flags))
    s.Nodes.Add(new KeyValuePair<Entity,int>(node,flags|(defaultsGuideNodes.Contains(node)?65536:0)));
  }
 }
 void ResumeEdits(){
  var s=editSnapshot;
  if(!s.Any||!S.Enabled||restoring||restoreRequested)return;
  dragStyleCommands.ReserveAdditional(s.Drag.Count);
  bulkRoads.ReserveAdditional(s.Category.Count);
  defaultsRoads.ReserveAdditional(s.Defaults.Count);defaultsNodeOrder.ReserveAdditional(s.Nodes.Count);
  foreach(var c in s.Drag){
   if(c.Mode==2||Live(c.Mode==3?c.Node:c.Road))dragStyleCommands.Enqueue(c);
  }
  foreach(var p in s.Guides)if(SafeNode(p.Key))guideCommands.Enqueue(new GuideCommand{Node=p.Key,Kind=p.Value,FromDrag=true});
  if(s.Category.Count>0){
   bulkCategory=(ReplaceCategory)s.Kind;bulkStyle=s.Style;
   foreach(var road in s.Category)if(Live(road))bulkRoads.Enqueue(road);
  }
  if(s.Requested){defaultsScope=s.Scope;applyRequested=true;}
  if(s.Defaults.Count+s.Nodes.Count>0){
   defaultsScope=s.Scope;replacementCenter=(EdgeStyle)s.Center;replacementEdge=(EdgeStyle)s.Edge;
   replacementCrosswalk=s.Crossing;replacementPaving=s.Paving;
   foreach(var road in s.Defaults)if(Live(road))defaultsRoads.Enqueue(road);
   foreach(var p in s.Nodes)if(SafeNode(p.Key)){
    if(!defaultsNodes.ContainsKey(p.Key))defaultsNodeOrder.Enqueue(p.Key);
    defaultsNodes[p.Key]=p.Value&65535;
    if((p.Value&65536)!=0)defaultsGuideNodes.Add(p.Key);
   }
   defaultsDone=defaultsFailed=defaultsSkipped=0;defaultsTotal=defaultsRoads.Count;
   defaultsReplacing=true;defaultsFinalizing=false;defaultsState="교체 중 / Replacing";
  }
  targetedActive=true;
 }
}}
