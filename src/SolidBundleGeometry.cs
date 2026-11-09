using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 internal static class SolidBundleGeometry {
  internal static bool Crop(float minX,float maxX,float atlasMin,float atlasMax,out float width,out float u0,out float u1){
   width=math.min(maxX-minX,.20f);u0=u1=0;
   if(!math.isfinite(minX)||!math.isfinite(maxX)||!math.isfinite(atlasMin)||!math.isfinite(atlasMax)||width<=0||atlasMax<=atlasMin||minX>-.1f||maxX<.1f)return false;
   u0=math.lerp(atlasMin,atlasMax,(-width*.5f-minX)/(maxX-minX));u1=math.lerp(atlasMin,atlasMax,(width*.5f-minX)/(maxX-minX));return true;
  }
  // Full imported projection width and atlas U range; alpha keeps authored paint width.
  internal static bool Build(Bezier4x3 curve,float width,float u0,float u1,out List<float3> p,out List<int> f,out List<float2> uv){
   return Build(curve,width,u0,u1,out p,out f,out uv,out _);
  }
  internal static bool Build(Bezier4x3 curve,float width,float u0,float u1,out List<float3> p,out List<int> f,out List<float2> uv,out string reason){
   reason=null;
   p=new List<float3>();f=new List<int>();uv=new List<float2>();var arc=new Geometry.Arc(curve);
   if(!math.isfinite(width)||width<=0){reason="width";return false;}
   if(!math.all(math.isfinite(curve.a))||!math.all(math.isfinite(curve.b))||!math.all(math.isfinite(curve.c))||!math.all(math.isfinite(curve.d))){reason="curveNonFinite";return false;}
   if(!math.isfinite(arc.Length)||arc.Length<.025f||arc.Length>512){reason="curveLength";return false;}
   if(!math.isfinite(u0)||!math.isfinite(u1)||u1<=u0){reason="uv";return false;}
   int rows=math.max(2,(int)math.ceil(arc.Length/.5f));
   for(int i=0;i<=rows;i++){float distance=arc.Length*i/rows,t=arc.T(distance);var at=Geometry.Position(curve,t);var left=Geometry.Left(Geometry.Tangent(curve,t));
    for(int side=0;side<2;side++){var point=at+left*((side-.5f)*width);if(!math.all(math.isfinite(point))){reason="vertexNonFinite";return false;}p.Add(point);uv.Add(new float2(side==0?u0:u1,distance/6f));}
   }
   for(int i=0;i<rows;i++){int a=i*2,b=a+1,c=a+2,d=a+3;if(math.cross(p[b]-p[a],p[c]-p[a]).y>0)f.AddRange(new[]{a,b,c,b,d,c});else f.AddRange(new[]{a,c,b,b,c,d});}
   return true;
  }
 }
}
