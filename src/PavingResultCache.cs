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
  const int Magic=0x52535039,Format=1,MaxBytes=64*1024*1024,MaxBlob=4*1024*1024,MaxVertices=65536,MaxIndices=393216;
  sealed class Entry {internal byte[] Data;internal LinkedListNode<string> Position;internal bool FromDisk;}
  readonly object gate=new object();Dictionary<string,Entry> entries=new Dictionary<string,Entry>();
  LinkedList<string> recency=new LinkedList<string>();
  // Loaded results compete with a one-pass stream of new keys. Reserve part of the
  // existing budget for unread disk entries until the first restore finishes.
  LinkedList<string> unread=new LinkedList<string>();
  int unreadBytes;bool protectUnread;
  readonly string path,legacyPath;
  readonly int maxEntries,entryCharge;
  readonly Action<string> report;readonly Action<byte[]> validateBlob;int bytes,revision,savedRevision;Task worker;
  internal PavingResultCache(string path,Action<string> report,Action<byte[]> validate=null,bool protectRestoreReads=false,
    bool smallCurveResults=false,string legacyPath=null){
   this.path=path;this.legacyPath=legacyPath;this.report=report;validateBlob=validate??ValidateBytes;
   protectUnread=protectRestoreReads;maxEntries=smallCurveResults?32768:8192;
   // Account conservatively for the key string, dictionary, LRU node, entry
   // and array header. A large cut result still consumes its full payload size.
   entryCharge=smallCurveResults?512:0;worker=Task.Run((Action)Load);
  }
  // No callbacks in the hash operation. Each worker uses its own reusable provider.
  [ThreadStatic] static SHA256 keyHasher;
  [ThreadStatic] static char[] keyChars;
  internal static string Hash(byte[] bytes)=>Hash(bytes,bytes.Length);
  internal static string Hash(MemoryStream stream)=>Hash(stream.GetBuffer(),checked((int)stream.Length));
  static string Hash(byte[] bytes,int length){
   var sha=keyHasher??(keyHasher=SHA256.Create());
   try{return Hex(sha.ComputeHash(bytes,0,length));}
   catch{keyHasher=null;sha.Dispose();throw;}
  }
  internal static string Hex(byte[] data)=>Hex(data,data.Length);
  internal static string Hex(byte[] data,int count){
   const string digits="0123456789ABCDEF";
   var chars=count==32?(keyChars??(keyChars=new char[64])):new char[count*2];
   for(int i=0;i<count;i++){chars[2*i]=digits[data[i]>>4];chars[2*i+1]=digits[data[i]&15];}
   return new string(chars);
  }
  const int KeyChars=64,ChecksumScratch=KeyChars+1024;
  static byte[] Digest(SHA256 sha,string key,byte[] data,byte[] scratch){
   System.Text.Encoding.ASCII.GetBytes(key,0,key.Length,scratch,0);
   sha.Initialize();
   if(data.Length<=scratch.Length-KeyChars){
    Buffer.BlockCopy(data,0,scratch,KeyChars,data.Length);
    return sha.ComputeHash(scratch,0,KeyChars+data.Length);
   }
   sha.TransformBlock(scratch,0,KeyChars,scratch,0);
   sha.TransformBlock(data,0,data.Length,data,0);
   sha.TransformFinalBlock(Array.Empty<byte>(),0,0);
   return sha.Hash;
  }
  internal static int HexDigit(char c)=>c<='9'?c-'0':c-'A'+10;
  static bool ValidKey(string key){
   if(key==null||key.Length!=64)return false;
   foreach(char c in key)if(!(c>='0'&&c<='9'||c>='A'&&c<='F'))return false;
   return true;
  }
  internal bool TryGet(string key,out List<float3> points,out List<int> faces,out List<float2> uv)=>TryGet(key,out points,out faces,out uv,out _);
  internal bool TryGet(string key,out List<float3> points,out List<int> faces,out List<float2> uv,out bool fromDisk){
   fromDisk=false;
   points=null;faces=null;uv=null;if(key==null||key.Length!=64)return false;
   byte[] data;lock(gate){if(!entries.TryGetValue(key,out var e))return false;Touch(e);data=e.Data;fromDisk=e.FromDisk;}
   try{Decode(data,out points,out faces,out uv);return true;}
   catch(Exception error){lock(gate){if(entries.TryGetValue(key,out var e)&&ReferenceEquals(e.Data,data)){Remove(e);revision++;}}report?.Invoke("invalid entry; fallback: "+error.Message);return false;}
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
   data=null;fromDisk=false;if(key==null||key.Length!=64)return false;
   lock(gate){if(!entries.TryGetValue(key,out var e))return false;Touch(e);data=e.Data;fromDisk=e.FromDisk;return true;}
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
  // Call under gate. Most recently read or inserted entry is last.
  void Touch(Entry entry){
   if(entry.Position.List==unread){
    unread.Remove(entry.Position);unreadBytes-=entry.Data.Length+entryCharge;recency.AddLast(entry.Position);
   }else if(entry.Position!=recency.Last){recency.Remove(entry.Position);recency.AddLast(entry.Position);}
  }
  void ReleaseOldestUnread(){
   var node=unread.First;unread.RemoveFirst();unreadBytes-=entries[node.Value].Data.Length+entryCharge;
   recency.AddLast(node);
  }
  internal void BeginRestoreReads(){
   lock(gate){
    if(protectUnread)return; // Initial disk load may still be running.
    protectUnread=true;
    // Same-process reload: reserve the most recent geometry from the preceding
    // session. Detach nodes in place, without duplicating their blobs.
    while(recency.Last!=null&&unread.Count<maxEntries*3/4){
     var node=recency.Last;int length=entries[node.Value].Data.Length+entryCharge;
     if(unreadBytes+length>MaxBytes*3/4)break;
     recency.Remove(node);unread.AddFirst(node);unreadBytes+=length;
    }
   }
  }
  internal void FinishRestoreReads(){
   lock(gate){
    protectUnread=false;
    // Unused entries are older than entries consumed or generated since load.
    while(unread.Last!=null){var node=unread.Last;unread.RemoveLast();recency.AddFirst(node);}
    unreadBytes=0;
   }
  }
  void Remove(Entry entry){
   entries.Remove(entry.Position.Value);
   if(entry.Position.List==unread){unread.Remove(entry.Position);unreadBytes-=entry.Data.Length+entryCharge;}
   else recency.Remove(entry.Position);
   bytes-=entry.Data.Length+entryCharge;
  }
  void Add(string key,byte[] data,bool fromDisk=false,Entry prepared=null){
   while(entries.Count>=maxEntries||bytes+data.Length+entryCharge>MaxBytes){
    var oldest=recency.First??unread.First;Remove(entries[oldest.Value]);
   }
   bool reserve=fromDisk&&protectUnread;
   var entry=prepared??new Entry{Data=data,Position=new LinkedListNode<string>(key),FromDisk=fromDisk};
   (reserve?unread:recency).AddLast(entry.Position);
   entries.Add(key,entry);bytes+=data.Length+entryCharge;
   if(reserve){
    unreadBytes+=data.Length+entryCharge;
    while(unread.Count>maxEntries*3/4||unreadBytes>MaxBytes*3/4)ReleaseOldestUnread();
   }
  }
  internal static int ReadWord(byte[] data,int offset){
   return data[offset]|data[offset+1]<<8|data[offset+2]<<16|data[offset+3]<<24;
  }
  internal static void ValidateFiniteWords(byte[] data,int start,int end){
   // IEEE 754 single: an all-ones exponent covers both infinities and every NaN.
   for(int i=start;i<end;i+=4)if((ReadWord(data,i)&0x7F800000)==0x7F800000)throw new InvalidDataException("nonfinite geometry");
  }
  internal static void ValidateMeshBytes(byte[] data,int headerBytes,int vertexCount,int indexCount,int floatsPerVertex){
   if(vertexCount<1||vertexCount>MaxVertices||indexCount<3||indexCount>MaxIndices||indexCount%3!=0||
      headerBytes+4L*(vertexCount*(long)floatsPerVertex+indexCount)!=data.Length)throw new InvalidDataException("mesh length");
   int indexOffset=headerBytes+4*vertexCount*floatsPerVertex;
   ValidateFiniteWords(data,headerBytes,indexOffset);
   for(int i=indexOffset;i<data.Length;i+=4)if((uint)ReadWord(data,i)>=(uint)vertexCount)throw new InvalidDataException("triangle index");
  }
  static void ValidateBytes(byte[] data){
   if(data.Length<8)throw new InvalidDataException("mesh header");
   ValidateMeshBytes(data,8,ReadWord(data,0),ReadWord(data,4),5);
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
  static void ReadFully(BinaryReader reader,byte[] buffer){
   int read=0;
   while(read<buffer.Length){
    int size=reader.Read(buffer,read,buffer.Length-read);
    if(size==0)throw new EndOfStreamException();
    read+=size;
   }
  }
  void Load(){
   try{
    bool legacy=!File.Exists(path)&&legacyPath!=null&&File.Exists(legacyPath);
    string input=legacy?legacyPath:path;
    if(!File.Exists(input)){report?.Invoke("cold; no cache file");return;}
    Dictionary<string,Entry> loaded;var diskOrder=new LinkedList<string>();long size=0;
    using(var stream=new FileStream(input,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan))using(var reader=new BinaryReader(stream))using(var sha=SHA256.Create()){
     long fileLength=stream.Length;
     if(fileLength>MaxBytes+maxEntries*100L+12||reader.ReadInt32()!=Magic||reader.ReadInt32()!=Format)throw new InvalidDataException("cache format/size");
     int count=reader.ReadInt32();if(count<0||count>maxEntries)throw new InvalidDataException("entry count");
     loaded=new Dictionary<string,Entry>(count);
     var keyBytes=new byte[32];var expected=new byte[32];var prefix=new byte[ChecksumScratch];
     for(int i=0;i<count;i++){
      ReadFully(reader,keyBytes);
      string key=Hex(keyBytes);int n=reader.ReadInt32();
      if(n<8||n>MaxBlob||(size+=n)>MaxBytes||fileLength-stream.Position<n+32L)throw new InvalidDataException("entry length");
      ReadFully(reader,expected);var data=new byte[n];ReadFully(reader,data);
      if(!expected.SequenceEqual(Digest(sha,key,data,prefix)))throw new InvalidDataException("entry checksum");
      validateBlob(data);loaded.Add(key,new Entry{Data=data,FromDisk=true,Position=diskOrder.AddLast(key)});
     }
     if(stream.Position!=stream.Length)throw new InvalidDataException("trailing data");
    }
    int diskEntries=loaded.Count;
    lock(gate){
     long charge=size+(long)diskEntries*entryCharge;
     if(entries.Count==0&&charge<=MaxBytes){
      // Publish the fully validated index and its original file order together. Readers
      // can arrive while this worker is reading, so check the live store under the lock.
      entries=loaded;bytes=(int)charge;
      if(protectUnread){
       unread=diskOrder;unreadBytes=bytes;
       while(unread.Count>maxEntries*3/4||unreadBytes>MaxBytes*3/4)ReleaseOldestUnread();
      }else recency=diskOrder;
     }else{
      // Live inserts win. Keep normal eviction when even the initial city exceeds the budget.
      while(diskOrder.First!=null){
       string key=diskOrder.First.Value;diskOrder.RemoveFirst();
       if(entries.ContainsKey(key))continue;
       var entry=loaded[key];Add(key,entry.Data,true,entry);
      }
     }
     if(legacy)revision++;hasPersistedEntries=diskEntries!=0;
    }
    report?.Invoke("loaded entries="+diskEntries+" bytes="+size);
   }catch(Exception error){report?.Invoke("load rejected; cold fallback: "+error.Message);}
  }
  volatile bool hasPersistedEntries;
  internal bool HasPersistedEntries=>hasPersistedEntries;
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
     using(var writer=new BinaryWriter(stream,System.Text.Encoding.UTF8,true))using(var sha=SHA256.Create()){
      writer.Write(Magic);writer.Write(Format);writer.Write(snapshot.Length);
      var keyBytes=new byte[32];var prefix=new byte[ChecksumScratch];
      foreach(var item in snapshot){
       for(int i=0;i<keyBytes.Length;i++)keyBytes[i]=(byte)((HexDigit(item.Key[i*2])<<4)|HexDigit(item.Key[i*2+1]));
       writer.Write(keyBytes);writer.Write(item.Value.Length);writer.Write(Digest(sha,item.Key,item.Value,prefix));writer.Write(item.Value);}
      writer.Flush();
     }stream.Flush(true);
    }
    if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
    lock(gate){savedRevision=target;hasPersistedEntries=snapshot.Length!=0;}
    report?.Invoke("saved entries="+snapshot.Length+" atomic=true");
   }catch(Exception error){report?.Invoke("save failed; old cache retained: "+error.Message);}
   finally{try{if(File.Exists(temp))File.Delete(temp);}catch{}}
  }
 }
}
