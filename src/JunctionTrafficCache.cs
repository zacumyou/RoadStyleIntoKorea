using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 // The curve and both widths are the complete input to the obstacle index.
 // Compare them exactly on reuse, including when a live lane kept its entity ID.
 internal sealed class JunctionTrafficCache<TKey> {
  internal readonly struct LaneShape {
   internal readonly Bezier4x3 Curve;
   internal readonly float2 Width;
   internal LaneShape(Bezier4x3 curve,float2 width){Curve=curve;Width=width;}
   internal bool Same(LaneShape other)=>Width.Equals(other.Width)&&Curve.a.Equals(other.Curve.a)&&
    Curve.b.Equals(other.Curve.b)&&Curve.c.Equals(other.Curve.c)&&Curve.d.Equals(other.Curve.d);
  }

  sealed class Entry {
   internal LaneShape[] Input;
   internal JunctionObstacleIndex Index;
   internal LinkedListNode<TKey> Position;
   internal long Bytes;
  }

  const int Capacity=32;
  const long Budget=2*1024*1024;
  readonly Dictionary<TKey,Entry> entries=new Dictionary<TKey,Entry>();
  readonly LinkedList<TKey> recent=new LinkedList<TKey>();
  long bytes;

  internal JunctionObstacleIndex Get(TKey owner,List<LaneShape> input,out bool reused){
   if(entries.TryGetValue(owner,out var cached)){
    if(Matches(cached.Input,input)){
     recent.Remove(cached.Position);recent.AddLast(cached.Position);
     reused=true;return cached.Index;
    }
    Remove(cached);
   }

   reused=false;
   var index=Build(input);
   long size=index.EstimatedBytes+128L+input.Count*56L;
   if(size>Budget)return index;
   while(entries.Count>=Capacity||bytes+size>Budget)Remove(entries[recent.First.Value]);
   entries.Add(owner,new Entry{Input=input.ToArray(),Index=index,Position=recent.AddLast(owner),Bytes=size});
   bytes+=size;
   return index;
  }

  static bool Matches(LaneShape[] saved,List<LaneShape> input){
   if(saved.Length!=input.Count)return false;
   for(int i=0;i<saved.Length;i++)if(!saved[i].Same(input[i]))return false;
   return true;
  }

  internal static JunctionObstacleIndex Build(List<LaneShape> input){
   var index=new JunctionObstacleIndex();
   foreach(var lane in input)index.Add(lane.Curve,lane.Width);
   return index;
  }

  void Remove(Entry entry){
   entries.Remove(entry.Position.Value);recent.Remove(entry.Position);bytes-=entry.Bytes;
  }

  internal void Clear(){entries.Clear();recent.Clear();bytes=0;}
 }
}
