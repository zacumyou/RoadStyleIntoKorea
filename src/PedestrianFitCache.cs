using System;
using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 internal readonly struct BezierFitResult {
  internal readonly bool Valid;internal readonly Bezier4x3 Target;
  internal BezierFitResult(bool valid,Bezier4x3 target){Valid=valid;Target=target;}
 }
 // Runtime-only numerical memo. No Entity IDs or save data are cached. The
 // ordered surface identity AND revision must match, including rejected fits.
 internal sealed class PedestrianFitCache {
  readonly struct Key:IEquatable<Key> {
   readonly float3 a,b,c,d;
   internal Key(Bezier4x3 s){a=s.a;b=s.b;c=s.c;d=s.d;}
   public bool Equals(Key k)=>a.Equals(k.a)&&b.Equals(k.b)&&c.Equals(k.c)&&d.Equals(k.d);
   public override bool Equals(object o)=>o is Key k&&Equals(k);
   public override int GetHashCode(){unchecked{return ((a.GetHashCode()*397^b.GetHashCode())*397^c.GetHashCode())*397^d.GetHashCode();}}
  }
  sealed class Entry {
   internal SidewalkFootprint[] Surfaces;internal ulong[] Revisions;internal BezierFitResult Result;
   internal bool Matches(List<SidewalkFootprint> surfaces){
    if(Surfaces.Length!=surfaces.Count)return false;
    for(int i=0;i<Surfaces.Length;i++)if(!ReferenceEquals(Surfaces[i],surfaces[i])||Revisions[i]!=surfaces[i].HeightRevision)return false;
    return true;
   }
  }
  readonly Dictionary<Key,Entry> entries=new Dictionary<Key,Entry>();
  internal int Count=>entries.Count;
  internal void Clear()=>entries.Clear();
  internal BezierFitResult Resolve(Bezier4x3 source,List<SidewalkFootprint> surfaces,out bool reused){
   var key=new Key(source);reused=entries.TryGetValue(key,out var entry)&&entry.Matches(surfaces);if(reused)return entry.Result;
   float? Height(float3 p){float best=float.MaxValue,value=0;foreach(var surface in surfaces)if(surface.TryHeight(p,out float y)&&math.abs(y-p.y)<best){best=math.abs(y-p.y);value=y;}return best<float.MaxValue?(float?)value:null;}
   bool valid=PedestrianHeightPolicy.Fit(source,Height,out var target);
   var result=new BezierFitResult(valid,target);
   entry=new Entry{Surfaces=surfaces.ToArray(),Revisions=new ulong[surfaces.Count],Result=result};
   for(int i=0;i<surfaces.Count;i++)entry.Revisions[i]=surfaces[i].HeightRevision;
   if(entries.Count>=8192)entries.Clear();entries[key]=entry;return result;
  }
 }
}
