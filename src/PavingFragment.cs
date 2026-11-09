using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 internal sealed class PavingFragment {
  internal readonly string Key;internal readonly bool FromDisk;internal readonly int Count;
  readonly byte[] data;readonly List<float3> points;readonly List<int> indices;readonly List<float2> uv;
  internal PavingFragment(string key,byte[] data,bool disk){Key=key;this.data=data;FromDisk=disk;Count=System.BitConverter.ToInt32(data,0);}
  internal PavingFragment(List<float3> p,List<int> f,List<float2> u){points=new List<float3>(p);indices=new List<int>(f);uv=new List<float2>(u);Count=p.Count;}
  internal void AppendTo(List<float3> p,List<int> f,List<float2> u){
   var vp=points;var vi=indices;var vt=uv;if(data!=null)PavingResultCache.Decode(data,out vp,out vi,out vt);
   int offset=p.Count;p.AddRange(vp);u.AddRange(vt);foreach(int i in vi)f.Add(offset+i);
  }
 }
 internal sealed class PavingBatchPlan {
  internal const int VertexLimit=4096;
  internal readonly List<PavingFragment> Fragments=new List<PavingFragment>();internal int Count;
  internal bool WouldOverflow(PavingFragment fragment)=>Count>0&&Count+fragment.Count>VertexLimit;
  internal void Add(PavingFragment fragment){Fragments.Add(fragment);Count+=fragment.Count;}
  internal string Key(string history,float lift,bool hard){
   if(history==null)return null;
   using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream,Encoding.UTF8)){
    writer.Write("RSIK-render-batch-310-v1");writer.Write(history);writer.Write(lift);writer.Write(hard);writer.Write(Fragments.Count);
    foreach(var fragment in Fragments){if(fragment.Key==null)return null;writer.Write(fragment.Key);writer.Write(fragment.Count);}
    writer.Flush();return PavingResultCache.Hash(stream.ToArray());
   }
  }
  internal void Resolve(out List<float3> p,out List<int> f,out List<float2> uv){
   p=new List<float3>(Count);f=new List<int>();uv=new List<float2>(Count);foreach(var fragment in Fragments)fragment.AppendTo(p,f,uv);
  }
 }
}
