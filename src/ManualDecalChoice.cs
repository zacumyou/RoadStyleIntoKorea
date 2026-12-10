using Colossal.Serialization.Entities;using Unity.Entities;using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 // Placement instructions only; rendered entities remain transient.
 public struct ManualDecalChoice:IBufferElementData,ISerializable {
  internal const int BridgeJoint=11;
  internal static bool IsTransverse(int kind)=>kind==8||kind==BridgeJoint;
  public int Kind,Symbol;public float T,Offset,Height,Width;public bool Reverse;public bool NodePlacement;public float3 LocalPosition,Direction;
  // Keep legacy records on v6. Older builds discard the new divider style
  // instead of interpreting its style ID as a blue bus divider.
  public void Serialize<TWriter>(TWriter w) where TWriter:IWriter {w.Write(Kind==BridgeJoint?8:Kind==7&&Symbol==7?7:6);w.Write(Kind);w.Write(Symbol);w.Write(T);w.Write(Offset);w.Write(Height);w.Write(Width);w.Write(Reverse);w.Write(NodePlacement);w.Write(LocalPosition);w.Write(Direction);}
  public void Deserialize<TReader>(TReader r) where TReader:IReader {r.Read(out int v);r.Read(out Kind);r.Read(out Symbol);r.Read(out T);r.Read(out Offset);r.Read(out Height);r.Read(out Width);r.Read(out Reverse);NodePlacement=false;LocalPosition=Direction=default;if(v>=6){r.Read(out NodePlacement);r.Read(out LocalPosition);r.Read(out Direction);if(NodePlacement&&(!math.all(math.isfinite(LocalPosition))||!math.all(math.isfinite(Direction))||math.lengthsq(Direction)<.01f||Kind<1||Kind>6))Kind=0;}if((v<1||v>8)||Kind<1||Kind>(v==1?4:v==2?6:v==3?7:v==4?8:v>=8?BridgeJoint:10)||!math.all(math.isfinite(new float4(T,Offset,Height,Width))))Kind=0;T=math.saturate(T);Width=math.clamp(Width,Kind==9?.3f:.5f,(Kind==1||IsTransverse(Kind))?128:12);Symbol=math.clamp(Symbol,0,Kind==BridgeJoint?0:Kind==8?1:Kind==5?38:Kind==6?RoadSignPolicy.TextValueCount-1:Kind==7?(v>=7?7:6):9);}
 }

}


