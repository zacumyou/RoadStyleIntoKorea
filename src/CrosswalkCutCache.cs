using System;
using System.Collections.Generic;
using System.IO;
using Colossal.Mathematics;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 // Numeric final cut intervals only. Original cuts, curve, stripe width and the
 // complete sidewalk footprint are inputs to CrosswalkSurfacePolicy.Cuts.
 internal sealed class CrosswalkCutCache {
  readonly MemoryStream stream=new MemoryStream();
  readonly BinaryWriter writer;
  internal CrosswalkCutCache(){writer=new BinaryWriter(stream);}
  internal string Key(Bezier4x3 curve,float width,List<Bounds1> cuts,string surface){
   stream.SetLength(0);writer.Write("RSIK-crosswalk-surface-cuts-v1");writer.Write(surface);
   CurveResultData.Write(writer,curve);writer.Write(width);writer.Write(cuts.Count);
   foreach(var cut in cuts){writer.Write(cut.min);writer.Write(cut.max);}
   return PavingResultCache.Hash(stream);
  }
  static float Number(byte[] bytes,int offset)=>math.asfloat(PavingResultCache.ReadWord(bytes,offset));
  internal static void Validate(byte[] data){
   if(data.Length<8||PavingResultCache.ReadWord(data,0)!=1)throw new InvalidDataException("cut header");
   int n=PavingResultCache.ReadWord(data,4);
   if(n<0||n>1024||data.Length!=8+8*n)throw new InvalidDataException("cut count");
   float previous=-1;
   for(int i=8;i<data.Length;i+=8){
    float a=Number(data,i),b=Number(data,i+4);
    if(!(a>=0&&a>previous&&b>=a&&b<=1))throw new InvalidDataException("cut interval");
    previous=b;
   }
  }
  internal static void Store(PavingResultCache store,string key,List<Bounds1> result){
   if(result.Count>1024)return;
   using(var bytes=new MemoryStream(8+8*result.Count))using(var w=new BinaryWriter(bytes)){
    w.Write(1);w.Write(result.Count);foreach(var r in result){w.Write(r.min);w.Write(r.max);}
    store.PutRaw(key,bytes.GetBuffer());
   }
  }
  internal static List<Bounds1> Decode(byte[] data){
   var result=new List<Bounds1>((data.Length-8)/8);
   for(int i=8;i<data.Length;i+=8)result.Add(new Bounds1(Number(data,i),Number(data,i+4)));
   return result;
  }
 }
}
