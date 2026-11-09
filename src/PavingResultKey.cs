using System;
using System.IO;
using Colossal.Mathematics;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 // Increment algorithm whenever any baked geometry/UV/ramp/cut rule changes.
 internal sealed class PavingResultKey:IDisposable {
  readonly MemoryStream stream=new MemoryStream();internal readonly BinaryWriter Writer;
  internal PavingResultKey(string assets,int style,bool corner){Writer=new BinaryWriter(stream);Writer.Write("RSIK-paving-309-v1");Writer.Write(assets);Writer.Write(style);Writer.Write(corner);}
  internal void Add(float value)=>Writer.Write(value);
  internal void Add(float2 v){Add(v.x);Add(v.y);}
  internal void Add(float3 v){Add(v.x);Add(v.y);Add(v.z);}
  internal void Add(float4 v){Add(v.x);Add(v.y);Add(v.z);Add(v.w);}
  internal void Add(Bezier4x3 v){Add(v.a);Add(v.b);Add(v.c);Add(v.d);}
  internal void Add(PavingNodeWarp warp){Writer.Write(warp!=null);if(warp==null)return;Add(warp.Inner);Add(warp.Outer);Add(warp.MaxShift);Writer.Write(warp.Targets.Length);foreach(float t in warp.Targets)Add(t);}
  internal static string Mesh(string assets,int style,bool corner,float3 offset,float2 sign,float length,float width,float min,float max,
   Bezier4x3 a,Bezier4x3 b,Bezier4x3 c,Bezier4x3 d,Bezier4x3 uvA,Bezier4x3 uvB,float uvWidth,float phase,
   NodeSurfaceSync sync,PavingNodeWarp warp,CurbRampPolicy ramps,System.Collections.Generic.List<SideRoadCutGeometry.Cell> cuts,float lift){
   using(var key=new PavingResultKey(assets,style,corner)){
    key.Add(offset);key.Add(sign);key.Add(length);key.Add(width);key.Add(min);key.Add(max);
    key.Add(a);key.Add(b);key.Add(c);key.Add(d);key.Add(uvA);key.Add(uvB);key.Add(uvWidth);key.Add(phase);
    key.Writer.Write(sync.Enabled);key.Add(sync.Source);key.Add(sync.Target);key.Add(warp);key.Add(lift);
    key.Writer.Write(ramps!=null);ramps?.WriteCacheKey(key.Writer);
    key.Writer.Write(cuts?.Count??0);if(cuts!=null)foreach(var cell in cuts){key.Add(cell.Min);key.Add(cell.Max);key.Writer.Write(cell.Points.Length);foreach(var p in cell.Points)key.Add(p);}
    return key.Finish();
   }
  }
  internal string Finish(){Writer.Flush();return PavingResultCache.Hash(stream.ToArray());}
  public void Dispose(){Writer.Dispose();stream.Dispose();}
 }
}
