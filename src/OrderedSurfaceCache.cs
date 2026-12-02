using System;
using System.Collections.Generic;

namespace RoadStyleIntoKorea {
 // Parts are immutable. Recheck identity and order even when an owner survives a network edit.
 internal sealed class OrderedSurfaceCache<TKey,TPart,TResult> where TPart:class {
  sealed class Entry {
   internal TPart[] Parts;
   internal TResult Result;
   internal long Bytes;
   internal LinkedListNode<TKey> Position;
  }
  readonly Dictionary<TKey,Entry> entries=new Dictionary<TKey,Entry>();
  readonly LinkedList<TKey> recent=new LinkedList<TKey>();
  readonly int capacity;
  readonly long budget;
  long bytes;
  internal OrderedSurfaceCache(int capacity,long budget){this.capacity=capacity;this.budget=budget;}
  internal void Clear(){entries.Clear();recent.Clear();bytes=0;}
  internal bool TryGet(TKey owner,List<TPart> parts,out TResult result){
   result=default;
   if(!entries.TryGetValue(owner,out var entry)||entry.Parts.Length!=parts.Count)return false;
   for(int i=0;i<parts.Count;i++)if(!ReferenceEquals(parts[i],entry.Parts[i]))return false;
   if(entry.Position!=recent.Last){recent.Remove(entry.Position);recent.AddLast(entry.Position);}
   result=entry.Result;return true;
  }
  void Remove(Entry entry){entries.Remove(entry.Position.Value);recent.Remove(entry.Position);bytes-=entry.Bytes;}
  internal void Store(TKey owner,List<TPart> parts,TResult result,long size){
   if(entries.TryGetValue(owner,out var previous))Remove(previous);
   size+=128L+parts.Count*IntPtr.Size;
   if(size>budget)return;
   while(entries.Count>=capacity||bytes+size>budget)Remove(entries[recent.First.Value]);
   entries.Add(owner,new Entry{Parts=parts.ToArray(),Result=result,Bytes=size,Position=recent.AddLast(owner)});
   bytes+=size;
  }
 }

 internal static class SurfaceAssembly {
  internal static List<T> Join<TKey,T>(OrderedSurfaceCache<TKey,List<T>,List<T>> cache,TKey owner,List<List<T>> parts,out bool hit){
   hit=cache.TryGet(owner,parts,out var result);
   if(hit)return result;
   int count=0;foreach(var part in parts)count+=part.Count;
   result=new List<T>(count);foreach(var part in parts)result.AddRange(part);
   cache.Store(owner,parts,result,(long)count*IntPtr.Size);
   return result;
  }
  internal static SidewalkFootprint Walk<TKey>(OrderedSurfaceCache<TKey,SidewalkFootprint,SidewalkFootprint> cache,TKey owner,List<SidewalkFootprint> parts,out bool hit){
   hit=cache.TryGet(owner,parts,out var result);
   if(hit)return result;
   result=new SidewalkFootprint();result.ReserveParts(parts);foreach(var part in parts)result.AppendCopy(part);
   // Account for retained source buckets as well as independent output buckets.
   long size=result.EstimatedBytes;foreach(var part in parts)size+=part.EstimatedBytes;
   cache.Store(owner,parts,result,size);
   return result;
  }
 }
}
