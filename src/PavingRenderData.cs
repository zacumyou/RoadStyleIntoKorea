using System;
using System.IO;
using System.Collections.Generic;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 // World positions retain walk-height geometry. Normals/tangents are the final Unity output.
 internal sealed class PavingRenderData {
  internal List<float3> Positions,Normals;internal List<float2> UV;internal List<float4> Tangents;internal List<int> Indices;
  internal void Validate(){
   int n=Positions.Count,m=Indices.Count;
   if(n<1||n>65536||m<3||m>393216||m%3!=0||Normals.Count!=n||UV.Count!=n||Tangents.Count!=n)throw new InvalidDataException("render counts");
   for(int i=0;i<n;i++)if(!math.all(math.isfinite(Positions[i]))||!math.all(math.isfinite(Normals[i]))||!math.all(math.isfinite(UV[i]))||!math.all(math.isfinite(Tangents[i])))throw new InvalidDataException("render finite");
   foreach(int i in Indices)if(i<0||i>=n)throw new InvalidDataException("render index");
  }
  internal byte[] Encode(){
   Validate();using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
    w.Write(31001);w.Write(Positions.Count);w.Write(Indices.Count);
    for(int i=0;i<Positions.Count;i++){var p=Positions[i];var n=Normals[i];var u=UV[i];var t=Tangents[i];
     w.Write(p.x);w.Write(p.y);w.Write(p.z);w.Write(n.x);w.Write(n.y);w.Write(n.z);w.Write(u.x);w.Write(u.y);w.Write(t.x);w.Write(t.y);w.Write(t.z);w.Write(t.w);}
    foreach(int i in Indices)w.Write(i);w.Flush();return s.ToArray();
   }
  }
  internal static void ValidateBytes(byte[] bytes){
   using(var s=new MemoryStream(bytes,false))using(var r=new BinaryReader(s)){
    if(r.ReadInt32()!=31001)throw new InvalidDataException("render version");int n=r.ReadInt32(),m=r.ReadInt32();
    if(n<1||n>65536||m<3||m>393216||m%3!=0||12L+n*48L+m*4L!=bytes.Length)throw new InvalidDataException("render length");
    for(int i=0;i<n*12;i++)if(!math.isfinite(r.ReadSingle()))throw new InvalidDataException("render finite");
    for(int i=0;i<m;i++){int index=r.ReadInt32();if(index<0||index>=n)throw new InvalidDataException("render index");}
   }
  }
  internal static PavingRenderData Decode(byte[] bytes){
   using(var s=new MemoryStream(bytes,false))using(var r=new BinaryReader(s)){
    if(r.ReadInt32()!=31001)throw new InvalidDataException("render version");int n=r.ReadInt32(),m=r.ReadInt32();
    if(n<1||n>65536||m<3||m>393216||m%3!=0||12L+n*48L+m*4L!=bytes.Length)throw new InvalidDataException("render length");
    var data=new PavingRenderData{Positions=new List<float3>(n),Normals=new List<float3>(n),UV=new List<float2>(n),Tangents=new List<float4>(n),Indices=new List<int>(m)};
    for(int i=0;i<n;i++){data.Positions.Add(new float3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle()));data.Normals.Add(new float3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle()));data.UV.Add(new float2(r.ReadSingle(),r.ReadSingle()));data.Tangents.Add(new float4(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle()));}
    for(int i=0;i<m;i++)data.Indices.Add(r.ReadInt32());data.Validate();return data;
   }
  }
 }
}
