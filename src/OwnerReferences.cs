using System.Collections.Generic;
using Unity.Entities;
namespace RoadStyleIntoKorea {
    // One entry per live dependency. Entity includes its generation, so a reused index never matches.
    internal sealed class OwnerReferences<T> {
        readonly Dictionary<Entity,HashSet<T>> byOwner=new Dictionary<Entity,HashSet<T>>();
        internal void Add(Entity owner,T item){
            if(!byOwner.TryGetValue(owner,out var items))byOwner.Add(owner,items=new HashSet<T>());
            items.Add(item);
        }
        internal void Remove(Entity owner,T item){
            if(byOwner.TryGetValue(owner,out var items)&&items.Remove(item)&&items.Count==0)byOwner.Remove(owner);
        }
        internal bool TryGet(Entity owner,out HashSet<T> items)=>byOwner.TryGetValue(owner,out items);
    }
}
