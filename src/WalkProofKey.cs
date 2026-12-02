using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using Colossal.Mathematics;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 // Maps the ordered inputs of the native mask builder to its legacy numeric
 // fingerprint. Bump the domain if deformation, face filtering or mask semantics change.
 internal sealed class WalkProofKey {
  readonly MemoryStream stream=new MemoryStream();
  readonly BinaryWriter writer;
  internal WalkProofKey(){writer=new BinaryWriter(stream);}
  internal void Begin(){stream.SetLength(0);writer.Write("RSIK-native-walk-input-v1");}
  internal static string Template(float3[] vertices,int[] faces,List<int2> rims){
   using(var sha=SHA256.Create())
   using(var output=new CryptoStream(Stream.Null,sha,CryptoStreamMode.Write))
   using(var buffered=new BufferedStream(output,16384))
   using(var w=new BinaryWriter(buffered)){
    w.Write(vertices.Length);foreach(var p in vertices)CurveResultData.Write(w,p);
    w.Write(faces.Length);foreach(int i in faces)w.Write(i);
    w.Write(rims.Count);foreach(var rim in rims){w.Write(rim.x);w.Write(rim.y);}
    w.Flush();output.FlushFinalBlock();return PavingResultCache.Hex(sha.Hash);
   }
  }
  void Write(float4 v){writer.Write(v.x);writer.Write(v.y);writer.Write(v.z);writer.Write(v.w);}
  internal void Add(string template,float3 offset,float2 sign,float length,float width,
      Bezier4x3 a,Bezier4x3 b,Bezier4x3 c,Bezier4x3 d,bool node,NodeSurfaceSync sync){
   writer.Write(template);CurveResultData.Write(writer,offset);writer.Write(sign.x);writer.Write(sign.y);
   writer.Write(length);writer.Write(width);writer.Write(node);writer.Write(sync.Enabled);
   if(sync.Enabled){Write(sync.Source);Write(sync.Target);}
   CurveResultData.Write(writer,a);CurveResultData.Write(writer,b);
   if(!node){CurveResultData.Write(writer,c);CurveResultData.Write(writer,d);}
  }
  internal string Finish(){
   var key=PavingResultCache.Hash(stream);
   if(stream.Capacity>65536){stream.SetLength(0);stream.Capacity=0;}
   return key;
  }
  // Very detailed templates retain the proof alone; callers can still request
  // their full boundary list from the native mesh. Empty lists are complete.
  const int MaxSavedRims=128;
  internal static void Validate(byte[] bytes){
   if(bytes.Length<36)throw new InvalidDataException("walk proof header");
   int n=PavingResultCache.ReadWord(bytes,32);
   if(n< -1||n>MaxSavedRims||bytes.Length!=36+Math.Max(0,n)*48)throw new InvalidDataException("walk proof boundaries");
   PavingResultCache.ValidateFiniteWords(bytes,36,bytes.Length);
  }
  internal static byte[] Encode(string hex,List<Bezier4x3> rims){
   int n=rims.Count<=MaxSavedRims?rims.Count:-1;
   using(var s=new MemoryStream(36+Math.Max(0,n)*48))using(var w=new BinaryWriter(s)){
    for(int i=0;i<32;i++)w.Write((byte)((PavingResultCache.HexDigit(hex[2*i])<<4)|PavingResultCache.HexDigit(hex[2*i+1])));
    w.Write(n);for(int i=0;i<n;i++)CurveResultData.Write(w,rims[i]);
    return s.GetBuffer();
   }
  }
  internal static bool HasRims(byte[] bytes)=>PavingResultCache.ReadWord(bytes,32)>=0;
  static float3 Point(byte[] bytes,int p)=>new float3(math.asfloat(PavingResultCache.ReadWord(bytes,p)),
    math.asfloat(PavingResultCache.ReadWord(bytes,p+4)),math.asfloat(PavingResultCache.ReadWord(bytes,p+8)));
  internal static IEnumerable<Bezier4x3> Rims(byte[] bytes){
   for(int p=36;p<bytes.Length;p+=48)yield return new Bezier4x3(Point(bytes,p),Point(bytes,p+12),Point(bytes,p+24),Point(bytes,p+36));
  }
 }
}
