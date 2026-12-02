using System;
using System.Collections.Generic;
using System.IO;
using Colossal.Mathematics;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 // Numeric derived results only; the key includes every predicate input.
 internal static class CurveResultData {
  internal static void Write(BinaryWriter w,float3 p){w.Write(p.x);w.Write(p.y);w.Write(p.z);}
  internal static void Write(BinaryWriter w,Bezier4x3 c){Write(w,c.a);Write(w,c.b);Write(w,c.c);Write(w,c.d);}
  static float3 Point(byte[] data,int p){
   return new float3(math.asfloat(PavingResultCache.ReadWord(data,p)),math.asfloat(PavingResultCache.ReadWord(data,p+4)),math.asfloat(PavingResultCache.ReadWord(data,p+8)));
  }
  internal static byte[] Encode(List<Bezier4x3> curves){using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){w.Write(1);w.Write(curves.Count);foreach(var c in curves)Write(w,c);return s.ToArray();}}
  internal static List<Bezier4x3> Decode(byte[] data){
   int count=Count(data);
   var result=new List<Bezier4x3>(count);
   for(int p=8;p<data.Length;p+=48){
    var c=new Bezier4x3(Point(data,p),Point(data,p+12),Point(data,p+24),Point(data,p+36));
    if(!math.all(math.isfinite(c.a)&math.isfinite(c.b)&math.isfinite(c.c)&math.isfinite(c.d)))throw new InvalidDataException("nonfinite curve");
    result.Add(c);
   }
   return result;
  }
  static int Count(byte[] data){
   if(data.Length<8||PavingResultCache.ReadWord(data,0)!=1)throw new InvalidDataException("curve format");
   int count=PavingResultCache.ReadWord(data,4);
   if(count<0||count>65536||8L+48L*count!=data.Length)throw new InvalidDataException("curve length");
   return count;
  }
  internal static void Validate(byte[] data){
   Count(data);PavingResultCache.ValidateFiniteWords(data,8,data.Length);
  }
 }
}
