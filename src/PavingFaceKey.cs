using System;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 // Millimetre-quantized, winding-independent triangle identity. The old key
 // allocated and formatted three coordinate strings for every triangle.
 internal readonly struct PavingFaceKey:IEquatable<PavingFaceKey> {
  readonly int3 a,b,c;
  static bool After(int3 x,int3 y)=>x.x!=y.x?x.x>y.x:x.y!=y.y?x.y>y.y:x.z>y.z;
  internal PavingFaceKey(float3 x,float3 y,float3 z){
   var p=(int3)math.round(x*1000);var q=(int3)math.round(y*1000);var r=(int3)math.round(z*1000);
   if(After(p,q)){var t=p;p=q;q=t;}if(After(q,r)){var t=q;q=r;r=t;}if(After(p,q)){var t=p;p=q;q=t;}
   a=p;b=q;c=r;
  }
  public bool Equals(PavingFaceKey other)=>a.Equals(other.a)&&b.Equals(other.b)&&c.Equals(other.c);
  public override bool Equals(object obj)=>obj is PavingFaceKey other&&Equals(other);
  public override int GetHashCode(){unchecked{return (a.GetHashCode()*397^b.GetHashCode())*397^c.GetHashCode();}}
 }
}}
