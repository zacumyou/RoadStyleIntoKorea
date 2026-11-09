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
  static float3 Read(BinaryReader r){var p=new float3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());if(!math.all(math.isfinite(p)))throw new InvalidDataException("nonfinite curve");return p;}
  internal static byte[] Encode(List<Bezier4x3> curves){using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){w.Write(1);w.Write(curves.Count);foreach(var c in curves)Write(w,c);return s.ToArray();}}
  internal static List<Bezier4x3> Decode(byte[] data){using(var s=new MemoryStream(data,false))using(var r=new BinaryReader(s)){
   if(r.ReadInt32()!=1)throw new InvalidDataException("curve format");int n=r.ReadInt32();if(n<0||n>65536||8L+n*48L!=data.Length)throw new InvalidDataException("curve length");
   var result=new List<Bezier4x3>(n);for(int i=0;i<n;i++)result.Add(new Bezier4x3(Read(r),Read(r),Read(r),Read(r)));return result;
  }}
  internal static void Validate(byte[] data){Decode(data);}
 }
}
