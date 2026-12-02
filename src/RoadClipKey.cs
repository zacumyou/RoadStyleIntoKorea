using System;
using System.Collections.Generic;
using System.IO;
using Colossal.Mathematics;

namespace RoadStyleIntoKorea {
 // Main-thread scratch for the existing on-disk key format. Ribbon geometry is immutable.
 internal sealed class RoadClipKey<T> where T:class {
  const int MaxRetained=64;
  readonly Action<BinaryWriter,T> writeRibbon;
  readonly MemoryStream stream=new MemoryStream();
  readonly BinaryWriter writer;
  readonly long curveOffset;
  T[] previous;
  string previousWalk;
  internal RoadClipKey(Action<BinaryWriter,T> writeRibbon){
   this.writeRibbon=writeRibbon;
   writer=new BinaryWriter(stream);writer.Write("RSIK-road-only-313-v1");curveOffset=stream.Position;
  }
  internal void Clear(){previous=null;previousWalk=null;}
  internal string Get(Bezier4x3 curve,float half,bool union,List<T> ribbons,string walk){
   if(ribbons.Count>MaxRetained){
    using(var large=new MemoryStream())using(var w=new BinaryWriter(large)){
     w.Write("RSIK-road-only-313-v1");CurveResultData.Write(w,curve);w.Write(half);w.Write(union);
     WriteSuffix(w,ribbons,walk);w.Flush();return PavingResultCache.Hash(large);
    }
   }
   stream.Position=curveOffset;CurveResultData.Write(writer,curve);writer.Write(half);writer.Write(union);
   bool same=previous!=null&&previous.Length==ribbons.Count&&previousWalk==walk;
   for(int i=0;same&&i<ribbons.Count;i++)same=ReferenceEquals(previous[i],ribbons[i]);
   if(!same){
    var buffer=previous;Clear();
    WriteSuffix(writer,ribbons,walk);stream.SetLength(stream.Position);
    previous=buffer!=null&&buffer.Length==ribbons.Count?buffer:new T[ribbons.Count];
    ribbons.CopyTo(previous);previousWalk=walk;
   }
   writer.Flush();return PavingResultCache.Hash(stream);
  }
  void WriteSuffix(BinaryWriter w,List<T> ribbons,string walk){
   w.Write(ribbons.Count);foreach(var ribbon in ribbons)writeRibbon(w,ribbon);w.Write(walk);
  }
 }
}
