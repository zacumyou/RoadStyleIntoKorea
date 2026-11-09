using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 // Content-addressed derived geometry only. Never contains Entity IDs or save data.
 internal sealed class PavingResultCache {
  const int Magic=0x52535039,Format=1,MaxEntries=8192,MaxBytes=64*1024*1024,MaxBlob=4*1024*1024,MaxVertices=65536,MaxIndices=393216;
  sealed class Entry {internal byte[] Data;internal long Used;internal bool FromDisk;}
  readonly object gate=new object();readonly Dictionary<string,Entry> entries=new Dictionary<string,Entry>();
  readonly string path;readonly Action<string> report;readonly Action<byte[]> validateBlob;int bytes,revision,savedRevision;long clock;Task worker;
  internal PavingResultCache(string path,Action<string> report,Action<byte[]> validate=null){this.path=path;this.report=report;validateBlob=validate??(data=>Decode(data,out _,out _,out _));worker=Task.Run((Action)Load);}
  internal static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");}
  static byte[] Digest(string key,byte[] bytes){using(var sha=SHA256.Create()){var prefix=System.Text.Encoding.ASCII.GetBytes(key);sha.TransformBlock(prefix,0,prefix.Length,prefix,0);sha.TransformFinalBlock(bytes,0,bytes.Length);return sha.Hash;}}
  static bool ValidKey(string key)=>key!=null&&key.Length==64&&key.All(c=>c>='0'&&c<='9'||c>='A'&&c<='F');
  internal bool TryGet(string key,out List<float3> points,out List<int> faces,out List<float2> uv)=>TryGet(key,out points,out faces,out uv,out _);
  internal bool TryGet(string key,out List<float3> points,out List<int> faces,out List<float2> uv,out bool fromDisk){
   fromDisk=false;
   points=null;faces=null;uv=null;if(!ValidKey(key))return false;
   byte[] data;lock(gate){if(!entries.TryGetValue(key,out var e))return false;e.Used=++clock;data=e.Data;fromDisk=e.FromDisk;}
   try{Decode(data,out points,out faces,out uv);return true;}
   catch(Exception error){lock(gate){if(entries.TryGetValue(key,out var e)){bytes-=e.Data.Length;entries.Remove(key);revision++;}}report?.Invoke("invalid entry; fallback: "+error.Message);return false;}
  }
  internal void Put(string key,List<float3> points,List<int> faces,List<float2> uv){
   if(!ValidKey(key))return;
   try{
    if(points.Count>MaxVertices||faces.Count>MaxIndices)return;
    Validate(points,faces,uv);
    byte[] data;using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream)){
     writer.Write(points.Count);writer.Write(faces.Count);
     for(int i=0;i<points.Count;i++){writer.Write(points[i].x);writer.Write(points[i].y);writer.Write(points[i].z);writer.Write(uv[i].x);writer.Write(uv[i].y);}
     foreach(int index in faces)writer.Write(index);writer.Flush();data=stream.ToArray();
    }
    if(data.Length>MaxBlob)return;
    lock(gate){if(entries.ContainsKey(key))return;Add(key,data);revision++;}
   }catch(Exception error){report?.Invoke("write skipped; live result retained: "+error.Message);}
  }
  // Internal immutable lease; callers must never alter the returned bytes.
  internal bool TryRaw(string key,out byte[] data,out bool fromDisk){
   data=null;fromDisk=false;if(!ValidKey(key))return false;
   lock(gate){if(!entries.TryGetValue(key,out var e))return false;e.Used=++clock;data=e.Data;fromDisk=e.FromDisk;return true;}
  }
  internal void PutRaw(string key,byte[] data){
   if(!ValidKey(key)||data==null||data.Length<8||data.Length>MaxBlob)return;
   try{validateBlob(data);lock(gate){if(entries.ContainsKey(key))return;Add(key,data);revision++;}}
   catch(Exception error){report?.Invoke("write skipped; live result retained: "+error.Message);}
  }
  internal bool TryAcquire(string key,out PavingFragment fragment){
   fragment=null;if(!TryRaw(key,out var data,out bool disk))return false;
   fragment=new PavingFragment(key,data,disk);return true;
  }
  void Add(string key,byte[] data,bool fromDisk=false){
   while(entries.Count>=MaxEntries||bytes+data.Length>MaxBytes){var oldest=entries.OrderBy(x=>x.Value.Used).First();bytes-=oldest.Value.Data.Length;entries.Remove(oldest.Key);}
   entries.Add(key,new Entry{Data=data,Used=++clock,FromDisk=fromDisk});bytes+=data.Length;
  }
  static void Validate(List<float3> p,List<int> f,List<float2> uv){
   if(p.Count<1||p.Count>MaxVertices||uv.Count!=p.Count||f.Count<3||f.Count>MaxIndices||f.Count%3!=0)throw new InvalidDataException("mesh counts");
   for(int i=0;i<p.Count;i++)if(!math.all(math.isfinite(p[i]))||!math.all(math.isfinite(uv[i])))throw new InvalidDataException("nonfinite mesh");
   foreach(int i in f)if(i<0||i>=p.Count)throw new InvalidDataException("triangle index");
  }
  internal static void Decode(byte[] data,out List<float3> p,out List<int> f,out List<float2> uv){
   using(var stream=new MemoryStream(data,false))using(var reader=new BinaryReader(stream)){
    int n=reader.ReadInt32(),m=reader.ReadInt32();
    if(n<1||n>MaxVertices||m<3||m>MaxIndices||m%3!=0||8L+n*20L+m*4L!=data.Length)throw new InvalidDataException("mesh length");
    p=new List<float3>(n);uv=new List<float2>(n);f=new List<int>(m);
    for(int i=0;i<n;i++){p.Add(new float3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle()));uv.Add(new float2(reader.ReadSingle(),reader.ReadSingle()));}
    for(int i=0;i<m;i++)f.Add(reader.ReadInt32());Validate(p,f,uv);
   }
  }
  void Load(){
   try{
    if(!File.Exists(path)){report?.Invoke("cold; no cache file");return;}
    var loaded=new Dictionary<string,byte[]>();long size=0;
    using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))using(var reader=new BinaryReader(stream)){
     if(stream.Length>MaxBytes+MaxEntries*100L+12||reader.ReadInt32()!=Magic||reader.ReadInt32()!=Format)throw new InvalidDataException("cache format/size");
     int count=reader.ReadInt32();if(count<0||count>MaxEntries)throw new InvalidDataException("entry count");
     for(int i=0;i<count;i++){
      var keyBytes=reader.ReadBytes(32);if(keyBytes.Length!=32)throw new EndOfStreamException();
      string key=BitConverter.ToString(keyBytes).Replace("-","");int n=reader.ReadInt32();
      if(n<8||n>MaxBlob||(size+=n)>MaxBytes||stream.Length-stream.Position<n+32L)throw new InvalidDataException("entry length");
      var hash=reader.ReadBytes(32);var data=reader.ReadBytes(n);
      if(!hash.SequenceEqual(Digest(key,data)))throw new InvalidDataException("entry checksum");
      validateBlob(data);loaded.Add(key,data);
     }
     if(stream.Position!=stream.Length)throw new InvalidDataException("trailing data");
    }
    lock(gate){foreach(var item in loaded)if(!entries.ContainsKey(item.Key))Add(item.Key,item.Value,true);}
    report?.Invoke("loaded entries="+loaded.Count+" bytes="+size);
   }catch(Exception error){report?.Invoke("load rejected; cold fallback: "+error.Message);}
  }
  internal Task Flush(){
   lock(gate){
    // Serialize load and snapshots on one worker. Only immutable byte arrays cross threads.
    worker=worker.ContinueWith(_=>Save(),TaskScheduler.Default);return worker;
   }
  }
  void Save(){
   KeyValuePair<string,byte[]>[] snapshot;int target;
   lock(gate){if(revision==savedRevision)return;target=revision;snapshot=entries.Select(x=>new KeyValuePair<string,byte[]>(x.Key,x.Value.Data)).ToArray();}
   string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
    Directory.CreateDirectory(Path.GetDirectoryName(path));
    using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     using(var writer=new BinaryWriter(stream,System.Text.Encoding.UTF8,true)){
      writer.Write(Magic);writer.Write(Format);writer.Write(snapshot.Length);
      foreach(var item in snapshot){for(int i=0;i<64;i+=2)writer.Write(Convert.ToByte(item.Key.Substring(i,2),16));writer.Write(item.Value.Length);writer.Write(Digest(item.Key,item.Value));writer.Write(item.Value);}
      writer.Flush();
     }stream.Flush(true);
    }
    if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
    lock(gate)savedRevision=target;
    report?.Invoke("saved entries="+snapshot.Length+" atomic=true");
   }catch(Exception error){report?.Invoke("save failed; old cache retained: "+error.Message);}
   finally{try{if(File.Exists(temp))File.Delete(temp);}catch{}}
  }
 }
}
