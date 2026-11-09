using System;
using System.Collections.Generic;
namespace RoadStyleIntoKorea {
 // One node per pending item. Blocked dependencies rotate without losing work
 // or forcing an unrelated ready item to wait behind the same owner forever.
 internal sealed class ReadyRotation<T> {
  readonly LinkedList<T> queue=new LinkedList<T>();
  readonly Dictionary<T,LinkedListNode<T>> nodes=new Dictionary<T,LinkedListNode<T>>();
  internal int Count=>nodes.Count;
  internal bool Add(T item){if(nodes.ContainsKey(item))return false;nodes.Add(item,queue.AddLast(item));return true;}
  internal bool Contains(T item)=>nodes.ContainsKey(item);
  internal bool Remove(T item){if(!nodes.TryGetValue(item,out var node))return false;nodes.Remove(item);queue.Remove(node);return true;}
  internal void Clear(){queue.Clear();nodes.Clear();}
  internal bool TryTake(Func<T,bool> ready,int limit,Func<bool> withinBudget,out T item){
   int count=Math.Min(limit,queue.Count);item=default;
   for(int i=0;i<count&&withinBudget();i++){
    var node=queue.First;
    if(ready(node.Value)){item=node.Value;Remove(item);return true;}
    queue.RemoveFirst();queue.AddLast(node);
   }
   return false;
  }
 }
}
