using System.Collections.Generic;
using Unity.Entities;

namespace RoadStyleIntoKorea {
 // Only actual endpoints of selected segments can enter the node selection.
 internal sealed class DragNodeSelection {
  readonly Dictionary<Entity,List<Entity>> approaches=new Dictionary<Entity,List<Entity>>();
  readonly HashSet<Entity> pointed=new HashSet<Entity>();
  internal readonly HashSet<Entity> Included=new HashSet<Entity>();

  internal void AddRoad(Entity road,Entity start,Entity end){
   AddEndpoint(road,start);
   if(end!=start)AddEndpoint(road,end);
  }
  void AddEndpoint(Entity road,Entity node){
   if(node==Entity.Null)return;
   if(!approaches.TryGetValue(node,out var roads))approaches.Add(node,roads=new List<Entity>());
   if(!roads.Contains(road))roads.Add(road);
   if(roads.Count>=2||pointed.Contains(node))Included.Add(node);
  }
  internal void PointAt(Entity node){
   if(node==Entity.Null)return;
   if(pointed.Count<256)pointed.Add(node);
   if(approaches.ContainsKey(node)&&pointed.Contains(node))Included.Add(node);
  }
  internal List<Entity> CopyApproaches(Entity node)=>new List<Entity>(approaches[node]);
  internal bool Explicit(Entity node)=>pointed.Contains(node);
  internal void Clear(){approaches.Clear();pointed.Clear();Included.Clear();}
 }
}
